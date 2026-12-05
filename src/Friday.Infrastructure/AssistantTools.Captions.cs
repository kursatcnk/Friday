using System.Text;
using Friday.Core;

namespace Friday.Infrastructure;

/// <summary>Canlı altyazı ve çeviri (bkz. <see cref="LiveCaptioner"/>): aç, kapat, dökümü kaydet.</summary>
public sealed partial class AssistantTools
{
    /// <summary>Canlı altyazı (FridayAssistant verir; Whisper'ı sesli komutlarla paylaşır).</summary>
    public LiveCaptioner? Captions { get; set; }

    /// <summary>Geri sar: bilgisayar sesinin son iki dakikası (FridayAssistant verir; ayar kapalıysa çalışmaz).</summary>
    public AudioRewind? Rewinder { get; set; }

    private async Task<string> RewindAsync(string seconds, CancellationToken cancellationToken) =>
        Rewinder is { } rewinder
            ? await rewinder.TranscribeAsync(int.TryParse(seconds, out var value) ? value : Rewind.DefaultSeconds, cancellationToken).ConfigureAwait(false)
            : "[Geri sarılamadı] Geri sarma ayarlardan kapalı; bilgisayardan duyulmuş bir konuşma yok. Kullanıcıya bunu söyle, bir şey uydurma.";

    /// <summary>Panelde bir sayfanın açılması istendi ("clipboard"…); App pencereyi gösterip o sayfaya geçer.</summary>
    public event EventHandler<string>? PageRequested;

    /// <summary>Tepsi menüsü: altyazıyı ayardaki çeviriyle açar ya da kapatır; sonucu anlatan cümle.</summary>
    public string ToggleCaptions() => CaptionsCommand(Captions?.IsRunning == true ? "kapat" : "ac", "", "").Text;

    /// <summary>Pano sayfası: kayıttaki web bağlantısını tarayıcıda açar; bağlantı yoksa false.</summary>
    public bool OpenClipLink(string text)
    {
        if (ClipKinds.Extract(text, ClipKind.Link) is not { } link)
        {
            return false;
        }

        var address = link.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? "https://" + link : link;
        if (!Uri.TryCreate(address, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
        {
            return false;
        }

        Launch(uri.AbsoluteUri);
        ledger.Record(DataFlow.Outbound, "Pano geçmişi", $"{uri.Host} tarayıcıda açıldı");
        return true;
    }

    private QuickReply CaptionsCommand(string action, string source, string translation)
    {
        if (Captions is not { } captions)
        {
            return new QuickReply("Canlı altyazı şu an kullanılamıyor.");
        }

        switch (Simplify(action))
        {
            case "kapat" or "durdur":
                if (!captions.IsRunning)
                {
                    return new QuickReply("Canlı altyazı zaten kapalı.");
                }

                captions.Stop();
                var count = captions.Transcript.Count;
                return new QuickReply(count > 0
                    ? $"Altyazıyı kapattım. {count} satırlık döküm yalnızca bellekte; saklamak istersen \"altyazıyı kaydet\" de."
                    : "Altyazıyı kapattım.");
            case "kaydet":
                return new QuickReply(SaveCaptions(captions.Transcript));
            default:
                if (!Settings.LiveCaptions)
                {
                    return new QuickReply("Canlı altyazı kapalı. Ayarlar › Akıllı yardımcılar bölümünden açabilirsin.");
                }

                var from = Simplify(source) == "mikrofon" ? CaptionSource.Microphone : CaptionSource.System;
                var mode = Simplify(translation) switch
                {
                    "turkce" => CaptionTranslation.ToTurkish,
                    "ingilizce" => CaptionTranslation.ToEnglish,
                    "yok" => CaptionTranslation.None,
                    _ => Settings.CaptionTranslate ? CaptionTranslation.ToTurkish : CaptionTranslation.None
                };
                try
                {
                    captions.Start(from, mode, Settings.OllamaModel, Settings.MicrophoneDevice);
                }
                catch (InvalidOperationException exception)
                {
                    FridayLog.Warn($"Canlı altyazı açılamadı: {exception.InnerException?.Message ?? exception.Message}");
                    return new QuickReply($"{exception.Message} Altyazıyı açamadım.");
                }

                var what = from == CaptionSource.System ? "bilgisayardan gelen sesi" : "mikrofonu";
                var how = mode switch
                {
                    CaptionTranslation.ToTurkish => " Türkçe olmayan konuşmayı Türkçeye çeviriyorum.",
                    CaptionTranslation.ToEnglish => " Konuşmayı İngilizceye çeviriyorum.",
                    _ => ""
                };
                return new QuickReply($"Canlı altyazı açık: {what} ekranın altında yazıya döküyorum.{how} Kapatmak için \"altyazıyı kapat\" de.");
        }
    }

    /// <summary>Dökümü Kaydedilenler klasörüne düz metin olarak yazar; var olan dosyanın üstüne yazmaz.</summary>
    private string SaveCaptions(CaptionTranscript transcript)
    {
        if (transcript.Count == 0)
        {
            return "Kaydedilecek bir altyazı yok; önce \"canlı altyazı aç\" de.";
        }

        var folder = SaveFolder ?? Path.Combine(AppContext.BaseDirectory, "Kaydedilenler");
        Directory.CreateDirectory(folder);
        var name = "Altyazı " + transcript.StartedAt.ToString("yyyy-MM-dd HH.mm", Turkish);
        var path = Path.Combine(folder, name + ".txt");
        for (var copy = 2; File.Exists(path); copy++)
        {
            path = Path.Combine(folder, $"{name} ({copy}).txt");
        }

        File.WriteAllText(path, transcript.ToText("Canlı altyazı · " + transcript.StartedAt.ToString("d MMMM yyyy HH:mm", Turkish)), new UTF8Encoding(false));
        ledger.Record(DataFlow.Local, "Canlı altyazı", $"{transcript.Count} satırlık döküm {Path.GetFileName(path)} olarak kaydedildi");
        return $"Kaydettim: Kaydedilenler klasöründe \"{Path.GetFileName(path)}\".";
    }
}
