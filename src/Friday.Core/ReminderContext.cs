using System.Text.RegularExpressions;

namespace Friday.Core;

/// <summary>
/// Hatırlatmanın bağlamı: kurulurken önde olan dosya (Kind "dosya", Target tam yol), web sayfası ("sayfa", adres) ya da
/// pencere ("pencere", süreç adı). Label söylenen ve gösterilen ad.
/// </summary>
public sealed record ReminderContext(string Kind, string Target, string Label);

/// <summary>"Buna", "bu sayfaya", "şu dosyayı" gibi gösterme sözleri ve bağlamlı hatırlatmanın söyleyişi.</summary>
public static partial class ReminderContexts
{
    /// <summary>Hatırlatma metni öndeki bir şeye mi işaret ediyor? ("buna tekrar bakmamı", "bu sayfayı okumamı", "bunu bitirmemi")</summary>
    public static bool PointsAtFront(string text) => Deictic().IsMatch(text.Trim().ToLowerInvariant().Replace('İ', 'i'));

    /// <summary>"rapor.docx dosyası", "example.com sayfası", "Spotify penceresi".</summary>
    public static string Describe(ReminderContext context) => context.Kind switch
    {
        "dosya" => $"{context.Label} dosyası",
        "sayfa" => $"{context.Label} sayfası",
        _ => $"{context.Label} penceresi"
    };

    /// <summary>Vakti gelince söylenecek soru: "Buna tekrar bakmanı unutma. O sırada önünde rapor.docx dosyası vardı; açayım mı?"</summary>
    public static string Question(Reminder reminder, ReminderContext context) =>
        $"{ReminderStore.Announcement(reminder)} O sırada önünde {Describe(context)} vardı; açayım mı?";

    /// <summary>Sayfa başlığından tarayıcı adını atar: "Haber - Google Chrome" → "Haber".</summary>
    public static string PageTitle(string windowTitle)
    {
        var title = BrowserSuffix().Replace(windowTitle.Trim(), "").Trim();
        return title.Length > 60 ? title[..57].TrimEnd() + "…" : title;
    }

    [GeneratedRegex(@"(?:^|\s)(?:bu|şu|buna|şuna|bunu|şunu|bunun|şunun|buraya|şuraya|burayı|bunlara|bunları|öndekin[ie]|açık olan)(?:\s|$)|(?:^|\s)(?:bu|şu) (?:dosya|belge|sayfa|site|makale|video|mail|e-posta|pencere|yazı|sunum|tablo|pdf|ödev|rapor|link|bağlantı)\w*")]
    private static partial Regex Deictic();

    [GeneratedRegex(@"\s+[-–—]\s+(?:google chrome|(?:[^-–—]+\s+[-–—]\s+)?microsoft\u200B? edge|mozilla firefox|firefox|opera|brave|vivaldi|yandex)$|\s+ve \d+ sayfa daha.*$", RegexOptions.IgnoreCase)]
    private static partial Regex BrowserSuffix();
}
