using Friday.Core;
using Friday.Infrastructure;

namespace Friday.UnitTests;

public class AutomationSentenceTests
{
    [Theory]
    [InlineData("Spotify açılınca sesi 30 yap", AutomationTrigger.AppOpened, "Spotify", "ses:30", false)]
    [InlineData("Spotify açılınca sesi aç", AutomationTrigger.AppOpened, "Spotify", "komut:sesi aç", false)]
    [InlineData("Spotify'ı açınca Discord'u aç", AutomationTrigger.AppOpened, "Spotify", "komut:discord'u aç", false)]
    [InlineData("YouTube'a girince odak modunu kapat", AutomationTrigger.AppOpened, "YouTube", "komut:odak modunu kapat", false)]
    [InlineData("Discord kapanınca sesi kıs", AutomationTrigger.AppClosed, "Discord", "komut:sesi kıs", false)]
    [InlineData("Steam'den çıkınca bana iyi oyunlardı de", AutomationTrigger.AppClosed, "Steam", "soyle:İyi oyunlardı", false)]
    [InlineData("ekranda Göktuğ yazısını görünce hiçbir şey demeden https://www.youtube.com/watch?v=ykPEmbU0HHA videosunu aç",
        AutomationTrigger.ScreenText, "Göktuğ", "site:https://www.youtube.com/watch?v=ykPEmbU0HHA", true)]
    [InlineData("göktuğ ismini gördüğün anda hiç bir şey demeden o videoyu açmanı istiyorum", AutomationTrigger.ScreenText, "göktuğ", "komut:o videoyu aç", true)]
    [InlineData("ekranda hata yazısı çıkınca haber ver", AutomationTrigger.ScreenText, "hata", "soyle:Ekranda “hata” göründü.", false)]
    [InlineData("başlığında YouTube geçince müziği durdur", AutomationTrigger.WindowTitle, "YouTube", "komut:müziği durdur", false)]
    [InlineData("her sabah 9'da günün özetini oku", AutomationTrigger.Time, "09:00 hergun", "ozet", false)]
    [InlineData("hafta içi akşam 7'de bana ders çalışma vakti de", AutomationTrigger.Time, "19:00 haftaici", "soyle:Ders çalışma vakti", false)]
    [InlineData("her gece sesi 20 yap", AutomationTrigger.Time, "23:00 hergun", "komut:sesi 20 yap", false)]
    [InlineData("saat 22.30 olunca bilgisayarı kilitle", AutomationTrigger.Time, "22:30 hergun", "komut:bilgisayarı kilitle", false)]
    [InlineData("bilgisayar açılınca Spotify'ı aç", AutomationTrigger.Time, "acilis", "komut:spotify'ı aç", false)]
    [InlineData("pil yüzde 20'nin altına düşünce parlaklığı azalt", AutomationTrigger.BatteryBelow, "20", "komut:parlaklığı azalt", false)]
    [InlineData("şarj %15'e inince haber ver", AutomationTrigger.BatteryBelow, "15", "soyle:Pil yüzde 15'in altına indi; şarja takmak isteyebilirsin.", false)]
    [InlineData("işlemci 90'ı geçince haber ver", AutomationTrigger.CpuAbove, "90", "soyle:İşlemci yarım dakikadır yüzde 90'ın üstünde çalışıyor.", false)]
    [InlineData("bilgisayar kasınca Chrome'u kapat", AutomationTrigger.CpuAbove, "90", "komut:chrome'u kapat", false)]
    [InlineData("internet gidince bana söyle", AutomationTrigger.InternetLost, "", "soyle:İnternet bağlantısı gitti.", false)]
    [InlineData("internet gelince Spotify'ı aç", AutomationTrigger.InternetBack, "", "komut:spotify'ı aç", false)]
    [InlineData("Baha deyince sesi kapat", AutomationTrigger.Phrase, "baha", "komut:sesi kapat", false)]
    [InlineData("Friday, bundan sonra Chrome açılınca sessizce sesi 40 yap.", AutomationTrigger.AppOpened, "Chrome", "komut:sesi 40 yap", true)]
    public void ParsesRules(string sentence, AutomationTrigger trigger, string value, string action, bool silent)
    {
        var draft = QuickIntents.Automation(sentence);
        Assert.NotNull(draft);
        Assert.Equal(trigger, draft.Trigger);
        Assert.Equal(value, draft.Value);
        Assert.Equal(action, draft.Action);
        Assert.Equal(silent, draft.Silent);
    }

    [Theory]
    [InlineData("Spotify açılınca sesi 30 yap")]
    [InlineData("Baha deyince sesi kapat")]
    [InlineData("pil azalınca haber ver")]
    public void BecomesTheAutomationTool(string sentence)
    {
        var command = QuickIntents.Match(sentence);
        Assert.Equal("otomasyon", command?.Tool);
        Assert.Equal("ekle", command!.Arguments["islem"]);
    }

    [Theory]
    [InlineData("Chrome'u açınca faturayı hatırlat", "kosullu_hatirlatici")]
    [InlineData("internet gelince haber ver", "nobet")]
    [InlineData("Baha dediğimde selam de", "ozel_komut")]
    [InlineData("Spotify'ı aç", "uygulama_ac")]
    public void LeavesOtherFeaturesAlone(string sentence, string tool) => Assert.Equal(tool, QuickIntents.Match(sentence)?.Tool);

    [Theory]
    [InlineData("annem gelince haber ver")]
    [InlineData("Yarın hava nasıl?")]
    [InlineData("kapıyı açınca ışığı yak")]
    [InlineData("bunu açınca ne olur")]
    public void IgnoresOrdinarySentences(string sentence) => Assert.Null(QuickIntents.Automation(sentence));

    [Theory]
    [InlineData("otomasyonlarım neler", "listele", "")]
    [InlineData("Spotify otomasyonunu sil", "sil", "spotify")]
    [InlineData("pil kuralını kapat", "kapat", "pil")]
    [InlineData("baha kuralını tekrar aç", "ac", "baha")]
    public void ManagesRules(string sentence, string action, string words)
    {
        var command = QuickIntents.Match(sentence);
        Assert.Equal("otomasyon", command?.Tool);
        Assert.Equal(action, command!.Arguments["islem"]);
        Assert.Equal(words, command.Arguments.GetValueOrDefault("deger", ""));
    }

    [Theory]
    [InlineData(AutomationTrigger.AppOpened, "Spotify", "Spotify açılınca")]
    [InlineData(AutomationTrigger.ScreenText, "Göktuğ", "Ekranda “Göktuğ” görününce")]
    [InlineData(AutomationTrigger.Time, "09:00 haftaici", "Hafta içi her gün 09:00")]
    [InlineData(AutomationTrigger.BatteryBelow, "20", "Pil %20'in altına inince")]
    [InlineData(AutomationTrigger.InternetLost, "", "İnternet gidince")]
    public void DescribesTriggers(AutomationTrigger trigger, string value, string expected) => Assert.Equal(expected, AutomationText.When(trigger, value));
}

public class AutomationConflictTests
{
    private static AutomationRule Rule(AutomationTrigger trigger, string value, string action) =>
        new() { Trigger = trigger, Value = value, Action = action, Created = new DateTime(2026, 12, 5) };

    [Fact]
    public void FindsDuplicates()
    {
        var existing = Rule(AutomationTrigger.AppOpened, "Spotify", "komut:sesi 30 yap");
        var conflicts = AutomationConflicts.Find(Rule(AutomationTrigger.AppOpened, "spotify", "komut:Sesi 30 yap"), [existing]);
        Assert.Equal(AutomationConflictKind.Duplicate, Assert.Single(conflicts).Kind);
    }

    [Fact]
    public void FindsOppositeActionsOnTheSameEvent()
    {
        var existing = Rule(AutomationTrigger.AppOpened, "Spotify", "komut:sesi aç");
        var conflicts = AutomationConflicts.Find(Rule(AutomationTrigger.AppOpened, "Spotify", "komut:sesi kapat"), [existing]);
        Assert.Equal(AutomationConflictKind.Opposite, Assert.Single(conflicts).Kind);
    }

    [Fact]
    public void SameEventWithAnotherActionIsOnlyANote()
    {
        var existing = Rule(AutomationTrigger.AppOpened, "Spotify", "komut:odak modunu aç");
        var conflict = Assert.Single(AutomationConflicts.Find(Rule(AutomationTrigger.AppOpened, "Spotify", "komut:sesi 30 yap"), [existing]));
        Assert.Equal(AutomationConflictKind.SameTrigger, conflict.Kind);
    }

    [Fact]
    public void FindsLoopsBetweenRules()
    {
        var existing = Rule(AutomationTrigger.AppOpened, "Discord", "uygulama:Spotify");
        var conflict = Assert.Single(AutomationConflicts.Find(Rule(AutomationTrigger.AppOpened, "Spotify", "komut:Discord'u aç"), [existing]));
        Assert.Equal(AutomationConflictKind.Loop, conflict.Kind);
        Assert.Contains("Discord açılınca", conflict.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ARuleThatTriggersItselfIsALoop()
    {
        var candidate = Rule(AutomationTrigger.AppClosed, "Discord", "komut:discord'u kapat");
        Assert.Null(AutomationConflicts.Cycle(candidate, []));
        var self = Rule(AutomationTrigger.AppOpened, "Spotify", "uygulama:Spotify");
        Assert.Single(AutomationConflicts.Cycle(self, [])!);
    }

    [Fact]
    public void UnrelatedRulesDoNotConflict() =>
        Assert.Empty(AutomationConflicts.Find(Rule(AutomationTrigger.BatteryBelow, "20", "komut:parlaklığı azalt"),
            [Rule(AutomationTrigger.AppOpened, "Spotify", "komut:sesi aç"), Rule(AutomationTrigger.InternetLost, "", "soyle:İnternet gitti.")]));

    [Fact]
    public void GuardWaitsBetweenRunsAndStopsBursts()
    {
        var guard = new AutomationGuard();
        var now = new DateTime(2026, 12, 5, 12, 0, 0);
        var rule = Rule(AutomationTrigger.Phrase, "baha", "soyle:Selam");
        Assert.Equal(AutomationVerdict.Run, guard.Decide(rule, now));
        Assert.Equal(AutomationVerdict.Wait, guard.Decide(rule with { LastFired = now }, now.AddSeconds(1)));
        for (var index = 1; index < AutomationGuard.Burst - 1; index++)
        {
            Assert.Equal(AutomationVerdict.Run, guard.Decide(rule with { LastFired = now.AddSeconds((index - 1) * 10) }, now.AddSeconds(index * 10)));
        }

        Assert.Equal(AutomationVerdict.Stop, guard.Decide(rule with { LastFired = now.AddSeconds(30) }, now.AddSeconds(40)));
        // Durdurulduktan ve yeniden açıldıktan sonra sayaç sıfırdan başlar.
        Assert.Equal(AutomationVerdict.Run, guard.Decide(rule with { LastFired = now.AddSeconds(40) }, now.AddSeconds(50)));
    }

    [Fact]
    public void AppRulesWaitTenMinutesBetweenRuns()
    {
        var guard = new AutomationGuard();
        var now = new DateTime(2026, 12, 5, 12, 0, 0);
        var rule = Rule(AutomationTrigger.AppOpened, "Spotify", "komut:sesi 30 yap") with { LastFired = now };
        Assert.Equal(AutomationVerdict.Wait, guard.Decide(rule, now.AddMinutes(9)));
        Assert.Equal(AutomationVerdict.Run, guard.Decide(rule, now.AddMinutes(11)));
    }

    [Fact]
    public void EdgesFireOnlyWhenAConditionBecomesTrue()
    {
        var edges = new AutomationEdges();
        Assert.False(edges.Rose("pil", true));
        Assert.False(edges.Rose("pil", true));
        Assert.False(edges.Rose("pil", false));
        Assert.True(edges.Rose("pil", true));
        Assert.False(edges.Rose("pil", true));
    }

    [Theory]
    [InlineData("Göktuğ'un çok vefalı olduğunu düşünüyorum", "göktuğ", true)]
    [InlineData("GOKTUG ARSLAN - Profil", "Göktuğ", true)]
    [InlineData("Baha abi", "göktuğ", false)]
    public void ScreenTextIgnoresCaseAndTurkishLetters(string screen, string words, bool expected) =>
        Assert.Equal(expected, AutomationEngine.Contains(screen, words));
}

public sealed class AutomationToolTests : IDisposable
{
    private readonly TempDirectory _temp = new();
    private readonly HttpClient _http = new();
    private readonly AssistantTools _tools;

    public AutomationToolTests()
    {
        var paths = new FridayPaths(_temp.Path);
        _tools = new AssistantTools(_http, new OllamaChatClient(_http, new OllamaServer(paths, _http)),
            new MemoryStore(Path.Combine(_temp.Path, "memory.json")), new PrivacyLedger(_temp.Path), new ChatStore(Path.Combine(_temp.Path, "chats")),
            new ReminderStore(Path.Combine(_temp.Path, "reminders.json")), new NoteStore(Path.Combine(_temp.Path, "notes.md")))
        {
            Automations = new AutomationBook(Path.Combine(_temp.Path, "automations.json"))
        };
    }

    private async Task<string> Say(string sentence)
    {
        var command = QuickIntents.Match(sentence, triggers: _tools.AutomationPhrases);
        Assert.NotNull(command);
        return (await _tools.RunQuickAsync(command, CancellationToken.None))?.Text ?? "";
    }

    private async Task<string> Yes()
    {
        Assert.True(_tools.HasPendingConfirmation);
        var reply = await _tools.RunQuickAsync(new QuickCommand("onay", new Dictionary<string, string> { ["cevap"] = "evet" }), CancellationToken.None);
        return reply?.Text ?? "";
    }

    [Fact]
    public async Task ReadsTheRuleBackAndSavesOnlyAfterYes()
    {
        var question = await Say("Spotify açılınca sesi 30 yap");
        Assert.Equal("Şöyle anladım: Spotify açılınca, sesi %30 yap. Kaydedeyim mi?", question);
        Assert.Empty(_tools.Automations!.Rules);

        var saved = await Yes();
        Assert.StartsWith("Kaydettim.", saved, StringComparison.Ordinal);
        var rule = Assert.Single(_tools.Automations.Rules);
        Assert.Equal(AutomationTrigger.AppOpened, rule.Trigger);
        Assert.Equal("ses:30", rule.Action);

        // Dosyadan yeniden okunur.
        Assert.Equal(rule, Assert.Single(new AutomationBook(Path.Combine(_temp.Path, "automations.json")).Rules));
    }

    [Fact]
    public async Task WarnsAboutConflictsBeforeSaving()
    {
        await Say("Spotify açılınca sesi aç");
        await Yes();
        var question = await Say("Spotify açılınca sesi kapat");
        Assert.Contains("Çakışma:", question, StringComparison.Ordinal);
        Assert.EndsWith("Kaydedeyim mi?", question, StringComparison.Ordinal);
        Assert.Equal("Bu kural zaten var: Spotify açılınca, “sesi aç”.", await Say("Spotify açılınca sesi aç"));
    }

    [Fact]
    public async Task ListsDisablesAndDeletesRules()
    {
        await Say("pil yüzde 20'nin altına düşünce haber ver");
        await Yes();
        Assert.StartsWith("1 otomasyonun var: Pil %20'in altına inince", await Say("otomasyonlarım neler"), StringComparison.Ordinal);
        Assert.StartsWith("Kapattım:", await Say("pil kuralını kapat"), StringComparison.Ordinal);
        Assert.False(Assert.Single(_tools.Automations!.Rules).Enabled);
        Assert.StartsWith("Açtım:", await Say("pil kuralını tekrar aç"), StringComparison.Ordinal);
        Assert.StartsWith("Sildim:", await Say("pil otomasyonunu sil"), StringComparison.Ordinal);
        Assert.Empty(_tools.Automations.Rules);
    }

    [Fact]
    public async Task PhraseRulesAnswerInsteadOfTheModel()
    {
        var question = await Say("Baha dediğimde Baha abi bugün yok de");
        Assert.Equal("Şöyle anladım: “baha” deyince, \"Baha abi bugün yok\" de. Kaydedeyim mi?", question);
        await Yes();
        Assert.Equal("Baha abi bugün yok", await Say("Baha abi sence ne düşünüyor?"));
        Assert.Equal(AutomationTrigger.Phrase, Assert.Single(_tools.Automations!.Rules).Trigger);
    }

    [Fact]
    public async Task ScreenRulesSayTheyReadTheScreenLocally()
    {
        var question = await Say("ekranda Göktuğ görünce hiçbir şey demeden https://example.com/video aç");
        Assert.Contains("hiçbir şey demeden", question, StringComparison.Ordinal);
        Assert.Contains("bu bilgisayarda okuyacağım", question, StringComparison.Ordinal);
    }

    public void Dispose()
    {
        _tools.Dispose();
        _http.Dispose();
        _temp.Dispose();
    }
}
