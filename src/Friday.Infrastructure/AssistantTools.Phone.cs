using Friday.Core;

namespace Friday.Infrastructure;

/// <summary>Telefona gönder (bkz. <see cref="PhoneShare"/>): öndeki dosya ya da sayfa, panodaki, son indirilen.</summary>
public sealed partial class AssistantTools
{
    /// <summary>Ev ağı paylaşımı (FridayAssistant verir).</summary>
    public PhoneShare? Phone { get; set; }

    /// <summary>Paylaşım hazır; App QR kodunu Friday'in kendi penceresinde gösterir.</summary>
    public event EventHandler<PhoneShareOffer>? ShareReady;

    /// <summary>Telefondan gelen dosyalar (yeri İndirilenler › Telefondan); App QR kartındaki sayıyı günceller.</summary>
    public event EventHandler<PhoneUpload>? PhoneFileArrived;

    /// <summary>Telefondan gelenlerin ineceği klasör (testlerde geçici bir klasör).</summary>
    internal string? PhoneInbox { get; set; }

    /// <summary>Gelen dosyaların klasörünü açan iş (testlerde Gezgin açılmasın diye değiştirilir).</summary>
    internal Action<string>? OpenArrivalFolder { get; set; }

    /// <summary>"İndirilenler › Telefondan" ya da seçilen klasörün adı.</summary>
    private static string InboxName(string inbox) =>
        string.Equals(inbox, Path.Combine(WatchService.DownloadsFolder(), "Telefondan"), StringComparison.OrdinalIgnoreCase)
            ? "İndirilenler › Telefondan"
            : Path.GetFileName(inbox.TrimEnd(Path.DirectorySeparatorChar)) is { Length: > 0 } name ? name : inbox;

    private int PhoneLinkMinutes => Math.Clamp(Settings.PhoneLinkMinutes, 1, 60);

    private TimeSpan PhoneLinkLife => TimeSpan.FromMinutes(PhoneLinkMinutes);

    /// <summary>Gelenlerin klasörü: ayarlarda tam bir yol yazılıysa o, yoksa İndirilenler › Telefondan.</summary>
    private string PhoneInboxFolder()
    {
        if (PhoneInbox is { } inbox)
        {
            return inbox;
        }

        var chosen = Environment.ExpandEnvironmentVariables(Settings.PhoneInboxFolder.Trim().Trim('"'));
        return chosen.Length > 0 && Path.IsPathFullyQualified(chosen) ? chosen : Path.Combine(WatchService.DownloadsFolder(), "Telefondan");
    }

    private readonly List<PhoneUpload> _arrivals = [];
    private Timer? _arrivalTimer;

    /// <summary>"Telefondan dosya al": yükleme sayfasının QR kodu gösterilir; dosyalar geldikçe toplu haber verilir.</summary>
    private QuickReply PhoneReceiveCommand()
    {
        if (!Settings.PhoneSend)
        {
            return new QuickReply("Telefonla dosya alıp verme kapalı. Ayarlar › Akıllı yardımcılar bölümünden açabilirsin.");
        }

        if (Phone is not { } phone)
        {
            return new QuickReply("Telefondan dosya alma şu an kullanılamıyor.");
        }

        phone.Received -= OnPhoneUpload;
        phone.Received += OnPhoneUpload;
        var inbox = PhoneInboxFolder();
        PhoneShareOffer? offer;
        try
        {
            offer = phone.Share(ShareKind.Upload, inbox, PhoneShareText.Label(ShareKind.Upload, inbox), life: PhoneLinkLife,
                maxFile: Math.Clamp(Settings.PhoneMaxFileGb, 1, 50) * (1L << 30));
        }
        catch (System.Net.Sockets.SocketException exception)
        {
            FridayLog.Warn($"Telefondan alma açılamadı: {exception.Message}");
            return new QuickReply($"Alma adresini açamadım ({PhoneShare.DefaultPort} numaralı kapı başka bir uygulamada olabilir).");
        }

        if (offer is null)
        {
            return new QuickReply("Bilgisayar bir ev ağına (Wi-Fi ya da kablo) bağlı görünmüyor; telefondan dosya alamam.");
        }

        ledger.Record(DataFlow.Local, "Telefondan al", $"Ev ağında {PhoneLinkMinutes} dakikalık yükleme adresi açıldı (bulut yok)");
        ShareReady?.Invoke(this, offer);
        return new QuickReply($"Ekrandaki QR kodu telefonla okut, açılan sayfadan fotoğraf ya da dosya seç. {InboxName(inbox)} klasörüne inecek; bağlantı {PhoneLinkMinutes} dakika açık.");
    }

    /// <summary>Bir dosya geldi: kart güncellenir; 4 saniye başka dosya gelmezse hepsi için tek cümle söylenir.</summary>
    internal void OnPhoneUpload(object? sender, PhoneUpload upload)
    {
        ledger.Record(DataFlow.Local, "Telefondan al", $"{Path.GetFileName(upload.Path)} ({FileHistory.Size(upload.Size)}) geldi");
        PhoneFileArrived?.Invoke(this, upload);
        lock (_arrivals)
        {
            _arrivals.Add(upload);
            _arrivalTimer ??= new Timer(_ => FridayLog.Guard("Telefondan gelenler", AnnounceArrivals), null, Timeout.Infinite, Timeout.Infinite);
            _arrivalTimer.Change(TimeSpan.FromSeconds(4), Timeout.InfiniteTimeSpan);
        }
    }

    /// <summary>"Telefondan 3 dosya geldi (12,4 MB). Klasörü açayım mı?"</summary>
    internal void AnnounceArrivals()
    {
        List<PhoneUpload> batch;
        lock (_arrivals)
        {
            batch = [.. _arrivals];
            _arrivals.Clear();
        }

        if (batch.Count == 0)
        {
            return;
        }

        var folder = Path.GetDirectoryName(batch[0].Path)!;
        var what = batch.Count == 1 ? Path.GetFileName(batch[0].Path) : $"{batch.Count} dosya";
        var arrived = $"Telefondan {what} geldi ({FileHistory.Size(batch.Sum(item => item.Size))})";
        var open = OpenArrivalFolder ?? Launch;
        switch (Settings.PhoneArrival)
        {
            case "sessiz":
                // Ayarlarda "Sessiz": yalnızca QR kartındaki sayı güncellenir.
                return;
            case "ac":
                open(folder);
                TimerElapsed?.Invoke(this, arrived + ", klasörü açtım.");
                return;
        }

        var question = arrived + ". Klasörü açayım mı?";
        Ask("telefondan_al", _ =>
        {
            open(folder);
            return Task.FromResult(new QuickReply("Açtım.", Silent: true));
        });
        if (ReminderQuestion is { } handler)
        {
            handler(this, question);
        }
        else
        {
            TimerElapsed?.Invoke(this, question);
        }
    }

    /// <summary>Pano sayfasındaki "Telefona gönder" düğmesi: kayıttaki bağlantıyı ya da metni gönderir.</summary>
    public string ShareToPhone(string text) => ShareValue(text).Text;

    private QuickReply PhoneSendCommand(string what)
    {
        if (!Settings.PhoneSend)
        {
            return new QuickReply("Telefona gönderme kapalı. Ayarlar › Akıllı yardımcılar bölümünden açabilirsin.");
        }

        switch (Simplify(what))
        {
            case "pano":
                var copied = Clipboard.Entries.Count > 0 ? Clipboard.Entries[0].Text : ClipboardText.Get();
                return copied.Trim().Length == 0
                    ? new QuickReply("Panoda gönderebileceğim bir şey yok.")
                    : ShareValue(copied);
            case "indirilen":
                return LatestDownload() is { } download
                    ? Share(ShareKind.File, download)
                    : new QuickReply("İndirilenler klasöründe gönderebileceğim bir dosya bulamadım.");
            default:
                if (ActiveWindow is { } window)
                {
                    if (FrontDocument.FileName(window.Title) is { } name && FindFrontFile(name) is { } file)
                    {
                        return Share(ShareKind.File, file);
                    }

                    if (Desktop.BrowserAddress(window) is { } address && WebAddress(address) is { } link)
                    {
                        return Share(ShareKind.Link, link);
                    }
                }

                return new QuickReply("Önünde gönderebileceğim bir dosya ya da sayfa bulamadım. \"Kopyaladığımı telefona gönder\" ya da \"son indirdiğim dosyayı telefona gönder\" diyebilirsin.");
        }
    }

    /// <summary>Metin bir bağlantı içeriyorsa bağlantı, değilse metin olarak gönderilir.</summary>
    private QuickReply ShareValue(string text)
    {
        if (!Settings.PhoneSend)
        {
            return new QuickReply("Telefona gönderme kapalı. Ayarlar › Akıllı yardımcılar bölümünden açabilirsin.");
        }

        return ClipKinds.Of(text) == ClipKind.Link && WebAddress(text.Trim()) is { } link
            ? Share(ShareKind.Link, link)
            : Share(ShareKind.Text, text.Trim().Length > 20_000 ? text.Trim()[..20_000] : text.Trim());
    }

    /// <summary>"www.example.com" → "https://www.example.com/"; yalnızca http ve https.</summary>
    private static string? WebAddress(string text)
    {
        var address = text.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? "https://" + text : text;
        return Uri.TryCreate(address, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" ? uri.AbsoluteUri : null;
    }

    private QuickReply Share(ShareKind kind, string value)
    {
        if (Phone is not { } phone)
        {
            return new QuickReply("Telefona gönderme şu an kullanılamıyor.");
        }

        var label = PhoneShareText.Label(kind, value, kind == ShareKind.File ? new FileInfo(value).Length : 0);
        PhoneShareOffer? offer;
        try
        {
            offer = phone.Share(kind, value, label, life: PhoneLinkLife);
        }
        catch (System.Net.Sockets.SocketException exception)
        {
            FridayLog.Warn($"Telefona gönder açılamadı: {exception.Message}");
            return new QuickReply($"Paylaşım adresini açamadım ({PhoneShare.DefaultPort} numaralı kapı başka bir uygulamada olabilir).");
        }

        if (offer is null)
        {
            return new QuickReply("Bilgisayar bir ev ağına (Wi-Fi ya da kablo) bağlı görünmüyor; telefona gönderemem.");
        }

        ledger.Record(DataFlow.Local, "Telefona gönder", $"{label} ev ağında {PhoneLinkMinutes} dakikalığına paylaşıldı (bulut yok)");
        ShareReady?.Invoke(this, offer);
        return new QuickReply($"{label} hazır. Ekrandaki QR kodu telefonun kamerasıyla okut; bağlantı {PhoneLinkMinutes} dakika geçerli ve yalnızca aynı Wi-Fi'dan açılır.");
    }

    private static string? LatestDownload()
    {
        var folder = WatchService.DownloadsFolder();
        if (!Directory.Exists(folder))
        {
            return null;
        }

        return new DirectoryInfo(folder).EnumerateFiles()
            .Where(file => !DownloadFiles.IsPartial(file.FullName) && (file.Attributes & FileAttributes.Hidden) == 0
                           && file.Extension.ToLowerInvariant() is not (".ini" or ".lnk" or ".tmp"))
            .OrderByDescending(file => file.LastWriteTime)
            .FirstOrDefault()?.FullName;
    }
}
