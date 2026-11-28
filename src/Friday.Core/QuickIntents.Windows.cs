using System.Text.RegularExpressions;

namespace Friday.Core;

/// <summary>
/// Windows'u konuşarak yönetmek ve ekranda yol göstermek: "bluetooth'u kapat", "performans modunu aç", "ekranı çoğalt",
/// "ses ayarlarını aç", "kaydet düğmesi nerede".
/// </summary>
public static partial class QuickIntents
{
    private static QuickCommand? WindowsSetting(string sentence)
    {
        if (RadioToggle().Match(sentence) is { Success: true } radio)
        {
            var kind = radio.Groups["k"].Value.StartsWith("blue", StringComparison.Ordinal) ? "bluetooth" : "wifi";
            return Command("windows_ayar", ("islem", kind), ("deger", radio.Groups["v"].Value == "kapat" ? "kapat" : "ac"));
        }

        if (PowerPlan().Match(sentence) is { Success: true } power)
        {
            var mode = power.Groups["m"].Value;
            return Command("windows_ayar", ("islem", "guc"),
                ("deger", mode.Contains("performans", StringComparison.Ordinal) ? "performans" : mode.StartsWith("dengeli", StringComparison.Ordinal) ? "dengeli" : "tasarruf"));
        }

        if (DisplayMode().Match(sentence) is { Success: true } display)
        {
            var value = display.Groups["v"].Value;
            return Command("windows_ayar", ("islem", "ekran"), ("deger",
                value.Contains("ikinci", StringComparison.Ordinal) ? "ikinci"
                : value.Contains("bu ekran", StringComparison.Ordinal) ? "bu"
                : value is "genişlet" or "uzat" ? "genislet" : "cogalt"));
        }

        return SettingsPageRequest().Match(sentence) is { Success: true } page && WindowsSettings.Page(page.Groups["p"].Value) is not null
            ? Command("windows_ayar", ("islem", "sayfa"), ("deger", page.Groups["p"].Value.Trim()))
            : null;
    }

    /// <summary>"Kaydet düğmesi nerede", "ekranda ayarlar nerede", "bana dosya menüsünü göster": öğe çerçeveyle işaretlenir.</summary>
    private static QuickCommand? ShowOnScreen(string sentence) =>
        ShowRequest().Match(sentence) is { Success: true } show && show.Groups["x"].Value.Trim() is { Length: > 1 } target
            ? Command("goster", ("hedef", target))
            : null;

    [GeneratedRegex(@"^(?<k>bluetooth|wi-?fi|kablosuz(?: ağ| internet)?)(?:['’]?(?:u|yu|ı|i|yi|yı|ü))? (?<v>aç|kapat)(?:ır mısın|ar mısın|sana)?$")]
    private static partial Regex RadioToggle();

    [GeneratedRegex(@"^(?<m>yüksek performans|performans|güç tasarrufu|enerji tasarrufu|dengeli) (?:modunu |modu |planını |planı )?(?:aç|açar mısın|etkinleştir)$|^(?<m>yüksek performans|performans|güç tasarrufu|enerji tasarrufu|dengeli) (?:moduna|planına) geç$|^güç (?:planını|modunu) (?<m>yüksek performansa|performansa|dengeliye|tasarrufa) (?:al|geç|çevir)$")]
    private static partial Regex PowerPlan();

    [GeneratedRegex(@"^(?:ekranı|ekranları|görüntüyü) (?<v>çoğalt|kopyala|yansıt|genişlet|uzat)$|^(?:projeksiyona|projektöre|televizyona|ikinci ekrana) (?<v>yansıt|çoğalt)$|^(?:sadece|yalnızca) (?<v>bu ekranı|ikinci ekranı) kullan$")]
    private static partial Regex DisplayMode();

    [GeneratedRegex(@"^(?<p>.+?) ayarlar(?:ını|ına) (?:aç|göster|gir|git)(?:ır mısın|ar mısın|er misin)?$|^(?<p>gece ışığını) (?:aç|kapat)$")]
    private static partial Regex SettingsPageRequest();

    [GeneratedRegex(@"^(?:ekranda|burada|bu sayfada|bu pencerede) (?<x>.+?) (?:nerede|hangisi|ne tarafta)$|^(?<x>.+?) (?:düğmesi|butonu|sekmesi|menüsü|seçeneği|kutusu|simgesi|bağlantısı|linki) (?:nerede|hangisi|ne tarafta)$|^(?:bana )?(?:ekranda )?(?<x>.+?) (?:düğmesini|butonunu|sekmesini|menüsünü|seçeneğini|kutusunu|simgesini|bağlantısını|linkini) göster$|^ekranda (?<x>.+?)['’]?(?:yı|yi|yu|yü|ı|i|u|ü|nı|ni|nu|nü)? göster$")]
    private static partial Regex ShowRequest();
}
