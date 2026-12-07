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
        Assert.Equal(3, (int)Desktop.OpenedFileWindow(windows, before, "Ödev.pdf")!.Handle);
    }

    [Fact]
    public void FindsANewTabInAnOpenBrowser()
    {
        var before = new Dictionary<IntPtr, string> { [1] = "Haberler - Microsoft Edge", [2] = "Ödev teslimi - Google Chrome" };
        var windows = new[] { Window(2, "chrome", "Ödev teslimi - Google Chrome"), Window(1, "msedge", "Ödev - Profil 1 - Microsoft Edge") };
        Assert.Equal(1, (int)Desktop.OpenedFileWindow(windows, before, "Ödev.pdf")!.Handle);
    }

    [Fact]
    public void FindsNothingWhenNoWindowAppeared()
    {
        var before = new Dictionary<IntPtr, string> { [1] = "Ödev teslimi - Google Chrome" };
        Assert.Null(Desktop.OpenedFileWindow([Window(1, "chrome", "Ödev teslimi - Google Chrome")], before, "Ödev.pdf"));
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
