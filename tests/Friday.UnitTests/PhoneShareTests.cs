using System.Net;
using Friday.Core;
using Friday.Infrastructure;

namespace Friday.UnitTests;

/// <summary>
/// Telefona gönder: anahtar ve adres, ev ağı denetimi, indirme başlığı, metin sayfası, sesli komutlar ve paylaşım sunucusu.
/// Sunucu yalnızca 127.0.0.1'de ve rastgele bir kapıda açılır (güvenlik duvarı sorusu çıkmaz); gerçek klasörlere dokunulmaz.
/// </summary>
public sealed class PhoneShareTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    [Fact]
    public void TokensAreLongAndParsedOnlyFromSharePath()
    {
        var token = PhoneShareText.NewToken();
        Assert.Matches("^[0-9a-f]{32}$", token);
        Assert.NotEqual(token, PhoneShareText.NewToken());
        Assert.Equal(token, PhoneShareText.TokenOf("/al/" + token));
        Assert.Null(PhoneShareText.TokenOf("/al/" + token[..10]));
        Assert.Null(PhoneShareText.TokenOf("/al/../" + token));
        Assert.Null(PhoneShareText.TokenOf("/" + token));
        Assert.Equal($"http://192.168.1.20:8766/al/{token}", PhoneShareText.Url("192.168.1.20", 8766, token));
    }

    [Theory]
    [InlineData("192.168.1.5", true)]
    [InlineData("10.0.0.7", true)]
    [InlineData("172.20.1.1", true)]
    [InlineData("127.0.0.1", true)]
    [InlineData("172.32.0.1", false)]
    [InlineData("8.8.8.8", false)]
    [InlineData("100.64.0.1", false)]
    public void AcceptsOnlyHomeNetwork(string address, bool expected) => Assert.Equal(expected, PhoneShareText.IsPrivate(IPAddress.Parse(address)));

    [Fact]
    public void BuildsDownloadHeaderWithTurkishName()
    {
        Assert.Equal("attachment; filename=\"Odev raporu.pdf\"; filename*=UTF-8''%C3%96dev%20raporu.pdf", PhoneShareText.ContentDisposition("Ödev raporu.pdf"));
        Assert.Equal("attachment; filename=\"Isik _a_.txt\"; filename*=UTF-8''I%C5%9F%C4%B1k%20%22a%22.txt", PhoneShareText.ContentDisposition("Işık \"a\".txt"));
        Assert.Equal("application/pdf", PhoneShareText.ContentType("a.PDF"));
        Assert.Equal("application/octet-stream", PhoneShareText.ContentType("a.xyz"));
    }

    [Fact]
    public void TextPageEscapesContent()
    {
        var page = PhoneShareText.TextPage("<script>alert(1)</script> & çay");
        Assert.Contains("&lt;script&gt;alert(1)&lt;/script&gt; &amp; ", page, StringComparison.Ordinal);
        Assert.DoesNotContain("<script>alert", page, StringComparison.Ordinal);
    }

    [Fact]
    public void LabelsWhatIsSent()
    {
        Assert.Equal("rapor.pdf (2,0 MB)", PhoneShareText.Label(ShareKind.File, @"E:\a\rapor.pdf", 2L << 20));
        Assert.Equal("example.com bağlantısı", PhoneShareText.Label(ShareKind.Link, "https://www.example.com/x"));
        Assert.Equal("metin (5 karakter)", PhoneShareText.Label(ShareKind.Text, "merha"));
    }

    [Theory]
    [InlineData("bunu telefonuma gönder", "on")]
    [InlineData("bu dosyayı telefona at", "on")]
    [InlineData("bu sayfayı telefonuma yolla", "on")]
    [InlineData("telefona gönder", "on")]
    [InlineData("kopyaladığım linki telefona gönder", "pano")]
    [InlineData("panodakini telefonuma at", "pano")]
    [InlineData("son indirdiğim dosyayı telefona gönder", "indirilen")]
    [InlineData("indirdiğimi telefonuma aktar", "indirilen")]
    public void RecognisesCommands(string sentence, string what)
    {
        var command = QuickIntents.Match(sentence);
        Assert.Equal("telefona_gonder", command?.Tool);
        Assert.Equal(what, command!.Arguments["ne"]);
    }

    [Theory]
    [InlineData("annemi telefonla ara")]
    [InlineData("telefonum nerede")]
    [InlineData("ahmete mesaj gönder")]
    [InlineData("telefonu sessize al")]
    public void LeavesOtherSentencesAlone(string sentence) => Assert.NotEqual("telefona_gonder", QuickIntents.Match(sentence)?.Tool);

    [Fact]
    public async Task ServesFileLinkAndTextThenExpires()
    {
        var now = new DateTime(2026, 12, 3, 15, 0, 0);
        using var share = new PhoneShare(0, IPAddress.Loopback, () => now);
        var file = Path.Combine(Directory.CreateDirectory(_temp.Path).FullName, "Ödev.txt");
        await File.WriteAllTextAsync(file, "merhaba telefon");

        var fileOffer = share.Share(ShareKind.File, file, "Ödev.txt", IPAddress.Loopback)!;
        var linkOffer = share.Share(ShareKind.Link, "https://example.com/yol?a=1", "example.com bağlantısı", IPAddress.Loopback)!;
        var textOffer = share.Share(ShareKind.Text, "<b>kod</b> 1234", "metin", IPAddress.Loopback)!;
        Assert.True(share.IsListening);
        Assert.Equal(3, share.Active);
        Assert.StartsWith($"http://127.0.0.1:{share.Port}/al/", fileOffer.Url, StringComparison.Ordinal);
        Assert.Equal(now + PhoneShareText.Life, fileOffer.Expires);

        var delivered = new List<string>();
        share.Delivered += (_, label) => { lock (delivered) { delivered.Add(label); } };
        using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false });

        using (var response = await http.GetAsync(new Uri(fileOffer.Url)))
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("merhaba telefon", await response.Content.ReadAsStringAsync());
            Assert.Equal("Ödev.txt", response.Content.Headers.ContentDisposition?.FileNameStar);
        }

        using (var response = await http.GetAsync(new Uri(linkOffer.Url)))
        {
            Assert.Equal(HttpStatusCode.Found, response.StatusCode);
            Assert.Equal(new Uri("https://example.com/yol?a=1"), response.Headers.Location);
        }

        using (var response = await http.GetAsync(new Uri(textOffer.Url)))
        {
            var page = await response.Content.ReadAsStringAsync();
            Assert.Contains("&lt;b&gt;kod&lt;/b&gt; 1234", page, StringComparison.Ordinal);
        }

        using (var response = await http.GetAsync(new Uri($"http://127.0.0.1:{share.Port}/al/{new string('a', 32)}")))
        {
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        // Dosya en çok 3 kez iner.
        for (var index = 0; index < PhoneShareText.FileDownloads - 1; index++)
        {
            using var again = await http.GetAsync(new Uri(fileOffer.Url));
            Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        }

        using (var response = await http.GetAsync(new Uri(fileOffer.Url)))
        {
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        // Süre dolunca bağlantılar kapanır, paylaşım kalmayınca dinleyici de kapanır.
        now += PhoneShareText.Life + TimeSpan.FromSeconds(1);
        Assert.Null(share.Take(new Uri(linkOffer.Url).AbsolutePath, IPAddress.Loopback));
        share.Sweep();
        Assert.Equal(0, share.Active);
        Assert.False(share.IsListening);
        lock (delivered)
        {
            Assert.Contains("Ödev.txt", delivered);
        }
    }

    [Fact]
    public void RefusesClientsOutsideHomeNetwork()
    {
        using var share = new PhoneShare(0, IPAddress.Loopback);
        var offer = share.Share(ShareKind.Text, "gizli", "metin", IPAddress.Loopback)!;
        var path = new Uri(offer.Url).AbsolutePath;
        Assert.Null(share.Take(path, IPAddress.Parse("8.8.8.8")));
        Assert.NotNull(share.Take(path, IPAddress.Parse("192.168.1.40")));
        share.CancelAll();
        Assert.False(share.IsListening);
        Assert.Null(share.Take(path, IPAddress.Loopback));
    }

    [Fact]
    public async Task SwitchOffIsRespected()
    {
        using var http = new HttpClient();
        var paths = new FridayPaths(_temp.Path);
        using var tools = new AssistantTools(http, new OllamaChatClient(http, new OllamaServer(paths, http)),
            new MemoryStore(Path.Combine(_temp.Path, "memory.json")), new PrivacyLedger(_temp.Path), new ChatStore(Path.Combine(_temp.Path, "chats")),
            new ReminderStore(Path.Combine(_temp.Path, "reminders.json")), new NoteStore(Path.Combine(_temp.Path, "notes.md")))
        {
            Settings = new FridaySettings { PhoneSend = false }
        };

        var reply = await tools.RunQuickAsync(QuickIntents.Match("bunu telefonuma gönder")!, CancellationToken.None);
        Assert.Contains("kapalı", reply!.Text, StringComparison.Ordinal);
        Assert.Contains("kapalı", tools.ShareToPhone("https://example.com"), StringComparison.Ordinal);
    }

    public void Dispose() => _temp.Dispose();
}
