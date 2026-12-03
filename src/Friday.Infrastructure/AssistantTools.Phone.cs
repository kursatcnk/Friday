using Friday.Core;

namespace Friday.Infrastructure;

/// <summary>Telefona gönder (bkz. <see cref="PhoneShare"/>): öndeki dosya ya da sayfa, panodaki, son indirilen.</summary>
public sealed partial class AssistantTools
{
    /// <summary>Ev ağı paylaşımı (FridayAssistant verir).</summary>
    public PhoneShare? Phone { get; set; }

    /// <summary>Paylaşım hazır; App QR kodunu Friday'in kendi penceresinde gösterir.</summary>
    public event EventHandler<PhoneShareOffer>? ShareReady;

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
            offer = phone.Share(kind, value, label);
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

        ledger.Record(DataFlow.Local, "Telefona gönder", $"{label} ev ağında 10 dakikalığına paylaşıldı (bulut yok)");
        ShareReady?.Invoke(this, offer);
        return new QuickReply($"{label} hazır. Ekrandaki QR kodu telefonun kamerasıyla okut; bağlantı 10 dakika geçerli ve yalnızca aynı Wi-Fi'dan açılır.");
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
