using System.Net;
using Friday.Core;
using Friday.Infrastructure;

namespace Friday.UnitTests;

/// <summary>
/// Ayarlar › Akıllı yardımcılar altındaki seçenekler: her biri kaydedilip geri okunur ve gerçekten uygulanır (zaman makinesi
/// sınırları, telefon bağlantısının süresi ve dosya sınırı, gelen dosyalar klasörü, dosya gelince ne yapılacağı). Sunucu
/// yalnızca 127.0.0.1'de çalışır; dosyalar yalnızca testin geçici klasörüne yazılır, Gezgin açılmaz.
/// </summary>
public sealed class SettingParameterTests : IDisposable
{
    private static readonly DateTime Now = new(2026, 12, 3, 20, 15, 0);

    private readonly TempDirectory _temp = new();
    private readonly HttpClient _http = new();

    [Fact]
    public void DefaultsMatchEarlierBehaviour()
    {
        var settings = new FridaySettings();
        var limits = FileHistoryLimits.From(settings);
        Assert.Equal(FileHistory.MaxTotalBytes, limits.MaxTotalBytes);
        Assert.Equal(FileHistory.MaxFileBytes, limits.MaxFileBytes);
        Assert.Equal(FileHistory.KeepDays, limits.KeepDays);
        Assert.Empty(limits.Excluded);
        Assert.Equal(10, settings.PhoneLinkMinutes);
        Assert.Equal(4, settings.PhoneMaxFileGb);
        Assert.Equal("sor", settings.PhoneArrival);
        Assert.Equal("", settings.PhoneInboxFolder);
    }

    [Fact]
    public void SavesAndReadsBackEveryParameter()
    {
        var settings = new FridaySettings
        {
            FileHistoryMaxTotalGb = 25, FileHistoryKeepDays = 30, FileHistoryMaxFileMb = 500, FileHistoryExcluded = ".psd, .zip",
            PhoneLinkMinutes = 30, PhoneInboxFolder = @"D:\Telefon", PhoneArrival = "sessiz", PhoneMaxFileGb = 10
        };

        var read = JsonSettingsStore.Read(JsonSettingsStore.Write(settings));

        Assert.Equal(25, read.FileHistoryMaxTotalGb);
        Assert.Equal(30, read.FileHistoryKeepDays);
        Assert.Equal(500, read.FileHistoryMaxFileMb);
        Assert.Equal(".psd, .zip", read.FileHistoryExcluded);
        Assert.Equal(30, read.PhoneLinkMinutes);
        Assert.Equal(@"D:\Telefon", read.PhoneInboxFolder);
        Assert.Equal("sessiz", read.PhoneArrival);
        Assert.Equal(10, read.PhoneMaxFileGb);
    }

    [Fact]
    public void TurnsSettingsIntoLimitsAndClampsNonsense()
    {
        var limits = FileHistoryLimits.From(new FridaySettings { FileHistoryMaxTotalGb = 5, FileHistoryKeepDays = 90, FileHistoryMaxFileMb = 50, FileHistoryExcluded = "psd; *.ZIP .mp3" });
        Assert.Equal(5L << 30, limits.MaxTotalBytes);
        Assert.Equal(90, limits.KeepDays);
        Assert.Equal(50L << 20, limits.MaxFileBytes);
        Assert.Equal([".psd", ".zip", ".mp3"], limits.Excluded);

        var odd = FileHistoryLimits.From(new FridaySettings { FileHistoryMaxTotalGb = 0, FileHistoryKeepDays = -5, FileHistoryMaxFileMb = 0 });
        Assert.Equal(1L << 30, odd.MaxTotalBytes);
        Assert.Equal(7, odd.KeepDays);
        Assert.Equal(1L << 20, odd.MaxFileBytes);
        Assert.Empty(FileHistory.ParseExtensions(" , . ;"));
    }

    [Fact]
    public void FileRulesHonourSizeAndExcludedExtensions()
    {
        var limits = FileHistoryLimits.Default with { MaxFileBytes = 50L << 20, Excluded = [".psd"] };
        Assert.True(FileHistory.ShouldKeep("rapor.docx", 40L << 20, limits));
        Assert.False(FileHistory.ShouldKeep("sunum.pptx", 60L << 20, limits));
        Assert.True(FileHistory.ShouldKeep("sunum.pptx", 60L << 20));
        Assert.False(FileHistory.ShouldKeep("Afiş.PSD", 1000, limits));
        Assert.True(FileHistory.ShouldKeep("Afiş.PSD", 1000));
    }

    [Fact]
    public void KeepDaysDecidesHowLongOldVersionsStay()
    {
        FileVersion[] versions = [new("a", "r", Now.AddHours(-1), 1), new("b", "r", Now.AddDays(-45), 1), new("c", "r", Now.AddDays(-100), 1)];
        Assert.Empty(FileHistory.Thin(versions, Now));
        Assert.Equal(["c"], FileHistory.Thin(versions, Now, keepDays: 90).Select(version => version.Path));
        Assert.Equal(["b", "c"], FileHistory.Thin(versions, Now, keepDays: 30).Select(version => version.Path));
    }

    [Fact]
    public void TimeMachineAppliesTheChosenLimits()
    {
        var source = Directory.CreateDirectory(Path.Combine(_temp.Path, "Belgeler")).FullName;
        using var machine = new FileTimeMachine(Path.Combine(_temp.Path, "file-history"))
        {
            Limits = FileHistoryLimits.Default with { MaxFileBytes = 100, Excluded = [".psd"], KeepDays = 30 }
        };
        var big = Path.Combine(source, "buyuk.txt");
        File.WriteAllText(big, new string('x', 200));
        var excluded = Path.Combine(source, "afis.psd");
        File.WriteAllText(excluded, "katman");
        var small = Path.Combine(source, "not.txt");

        Assert.Null(machine.Keep(big, Now));
        Assert.Null(machine.Keep(excluded, Now));
        File.WriteAllText(small, "eski");
        Assert.NotNull(machine.Keep(small, Now.AddDays(-40)));
        File.WriteAllText(small, "yeni");
        Assert.NotNull(machine.Keep(small, Now));
        Assert.Single(machine.Versions(small)); // 30 günden eski sürüm silindi

        machine.Limits = machine.Limits with { KeepDays = 180 };
        for (var day = 3; day >= 1; day--)
        {
            File.WriteAllText(small, "sürüm " + day + new string('-', 40));
            machine.Keep(small, Now.AddDays(-day * 8));
        }

        Assert.Equal(4, machine.Versions(small).Count);
        machine.Limits = machine.Limits with { MaxTotalBytes = 10 };
        machine.Prune();
        Assert.Single(machine.Versions(small)); // toplam yer küçülünce en yeni sürüm kalır
    }

    [Fact]
    public void ApplyingSettingsHandsLimitsToTheTimeMachine()
    {
        using var tools = NewTools();
        using var machine = new FileTimeMachine(Path.Combine(_temp.Path, "file-history"));
        tools.TimeMachine = machine;
        tools.ApplyFileHistory(new FridaySettings { FileHistory = false, FileHistoryMaxTotalGb = 25, FileHistoryKeepDays = 90, FileHistoryMaxFileMb = 50, FileHistoryExcluded = ".psd" });
        Assert.Equal(25L << 30, machine.Limits.MaxTotalBytes);
        Assert.Equal(90, machine.Limits.KeepDays);
        Assert.Equal(50L << 20, machine.Limits.MaxFileBytes);
        Assert.Equal([".psd"], machine.Limits.Excluded);
    }

    [Fact]
    public async Task PhoneLinkUsesChosenLifeAndFileLimit()
    {
        var now = Now;
        using var share = new PhoneShare(0, IPAddress.Loopback, () => now);
        var offer = share.Share(ShareKind.Upload, Path.Combine(_temp.Path, "Gelen"), "Telefondan bilgisayara", IPAddress.Loopback,
            life: TimeSpan.FromMinutes(30), maxFile: 10)!;
        Assert.Equal(Now.AddMinutes(30), offer.Expires);
        using var http = new HttpClient();
        var upload = new Uri(offer.Url.Replace("/al/", "/yukle/", StringComparison.Ordinal));

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, await PostAsync(http, upload, "buyuk.bin", new byte[11]));
        now = Now.AddMinutes(20); // varsayılan 10 dakika geçti, seçilen 30 dakika geçmedi
        Assert.Equal(HttpStatusCode.OK, await PostAsync(http, upload, "kucuk.bin", new byte[10]));
        now = Now.AddMinutes(31);
        Assert.Equal(HttpStatusCode.NotFound, await PostAsync(http, upload, "gec.bin", new byte[1]));
        Assert.Equal("kucuk.bin", Path.GetFileName(Assert.Single(Directory.GetFiles(Path.Combine(_temp.Path, "Gelen")))));
    }

    [Fact]
    public void ArrivalModeAsksOpensOrStaysQuiet()
    {
        using var tools = NewTools();
        var questions = new List<string>();
        var said = new List<string>();
        var opened = new List<string>();
        tools.ReminderQuestion += (_, text) => questions.Add(text);
        tools.TimerElapsed += (_, text) => said.Add(text);
        tools.OpenArrivalFolder = opened.Add;
        var inbox = Path.Combine(_temp.Path, "Gelen");

        tools.Settings = new FridaySettings { PhoneArrival = "sessiz" };
        tools.OnPhoneUpload(null, new PhoneUpload(Path.Combine(inbox, "a.jpg"), 1L << 20));
        tools.AnnounceArrivals();
        Assert.Empty(questions);
        Assert.Empty(said);
        Assert.Empty(opened);
        Assert.False(tools.HasPendingConfirmation);

        tools.Settings = new FridaySettings { PhoneArrival = "ac" };
        tools.OnPhoneUpload(null, new PhoneUpload(Path.Combine(inbox, "b.jpg"), 1L << 20));
        tools.AnnounceArrivals();
        Assert.Equal([inbox], opened);
        Assert.Equal("Telefondan b.jpg geldi (1,0 MB), klasörü açtım.", Assert.Single(said));
        Assert.Empty(questions);

        tools.Settings = new FridaySettings { PhoneArrival = "sor" };
        tools.OnPhoneUpload(null, new PhoneUpload(Path.Combine(inbox, "c.jpg"), 1L << 20));
        tools.AnnounceArrivals();
        Assert.Equal("Telefondan c.jpg geldi (1,0 MB). Klasörü açayım mı?", Assert.Single(questions));
        Assert.True(tools.HasPendingConfirmation);
        Assert.Single(opened);
    }

    [Fact]
    public async Task ReceiveCommandUsesChosenFolderAndMinutes()
    {
        using var tools = NewTools();
        var inbox = Path.Combine(_temp.Path, "Seçilen klasör");
        using var share = new PhoneShare(0, IPAddress.Loopback);
        tools.Phone = share;
        PhoneShareOffer? shown = null;
        tools.ShareReady += (_, offer) => shown = offer;
        tools.Settings = new FridaySettings { PhoneInboxFolder = "\"" + inbox + "\"", PhoneLinkMinutes = 5 };

        var reply = await tools.RunQuickAsync(QuickIntents.Match("telefondan dosya al")!, CancellationToken.None);

        // Ev ağı yoksa (bazı test makineleri) adres açılmaz; o durumda yalnızca yanıt denetlenir.
        if (shown is null)
        {
            Assert.Contains("ev ağına", reply!.Text, StringComparison.Ordinal);
            return;
        }

        Assert.Contains("Seçilen klasör klasörüne", reply!.Text, StringComparison.Ordinal);
        Assert.Contains("5 dakika", reply.Text, StringComparison.Ordinal);
        Assert.InRange(shown.Expires - DateTime.Now, TimeSpan.FromMinutes(4), TimeSpan.FromMinutes(5));

        // Adres ev ağındaki IP'yi gösterir; sunucu yalnızca 127.0.0.1'i dinlediği için yükleme oradan yapılır.
        var upload = new Uri($"http://127.0.0.1:{share.Port}" + new Uri(shown.Url).AbsolutePath.Replace("/al/", "/yukle/", StringComparison.Ordinal));
        Assert.Equal(HttpStatusCode.OK, await PostAsync(_http, upload, "foto.jpg", [1, 2, 3]));
        Assert.True(File.Exists(Path.Combine(inbox, "foto.jpg")));
    }

    private AssistantTools NewTools()
    {
        var paths = new FridayPaths(_temp.Path);
        return new AssistantTools(_http, new OllamaChatClient(_http, new OllamaServer(paths, _http)),
            new MemoryStore(Path.Combine(_temp.Path, "memory.json")), new PrivacyLedger(_temp.Path), new ChatStore(Path.Combine(_temp.Path, "chats")),
            new ReminderStore(Path.Combine(_temp.Path, "reminders.json")), new NoteStore(Path.Combine(_temp.Path, "notes.md")));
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

    public void Dispose()
    {
        _http.Dispose();
        _temp.Dispose();
    }
}
