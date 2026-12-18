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
}
