using Friday.Core;
using Friday.Desktop;

namespace Friday.UnitTests;

/// <summary>Panelin görünüm modeli: sayfalar arası tutarlılık ve zamanla yenilenen yazılar.</summary>
public sealed class PanelViewModelTests
{
    private static readonly DateTime Noon = new(2026, 12, 18, 12, 0, 0);

    private static PanelViewModel Panel(FridaySettings? settings = null) => new(settings ?? new FridaySettings { UserName = "Ela" }, new PanelActions());

    [Fact]
    public void TodayIsTheStartPage()
    {
        var panel = Panel();
        Assert.True(panel.IsToday);
        Assert.Equal("Bugün", panel.PageTitle);
    }

    // ---------- Sohbet listesi ----------

    /// <summary>"Dün" grubunun altında her satırın yeniden "Dün" yazması bilgi taşımıyordu; grupta saat yazılır.</summary>
    [Fact]
    public void YesterdaysChatsShowTheirTimeUnderTheDayHeading()
    {
        var yesterday = Noon.AddDays(-1).AddHours(3).AddMinutes(20);
        Assert.Equal("15:20", PanelViewModel.When(yesterday, Noon, underDayGroup: true));
        Assert.Equal("Dün", PanelViewModel.When(yesterday, Noon));
        Assert.Equal("12:00", PanelViewModel.When(Noon, Noon));
    }

    // ---------- Kısayollar ----------

    [Fact]
    public void EveryPageShortcutLandsOnItsPage()
    {
        var panel = Panel();
        for (var number = 1; number <= PanelViewModel.PageShortcuts.Count; number++)
        {
            panel.ShowPage(number);
            Assert.Equal(PanelViewModel.PageShortcuts[number - 1].Title, panel.PageTitle);
        }

        panel.ShowPage(3);
        panel.ShowPage(0);
        panel.ShowPage(PanelViewModel.PageShortcuts.Count + 1);
        Assert.Equal(PanelViewModel.PageShortcuts[2].Title, panel.PageTitle);
    }

    /// <summary>Ayarlar'daki ipucu ve README "Ctrl+1…7" diyordu, oysa sekizinci kısayol (Yetenekler) da çalışıyordu.</summary>
    [Fact]
    public void ShortcutHintNamesEveryPage()
    {
        Assert.Contains($"Ctrl+1…{PanelViewModel.PageShortcuts.Count}", PanelViewModel.ShortcutHint, StringComparison.Ordinal);
        Assert.Contains("1 Bugün", PanelViewModel.ShortcutHint, StringComparison.Ordinal);
    }

    [Fact]
    public void ReadmeListsTheSameShortcuts()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "Friday.slnx")))
        {
            root = root.Parent;
        }

        Assert.NotNull(root);
        var readme = File.ReadAllText(Path.Combine(root.FullName, "README.md"));
        var titles = string.Join(", ", PanelViewModel.PageShortcuts.Select(item => item.Title));
        Assert.Contains($"Ctrl+1…{PanelViewModel.PageShortcuts.Count} sayfalar arasında geçer ({titles})", readme, StringComparison.Ordinal);
    }

    // ---------- Gizlilik defteri ve saat ----------

    /// <summary>Yerel saatle bir defter kaydı (makinenin saat dilimiyle).</summary>
    private static LedgerEntry Entry(DateTime local, DataFlow flow, string category = "Pano") =>
        new(new DateTimeOffset(local), flow, category, "ayrıntı");

    [Fact]
    public void LedgerShowsOnlyTodaysEntriesNewestFirst()
    {
        var panel = Panel();
        panel.ShowLedger(
        [
            Entry(Noon.AddDays(-1).AddHours(11), DataFlow.Outbound, "Hava durumu"),
            Entry(Noon.AddHours(-3), DataFlow.Local, "Mikrofon"),
            Entry(Noon.AddHours(-2), DataFlow.Local)
        ], Noon);

        Assert.Equal(["10:00", "09:00"], panel.Ledger.Select(item => item.Time));
        Assert.Equal(2, panel.LocalCount);
        Assert.Equal(0, panel.OutboundCount);
        Assert.Equal("Bugün 1 kayıt · ses kaydedilmedi", panel.MicrophoneSummary);
    }

    /// <summary>Eskiden boş liste sayıları sıfırlamıyordu: gün değişip defter yeniden yüklenince dünün sayıları kalıyordu.</summary>
    [Fact]
    public void EmptyLedgerResetsTheCounts()
    {
        var panel = Panel();
        panel.ShowLedger([Entry(Noon, DataFlow.Outbound), Entry(Noon, DataFlow.Local, "Mikrofon")], Noon);
        panel.ShowLedger([], Noon.AddDays(1));

        Assert.Empty(panel.Ledger);
        Assert.Equal(0, panel.LocalCount);
        Assert.Equal(0, panel.OutboundCount);
        Assert.Equal("Bugün açılmadı", panel.MicrophoneSummary);
        Assert.Equal("Bugün henüz bir kayıt yok.", panel.LocalShareText);
    }

    /// <summary>Gece yarısından sonraki ilk kayıt "Bugünün defteri"ne dünün kayıtlarıyla birlikte eklenmemeli.</summary>
    [Fact]
    public void FirstEntryAfterMidnightStartsANewDay()
    {
        var panel = Panel();
        panel.ShowLedger([Entry(Noon, DataFlow.Outbound), Entry(Noon.AddHours(11), DataFlow.Local, "Mikrofon")], Noon);
        panel.AddLedger(Entry(Noon.AddHours(12).AddMinutes(5), DataFlow.Local));

        Assert.Equal(["00:05"], panel.Ledger.Select(item => item.Time));
        Assert.Equal(1, panel.LocalCount);
        Assert.Equal(0, panel.OutboundCount);
        Assert.Equal("Bugün açılmadı", panel.MicrophoneSummary);
    }

    [Fact]
    public void ClockEmptiesYesterdaysLedgerAtMidnight()
    {
        var panel = Panel();
        panel.ShowLedger([Entry(Noon, DataFlow.Outbound)], Noon);

        panel.TickClock(Noon.AddHours(6));
        Assert.Single(panel.Ledger);

        panel.TickClock(Noon.AddHours(12).AddMinutes(1));
        Assert.Empty(panel.Ledger);
        Assert.Equal(0, panel.OutboundCount);
    }

    /// <summary>Sabah açılan pencere akşam hâlâ "Günaydın" diyordu; saat tıkladıkça selam ve tarih yeniden okunur.</summary>
    [Fact]
    public void ClockRefreshesTheGreetingAndTheDate()
    {
        var panel = Panel();
        var changed = new List<string?>();
        panel.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        panel.TickClock(DateTime.Now);

        Assert.Contains(nameof(PanelViewModel.TimeGreeting), changed);
        Assert.Contains(nameof(PanelViewModel.PageSubtitle), changed);
    }

    // ---------- Kalan süre ----------

    [Theory]
    [InlineData(0, "şimdi")]
    [InlineData(30, "1 dk içinde")]
    [InlineData(41 * 60, "41 dk sonra")]
    [InlineData((59 * 60) + 30, "1 sa sonra")]
    [InlineData(2 * 3600, "2 sa sonra")]
    [InlineData((2 * 3600) + (5 * 60), "2 sa 5 dk sonra")]
    [InlineData((2 * 3600) + (4 * 60) + 10, "2 sa 5 dk sonra")]
    public void TimeLeftReadsNaturally(int seconds, string expected) =>
        Assert.Equal(expected, PanelViewModel.LeftText(TimeSpan.FromSeconds(seconds)));

    /// <summary>"Sıradaki" satırı tam saatte "2 sa 0 dk sonra" yazıyordu.</summary>
    [Fact]
    public void NextUpCountsDownWithoutAZeroMinute()
    {
        var panel = Panel();
        var due = DateTime.Now.AddHours(3);
        panel.ShowToday([new Reminder("r1", due, "doktor", DateTime.Now)], []);

        panel.TickNextUp(due.AddHours(-2));

        Assert.Equal("Doktor", panel.NextUpText);
        Assert.Equal("2 sa sonra", panel.NextUpLeft);
    }

    // ---------- Beyin ----------

    [Fact]
    public void BrainMarksARequestThatLeftTheComputer()
    {
        var panel = Panel();
        panel.OnTurnTraced(new TurnTrace(Noon, "Hava nasıl?", "Hızlı yol", [], 120, 480, ["open-meteo.com"]));
        Assert.False(panel.BrainLast!.IsPrivate);
        Assert.StartsWith("İnternete çıktı", panel.BrainLast.Privacy, StringComparison.Ordinal);

        panel.OnTurnTraced(new TurnTrace(Noon, "Saat kaç?", "Hızlı yol", [], 40, 90, []));
        Assert.True(panel.BrainLast!.IsPrivate);
    }
}
