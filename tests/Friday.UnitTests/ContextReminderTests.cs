using Friday.Core;
using Friday.Infrastructure;

namespace Friday.UnitTests;

/// <summary>
/// Bağlamlı hatırlatma: "buna yarın tekrar bakmamı hatırlat" öndeki şeyi saklar, vakti gelince "açayım mı?" diye sorar.
/// Öndeki pencereye bakılmaz (ContextProbe verilir); hiçbir dosya ya da sayfa gerçekten açılmaz.
/// </summary>
public sealed class ContextReminderTests : IDisposable
{
    private readonly TempDirectory _temp = new();
    private readonly HttpClient _http = new();
    private readonly ReminderStore _reminders;
    private readonly AssistantTools _tools;
    private int _probes;

    public ContextReminderTests()
    {
        var paths = new FridayPaths(_temp.Path);
        _reminders = new ReminderStore(Path.Combine(_temp.Path, "reminders.json"));
        _tools = new AssistantTools(_http, new OllamaChatClient(_http, new OllamaServer(paths, _http)),
            new MemoryStore(Path.Combine(_temp.Path, "memory.json")), new PrivacyLedger(_temp.Path), new ChatStore(Path.Combine(_temp.Path, "chats")),
            _reminders, new NoteStore(Path.Combine(_temp.Path, "notes.md")))
        {
            ContextProbe = () =>
            {
                _probes++;
                return new ReminderContext("dosya", Path.Combine(_temp.Path, "yok", "rapor.docx"), "rapor.docx");
            }
        };
    }

    [Theory]
    [InlineData("buna tekrar bakmamı", true)]
    [InlineData("bu sayfayı okumamı", true)]
    [InlineData("şu dosyayı bitirmemi", true)]
    [InlineData("bunu göndermemi", true)]
    [InlineData("annemi aramamı", false)]
    [InlineData("bugün spora gitmemi", false)]
    [InlineData("buzdolabını temizlemeyi", false)]
    public void DetectsPointingWords(string text, bool expected) => Assert.Equal(expected, ReminderContexts.PointsAtFront(text));

    [Theory]
    [InlineData("Dolar rekor kırdı - Haberler - Google Chrome", "Dolar rekor kırdı - Haberler")]
    [InlineData("Ders notları – Mozilla Firefox", "Ders notları")]
    [InlineData("Yemek tarifi - Kişisel - Microsoft\u200B Edge", "Yemek tarifi")]
    [InlineData("Spotify Premium", "Spotify Premium")]
    public void CleansPageTitles(string title, string expected) => Assert.Equal(expected, ReminderContexts.PageTitle(title));

    [Fact]
    public async Task KeepsFrontThingWithReminder()
    {
        var reply = await _tools.RunQuickAsync(QuickIntents.Match("buna yarın akşam tekrar bakmamı hatırlat")!, CancellationToken.None);
        Assert.Contains("rapor.docx dosyası", reply!.Text, StringComparison.Ordinal);
        Assert.Contains("açayım mı", reply.Text, StringComparison.Ordinal);
        var reminder = Assert.Single(_reminders.Upcoming);
        Assert.Equal("rapor.docx", reminder.Context?.Label);

        // Kayıt dosyasından yeniden okununca bağlam kaybolmaz.
        var reloaded = new ReminderStore(Path.Combine(_temp.Path, "reminders.json"));
        Assert.Equal(reminder.Context, Assert.Single(reloaded.Upcoming).Context);
    }

    [Fact]
    public async Task PlainRemindersDoNotLookAtScreen()
    {
        await _tools.RunQuickAsync(QuickIntents.Match("yarın akşam annemi aramamı hatırlat")!, CancellationToken.None);
        Assert.Null(Assert.Single(_reminders.Upcoming).Context);
        Assert.Equal(0, _probes);
    }

    [Fact]
    public async Task SwitchOffKeepsNoContext()
    {
        _tools.Settings = new FridaySettings { ContextReminders = false };
        await _tools.RunQuickAsync(QuickIntents.Match("buna yarın akşam tekrar bakmamı hatırlat")!, CancellationToken.None);
        Assert.Null(Assert.Single(_reminders.Upcoming).Context);
        Assert.Equal(0, _probes);
    }

    [Fact]
    public async Task AsksToReopenWhenDue()
    {
        var context = new ReminderContext("dosya", Path.Combine(_temp.Path, "yok", "rapor.docx"), "rapor.docx");
        _reminders.Add(DateTime.Now.AddSeconds(-1), "buna tekrar bakmamı", DateTime.Now.AddHours(-1), context: context);
        var questions = new List<string>();
        var plain = new List<string>();
        _tools.ReminderQuestion += (_, text) => questions.Add(text);
        _tools.TimerElapsed += (_, text) => plain.Add(text);

        _tools.CheckReminders();

        var question = Assert.Single(questions);
        Assert.Empty(plain);
        Assert.EndsWith("O sırada önünde rapor.docx dosyası vardı; açayım mı?", question, StringComparison.Ordinal);
        Assert.True(_tools.HasPendingConfirmation);

        // "Evet": dosya taşınmışsa açmaya çalışmaz, söyler.
        var reply = await _tools.RunQuickAsync(new QuickCommand("onay", new Dictionary<string, string> { ["cevap"] = "evet" }), CancellationToken.None);
        Assert.Contains("artık eski yerinde değil", reply!.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void ReopenRejectsNonWebAddresses() =>
        Assert.Contains("açamadım", _tools.Reopen(new ReminderContext("sayfa", "file:///C:/Windows/notepad.exe", "x")).Text, StringComparison.Ordinal);

    public void Dispose()
    {
        _tools.Dispose();
        _http.Dispose();
        _temp.Dispose();
    }
}
