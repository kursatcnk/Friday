using Friday.Core;
using Friday.Infrastructure;

namespace Friday.UnitTests;

/// <summary>
/// Sesle açılan dosya: penceresi bulunup öne getirilir (eskiden öndeki pencerenin arkasında kalıyordu) ve "açar mısın
/// dosyayı" az önce bulunan dosyayı yeniden açar. Gerçek pencere ya da dosya açılmaz.
/// </summary>
public sealed class OpenFileTests
{
    private static OpenWindow Window(int handle, string process, string title) => new(handle, handle, process, title);

    [Fact]
    public void FindsTheNewViewerWindow()
    {
        var before = new Dictionary<IntPtr, string> { [1] = "Ödev teslimi - Classroom - Google Chrome", [2] = "Spotify" };
        var windows = new[] { Window(1, "chrome", "Ödev teslimi - Classroom - Google Chrome"), Window(2, "Spotify", "Spotify"), Window(3, "msedge", "Ödev.pdf - Microsoft Edge") };
        Assert.Equal(3, (int)Friday.Infrastructure.Desktop.OpenedFileWindow(windows, before, "Ödev.pdf")!.Handle);
    }

    [Fact]
    public void FindsANewTabInAnOpenBrowser()
    {
        var before = new Dictionary<IntPtr, string> { [1] = "Haberler - Microsoft Edge", [2] = "Ödev teslimi - Google Chrome" };
        var windows = new[] { Window(2, "chrome", "Ödev teslimi - Google Chrome"), Window(1, "msedge", "Ödev - Profil 1 - Microsoft Edge") };
        Assert.Equal(1, (int)Friday.Infrastructure.Desktop.OpenedFileWindow(windows, before, "Ödev.pdf")!.Handle);
    }

    [Fact]
    public void FindsNothingWhenNoWindowAppeared()
    {
        var before = new Dictionary<IntPtr, string> { [1] = "Ödev teslimi - Google Chrome" };
        Assert.Null(Friday.Infrastructure.Desktop.OpenedFileWindow([Window(1, "chrome", "Ödev teslimi - Google Chrome")], before, "Ödev.pdf"));
    }

    [Theory]
    [InlineData("Açar mısın dosyayı?")]
    [InlineData("Dosyayı açar mısın?")]
    [InlineData("dosyayı tekrar aç")]
    [InlineData("Açmadın dosyayı.")]
    [InlineData("açmadın ki")]
    [InlineData("pdf açılmadı")]
    public void OpensTheFoundFileAgain(string sentence)
    {
        var command = QuickIntents.Match(sentence);
        Assert.Equal("dosya_ac", command?.Tool);
        Assert.True(command!.Tentative);
        Assert.Equal("1", command.Arguments["numara"]);
    }

    [Fact]
    public async Task WithoutASearchTheSentenceGoesToTheModel()
    {
        using var temp = new TempDirectory();
        using var http = new HttpClient();
        var paths = new FridayPaths(temp.Path);
        var tools = new AssistantTools(http, new OllamaChatClient(http, new OllamaServer(paths, http)),
            new MemoryStore(Path.Combine(temp.Path, "memory.json")), new PrivacyLedger(temp.Path), new ChatStore(Path.Combine(temp.Path, "chats")),
            new ReminderStore(Path.Combine(temp.Path, "reminders.json")), new NoteStore(Path.Combine(temp.Path, "notes.md")));
        Assert.Null(await tools.RunQuickAsync(QuickIntents.Match("açar mısın dosyayı")!, CancellationToken.None));
    }
}

/// <summary>"Masaüstündeki ödev pdf'ini aç" ve "ödev klasörünü aç" dil modeline gitmez.</summary>
public sealed class FastFileOpenTests
{
    [Theory]
    [InlineData("Masa üstünde bulunan ödev pdf'ini açar mısın?", "ödev", "pdf", "masaustu")]
    [InlineData("Masal üstündeki ödev PDF'den açar mısın?", "ödev", "pdf", "masaustu")]
    [InlineData("Masaüstündeki ödev pdf'ini aç.", "ödev", "pdf", "masaustu")]
    [InlineData("ödev pdf'ini aç", "ödev", "pdf", "")]
    [InlineData("son indirdiğim pdf'i aç", "", "pdf", "indirilenler")]
    [InlineData("bilişim hukuku word dosyasını açar mısın", "bilişim hukuku", "word", "")]
    [InlineData("belgelerimdeki rapor sunumunu aç", "rapor", "sunum", "belgeler")]
    public void OpensAFileWithoutTheModel(string sentence, string name, string kind, string folder)
    {
        var command = QuickIntents.Match(sentence);
        Assert.Equal("dosya_bul", command?.Tool);
        Assert.False(command!.Tentative);
        Assert.Equal(name, command.Arguments.GetValueOrDefault("arama") ?? "");
        Assert.Equal(kind, command.Arguments.GetValueOrDefault("tur") ?? "");
        Assert.Equal(folder, command.Arguments.GetValueOrDefault("klasor") ?? "");
        Assert.Equal("evet", command.Arguments["ac"]);
    }

    [Theory]
    [InlineData("Ödev klasörünü aç.", "ödev", "")]
    [InlineData("masaüstündeki ödev klasörünü açar mısın", "ödev", "masaustu")]
    public void OpensAFolder(string sentence, string name, string folder)
    {
        var command = QuickIntents.Match(sentence);
        Assert.Equal("klasor_ac", command?.Tool);
        Assert.Equal(name, command!.Arguments["ad"]);
        Assert.Equal(folder, command.Arguments.GetValueOrDefault("klasor") ?? "");
    }

    [Theory]
    [InlineData("excel'i aç")]
    [InlineData("word aç")]
    [InlineData("bu pdf'i aç")]
    [InlineData("yeni bir word belgesi aç")]
    [InlineData("Spotify'ı aç")]
    public void LeavesAppsAndOtherRequestsAlone(string sentence) =>
        Assert.True(QuickIntents.Match(sentence)?.Tool is not ("dosya_bul" or "klasor_ac"));

    [Theory]
    [InlineData("Kısaca bu pdf'i analiz eder misin?")]
    [InlineData("Kısaca bu pdf'i analiz eder misin? Ne anlatıyor?")]
    [InlineData("bu pdf ne anlatıyor")]
    public void AsksAboutTheOpenDocument(string sentence) => Assert.Equal("onumdeki", QuickIntents.Match(sentence)?.Tool);
}
