using System.Net;
using System.Text;
using Friday.Core;
using Friday.Infrastructure;

namespace Friday.UnitTests;

/// <summary>
/// Tercüman modu ve "ekrana bak" kartı. Mikrofon açılmaz, gerçek ekran görüntüsü alınmaz, Ollama'ya gidilmez: ekran yerine
/// örnek bir resim, dil modeli yerine sabit cevap veren sahte bir HTTP işleyicisi kullanılır.
/// </summary>
public sealed class InterpreterTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    [Theory]
    [InlineData("tercüman modunu aç", "ac", "")]
    [InlineData("tercüman ol", "ac", "")]
    [InlineData("Almanca tercüman ol", "ac", "de")]
    [InlineData("rusça konuşan biriyle konuşacağım tercümanlık yap", "ac", "ru")]
    [InlineData("bana arapça tercümanlık yapar mısın", "ac", "ar")]
    [InlineData("çevirmen modunu başlat", "ac", "")]
    [InlineData("tercümanı kapat", "kapat", null)]
    [InlineData("tercüman modunu durdur", "kapat", null)]
    public void RecognisesInterpreterCommands(string sentence, string action, string? language)
    {
        var command = QuickIntents.Match(sentence);
        Assert.Equal("tercuman", command?.Tool);
        Assert.Equal(action, command!.Arguments["islem"]);
        if (language is not null)
        {
            Assert.Equal(language, command.Arguments.TryGetValue("dil", out var said) ? said : "");
        }
    }

    [Theory]
    [InlineData("tercüman nasıl olunur")]
    [InlineData("tercümanlık maaşları ne kadar")]
    [InlineData("bunu türkçeye çevir")]
    [InlineData("canlı altyazı aç")]
    public void LeavesOtherSentencesAlone(string sentence) => Assert.NotEqual("tercuman", QuickIntents.Match(sentence)?.Tool);

    [Theory]
    [InlineData("Almancaya", "de")]
    [InlineData("almanca", "de")]
    [InlineData("de", "de")]
    [InlineData("İngilizce", "en")]
    [InlineData("hollandaca", "nl")]
    [InlineData("çince", "zh")]
    public void FindsLanguages(string said, string code) => Assert.Equal(code, Interpreting.Find(said)?.Code);

    [Fact]
    public void UnknownLanguageFallsBackToEnglish()
    {
        Assert.Null(Interpreting.Find("klingonca"));
        Assert.Null(Interpreting.Find("türkçe"));
        Assert.Equal("en", Interpreting.Partner("xx").Code);
    }

    [Theory]
    [InlineData("tr", "de", "de")]
    [InlineData("az", "en", "en")]
    [InlineData("de", "de", "tr")]
    [InlineData("fr", "en", "tr")]
    [InlineData("", "en", "tr")]
    public void TurkishGoesToPartnerAndEverythingElseToTurkish(string detected, string partner, string target)
    {
        Assert.Equal(target, Interpreting.Target(detected, partner));
        Assert.Equal(target, CaptionText.Target(CaptionTranslation.Interpret, detected, partner));
    }

    [Fact]
    public void SpeaksInTheTargetLanguage()
    {
        Assert.Equal("tr", Interpreting.SpeechCode("tr"));
        Assert.Equal("de", Interpreting.SpeechCode("de"));
        Assert.Equal("zh-cn", Interpreting.SpeechCode("zh"));
        Assert.Contains("German", Interpreting.TranslationPrompt("de"), StringComparison.Ordinal);
        Assert.Contains("Türkçeye", Interpreting.TranslationPrompt("tr"), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Hey Friday", true)]
    [InlineData("Friday, tercümanı kapat", true)]
    [InlineData("Friday.", true)]
    [InlineData("tercümanı kapatır mısın", true)]
    [InlineData("I'm free on Friday", false)]
    [InlineData("Friday is my favourite day", false)]
    [InlineData("Yarın cuma buluşalım", false)]
    public void DoesNotTranslateWordsForFriday(string text, bool forFriday) => Assert.Equal(forFriday, Interpreting.IsForFriday(text));

    [Fact]
    public async Task InterpreterRespectsTheSwitchAndStopsOnlyWhenRunning()
    {
        using var http = new HttpClient(new FixedAnswer(""));
        using var tools = NewTools(http);
        using var whisper = new WhisperTranscriber();
        using var captions = new LiveCaptioner(whisper, new OllamaChatClient(http, new OllamaServer(new FridayPaths(_temp.Path), http)), new PrivacyLedger(_temp.Path));
        tools.Captions = captions;

        tools.Settings = new FridaySettings { Interpreter = false };
        var off = await tools.RunQuickAsync(QuickIntents.Match("tercüman modunu aç")!, CancellationToken.None);
        Assert.Contains("kapalı", off!.Text, StringComparison.Ordinal);
        Assert.False(captions.IsRunning);

        var stop = await tools.RunQuickAsync(QuickIntents.Match("tercümanı kapat")!, CancellationToken.None);
        Assert.Equal("Tercüman zaten kapalı.", stop!.Text);
    }

    [Fact]
    public void SettingsKeepTheirValues()
    {
        var read = JsonSettingsStore.Read(JsonSettingsStore.Write(new FridaySettings { Interpreter = false, InterpreterLanguage = "ru", ScreenLookCard = false }));
        Assert.False(read.Interpreter);
        Assert.Equal("ru", read.InterpreterLanguage);
        Assert.False(read.ScreenLookCard);
        var defaults = new FridaySettings();
        Assert.True(defaults.Interpreter);
        Assert.Equal("en", defaults.InterpreterLanguage);
        Assert.True(defaults.ScreenLookCard);
    }

    [Fact]
    public async Task ScreenLookShowsWhatFridaySawThenTheAnswer()
    {
        var handler = new FixedAnswer("Ekranda bir hata penceresi var.");
        using var http = new HttpClient(handler);
        using var tools = NewTools(http);
        var picture = new byte[] { 0xFF, 0xD8, 0xFF, 0xD9 };
        tools.CaptureScreen = whole => new CapturedScreen(picture, whole ? "Tüm ekran" : "Pencere", 10, 10);
        var events = new List<string>();
        ScreenLook? seen = null;
        tools.ScreenLookStarting += (_, _) => events.Add("starting");
        tools.ScreenLookStarted += (_, look) =>
        {
            events.Add("started");
            seen = look;
        };
        tools.ScreenLookAnswered += (_, answer) => events.Add("answer:" + answer);

        var call = new ToolCall("ekrana_bak", new Dictionary<string, string> { ["soru"] = "bu hata ne", ["tum_ekran"] = "evet" });
        var answer = await tools.ExecuteAsync(call, CancellationToken.None);

        Assert.Contains("hata penceresi", answer, StringComparison.Ordinal);
        Assert.Equal(["starting", "started", "answer:Ekranda bir hata penceresi var."], events);
        Assert.Same(picture, seen!.Jpeg);
        Assert.Equal("bu hata ne", seen.Question);
        Assert.Equal("Tüm ekran", seen.Title);
        Assert.Contains("\"images\"", handler.LastBody, StringComparison.Ordinal);

        // Kart kapalıysa görüntü ve cevap gösterilmez; bakış yine çalışır.
        events.Clear();
        tools.Settings = new FridaySettings { ScreenLookCard = false };
        await tools.ExecuteAsync(call, CancellationToken.None);
        Assert.Equal(["starting"], events);
    }

    [Fact]
    public async Task ScreenLookCardDoesNotHangWhenTheModelFails()
    {
        using var http = new HttpClient(new FixedAnswer("", HttpStatusCode.InternalServerError));
        using var tools = NewTools(http);
        tools.CaptureScreen = _ => new CapturedScreen([1, 2, 3], "Pencere", 10, 10);
        var answers = new List<string>();
        tools.ScreenLookAnswered += (_, answer) => answers.Add(answer);

        var call = new ToolCall("ekrana_bak", new Dictionary<string, string> { ["soru"] = "ne var", ["tum_ekran"] = "evet" });
        try
        {
            await tools.ExecuteAsync(call, CancellationToken.None);
        }
        catch (HttpRequestException)
        {
            // Araç hatayı kendisi de yakalayabilir; burada önemli olan kartın kapanma haberini alması.
        }

        Assert.Equal([""], answers);
    }

    private AssistantTools NewTools(HttpClient http)
    {
        var paths = new FridayPaths(_temp.Path);
        return new AssistantTools(http, new OllamaChatClient(http, new OllamaServer(paths, http)),
            new MemoryStore(Path.Combine(_temp.Path, "memory.json")), new PrivacyLedger(_temp.Path), new ChatStore(Path.Combine(_temp.Path, "chats")),
            new ReminderStore(Path.Combine(_temp.Path, "reminders.json")), new NoteStore(Path.Combine(_temp.Path, "notes.md")));
    }

    /// <summary>Ollama yerine: her isteğe aynı cevabı verir, son isteğin gövdesini saklar.</summary>
    private sealed class FixedAnswer(string content, HttpStatusCode status = HttpStatusCode.OK) : HttpMessageHandler
    {
        public string LastBody { get; private set; } = "";

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastBody = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
            var json = System.Text.Json.JsonSerializer.Serialize(new { message = new { content } });
            return new HttpResponseMessage(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        }
    }

    public void Dispose() => _temp.Dispose();
}
