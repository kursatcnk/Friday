using System.Net;
using System.Net.Sockets;
using System.Text;
using Friday.Core;
using Friday.Infrastructure;

namespace Friday.UnitTests;

/// <summary>
/// Telefondan bilgisayara: güvenli dosya adı, sesli komut, yükleme sayfası ve sunucunun dosyayı alması (sınırlar, yarıda
/// kesilme, süre). Sunucu yalnızca 127.0.0.1'de, dosyalar yalnızca testin geçici klasörüne iner.
/// </summary>
public sealed class PhoneReceiveTests : IDisposable
{
    private static readonly DateTime Now = new(2026, 12, 3, 20, 15, 0);

    private readonly TempDirectory _temp = new();

    private string Inbox => Path.Combine(_temp.Path, "Telefondan");

    [Theory]
    [InlineData("Tatil fotoğrafı.jpg", "Tatil fotoğrafı.jpg")]
    [InlineData("../../Windows/evil.dll", "evil.dll")]
    [InlineData(@"..\..\x.txt", "x.txt")]
    [InlineData("C:\\Users\\a\\b.pdf", "b.pdf")]
    [InlineData("a:b*c?.txt", "a_b_c_.txt")]
    [InlineData("CON.txt", "_CON.txt")]
    [InlineData("nul", "_nul")]
    [InlineData("rapor. ", "rapor")]
    [InlineData(".htaccess", "htaccess")]
    [InlineData("", "telefondan-20261203-201500")]
    [InlineData("..", "telefondan-20261203-201500")]
    public void CleansFileNames(string raw, string expected) => Assert.Equal(expected, PhoneShareText.SafeFileName(raw, Now));

    [Fact]
    public void LimitsLongNamesButKeepsExtension()
    {
        var name = PhoneShareText.SafeFileName(new string('a', 300) + ".jpeg", Now);
        Assert.Equal(120, name.Length);
        Assert.EndsWith(".jpeg", name, StringComparison.Ordinal);
    }

    [Fact]
    public void ParsesUploadPathOnly()
    {
        var token = PhoneShareText.NewToken();
        Assert.Equal(token, PhoneShareText.UploadTokenOf("/yukle/" + token));
        Assert.Null(PhoneShareText.UploadTokenOf("/al/" + token));
        Assert.Null(PhoneShareText.TokenOf("/yukle/" + token));
    }

    [Theory]
    [InlineData("telefondan dosya al")]
    [InlineData("telefondaki fotoğrafları bilgisayara at")]
    [InlineData("telefonumdan bilgisayara dosya göndereceğim")]
    [InlineData("telefondan foto aktar")]
    [InlineData("telefondan bilgisayara fotoğraf atmak istiyorum")]
    public void RecognisesReceiveCommand(string sentence) => Assert.Equal("telefondan_al", QuickIntents.Match(sentence)?.Tool);

    [Theory]
    [InlineData("telefondan annemi ara")]
    [InlineData("telefondaki mesajları oku")]
    [InlineData("bunu telefonuma gönder")]
    public void LeavesOtherSentencesAlone(string sentence) => Assert.NotEqual("telefondan_al", QuickIntents.Match(sentence)?.Tool);

    [Fact]
    public async Task ReceivesFilesSafely()
    {
        var now = Now;
        using var share = new PhoneShare(0, IPAddress.Loopback, () => now, maxUpload: 4096);
        var offer = share.Share(ShareKind.Upload, Inbox, "Telefondan bilgisayara", IPAddress.Loopback)!;
        var received = new List<PhoneUpload>();
        share.Received += (_, upload) => { lock (received) { received.Add(upload); } };
        using var http = new HttpClient();

        // Sayfayı açmak hak yemez, sayfada gönderim yolu var.
        var page = await http.GetStringAsync(new Uri(offer.Url));
        Assert.Contains("Bilgisayara gönder", page, StringComparison.Ordinal);
        Assert.Contains("/yukle/", page, StringComparison.Ordinal);
        Assert.Equal(1, share.Active);

        var upload = new Uri(offer.Url.Replace("/al/", "/yukle/", StringComparison.Ordinal));
        Assert.Equal(HttpStatusCode.OK, await PostAsync(http, upload, "Tatil fotoğrafı.jpg", "ilk"u8.ToArray()));
        Assert.Equal(HttpStatusCode.OK, await PostAsync(http, upload, "Tatil fotoğrafı.jpg", "ikinci"u8.ToArray()));
        Assert.Equal(HttpStatusCode.OK, await PostAsync(http, upload, "../../kacak.txt", "x"u8.ToArray()));
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, await PostAsync(http, upload, "buyuk.bin", new byte[5000]));

        Assert.Equal("ilk", await File.ReadAllTextAsync(Path.Combine(Inbox, "Tatil fotoğrafı.jpg")));
        Assert.Equal("ikinci", await File.ReadAllTextAsync(Path.Combine(Inbox, "Tatil fotoğrafı (2).jpg")));
        Assert.True(File.Exists(Path.Combine(Inbox, "kacak.txt")));
        Assert.False(File.Exists(Path.Combine(_temp.Path, "kacak.txt")));
        Assert.False(File.Exists(Path.Combine(Inbox, "buyuk.bin")));
        Assert.Contains("ZoneId=3", await File.ReadAllTextAsync(Path.Combine(Inbox, "kacak.txt") + ":Zone.Identifier"), StringComparison.Ordinal);
        lock (received)
        {
            Assert.Equal(3, received.Count);
        }

        // Yanlış anahtar ve süresi dolmuş bağlantı.
        Assert.Equal(HttpStatusCode.NotFound, await PostAsync(http, new Uri($"http://127.0.0.1:{share.Port}/yukle/{new string('b', 32)}"), "a.txt", "a"u8.ToArray()));
        now += PhoneShareText.Life + TimeSpan.FromSeconds(1);
        Assert.Equal(HttpStatusCode.NotFound, await PostAsync(http, upload, "gec.txt", "a"u8.ToArray()));
        Assert.Equal(3, Directory.GetFiles(Inbox).Length);
    }

    [Fact]
    public async Task InterruptedUploadLeavesNothing()
    {
        using var share = new PhoneShare(0, IPAddress.Loopback);
        var offer = share.Share(ShareKind.Upload, Inbox, "Telefondan bilgisayara", IPAddress.Loopback)!;
        var path = new Uri(offer.Url).AbsolutePath.Replace("/al/", "/yukle/", StringComparison.Ordinal);
        using (var client = new TcpClient())
        {
            await client.ConnectAsync(IPAddress.Loopback, share.Port);
            var stream = client.GetStream();
            var head = $"POST {path} HTTP/1.1\r\nHost: 127.0.0.1\r\nX-Dosya-Adi: yarim.mp4\r\nContent-Length: 50000\r\n\r\n";
            await stream.WriteAsync(Encoding.ASCII.GetBytes(head));
            await stream.WriteAsync(new byte[1000]);
            await stream.FlushAsync();
        }

        // Sunucu bağlantının koptuğunu görüp yarım dosyayı silene kadar kısa bir süre beklenir.
        for (var wait = 0; wait < 50 && (!Directory.Exists(Inbox) || Directory.GetFiles(Inbox).Length > 0); wait++)
        {
            await Task.Delay(100);
            if (Directory.Exists(Inbox) && Directory.GetFiles(Inbox).Length == 0)
            {
                break;
            }
        }

        Assert.Empty(Directory.Exists(Inbox) ? Directory.GetFiles(Inbox) : []);
        Assert.Equal(1, share.Active);
    }

    [Fact]
    public async Task AnnouncesArrivalsOnceAndAsksToOpenFolder()
    {
        using var http = new HttpClient();
        var paths = new FridayPaths(_temp.Path);
        using var tools = new AssistantTools(http, new OllamaChatClient(http, new OllamaServer(paths, http)),
            new MemoryStore(Path.Combine(_temp.Path, "memory.json")), new PrivacyLedger(_temp.Path), new ChatStore(Path.Combine(_temp.Path, "chats")),
            new ReminderStore(Path.Combine(_temp.Path, "reminders.json")), new NoteStore(Path.Combine(_temp.Path, "notes.md")));
        var questions = new List<string>();
        tools.ReminderQuestion += (_, text) => questions.Add(text);

        tools.OnPhoneUpload(null, new PhoneUpload(Path.Combine(Inbox, "a.jpg"), 2L << 20));
        tools.OnPhoneUpload(null, new PhoneUpload(Path.Combine(Inbox, "b.jpg"), 1L << 20));
        tools.AnnounceArrivals();
        tools.AnnounceArrivals();

        Assert.Equal("Telefondan 2 dosya geldi (3,0 MB). Klasörü açayım mı?", Assert.Single(questions));
        Assert.True(tools.HasPendingConfirmation);

        tools.Settings = new FridaySettings { PhoneSend = false };
        var off = await tools.RunQuickAsync(QuickIntents.Match("telefondan dosya al")!, CancellationToken.None);
        Assert.Contains("kapalı", off!.Text, StringComparison.Ordinal);
    }

    private static async Task<HttpStatusCode> PostAsync(HttpClient http, Uri address, string name, byte[] body)
    {
        using var content = new ByteArrayContent(body);
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/octet-stream");
        using var request = new HttpRequestMessage(HttpMethod.Post, address) { Content = content };
        request.Headers.TryAddWithoutValidation("X-Dosya-Adi", Uri.EscapeDataString(name));
        using var response = await http.SendAsync(request);
        return response.StatusCode;
    }

    public void Dispose() => _temp.Dispose();
}
