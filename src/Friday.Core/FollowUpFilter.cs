using System.Globalization;
using System.Text.RegularExpressions;

namespace Friday.Core;

/// <summary>
/// Cevaptan sonra açık kalan dinlemede duyulan her şey yeni bir soru değildir. "Hey Friday" tek başına söylendiyse kullanıcı
/// sorusunu henüz söylemedi: cevap verilmez, dinleme sürer. Devam dinlemesinde tek, kısa ve tanınmayan bir sözcük ("Sald.")
/// çoğunlukla nefes, öksürük ya da kulaklık sesidir; ona "Emredin Patron" diye cevap verilmez, konuşma biter.
/// </summary>
public static partial class FollowUpFilter
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>Tek sözcükle verilebilen gerçek cevaplar; bunlar gürültü sayılmaz.</summary>
    private static readonly HashSet<string> ShortReplies =
    [
        "evet", "hayır", "hayir", "tamam", "olur", "peki", "yok", "var", "dur", "sus", "kapat", "aç", "iptal", "devam", "aynen",
        "tabi", "tabii", "yes", "no", "ok", "okey", "saat", "hava", "selam", "sağol", "saol", "eyv", "bitir", "geri", "ileri",
        "kaç", "ne", "neden", "nasıl", "kim", "nerde", "hangi", "başka", "daha", "bir", "iki", "üç", "dört", "beş", "altı", "yedi",
        "sekiz", "dokuz", "on", "yüz", "bin", "ilk", "son", "hepsi", "biraz", "çok", "az", "yarın", "bugün", "şimdi", "sonra",
    ];

    [GeneratedRegex(@"^\W*(?:(?:hey|hi|hay|hei|ey|hello|merhaba|selam)\W+)?fr(?:i|ay|ai|e)d[ae]y\W*$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex WakeOnlyPattern();

    /// <summary>Söylenen yalnızca uyandırma sözü mü ("Hey Friday.", "Friday?").</summary>
    public static bool IsWakeOnly(string text) => WakeOnlyPattern().IsMatch(text.Trim());

    /// <summary>
    /// Söz teşekkür ya da vedayla bitti ("Bugün neler var, teşekkürler.", "Tamam sağ ol Friday"): cevaptan sonra devam
    /// sorusu beklenmez. Soru işaretiyle biten söz ("Ona nasıl teşekkür ederim?") sayılmaz.
    /// </summary>
    public static bool EndsWithThanks(string text)
    {
        var trimmed = text.Trim().TrimEnd('.', '!', '…', ' ', '"');
        return !trimmed.EndsWith('?') && ThanksEnding().IsMatch(trimmed.ToLower(Turkish));
    }

    [GeneratedRegex(@"(?:^|[\s,.!])(?:teşekkürler|teşekkür ederim|teşekkür ediyorum|sağ ?ol(?:asın)?|eyvallah|görüşürüz|hoşça kal|iyi geceler)(?:,? friday)?$")]
    private static partial Regex ThanksEnding();

    /// <summary>
    /// Devam dinlemesinde duyulan tek, en çok beş harfli ve bilinen bir cevap olmayan sözcük. Sayı içeren söz ("5") gürültü
    /// sayılmaz. Kısa komutlar ("sus", "dur") hızlı komut olarak ayrıca tanındığı için çağıran bunları önce eler.
    /// </summary>
    public static bool IsStray(string text)
    {
        var words = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length > 1)
        {
            return false;
        }

        var word = words.Length == 0 ? "" : words[0].Trim('.', ',', '!', '?', '…', '-', '"', '\'').ToLower(Turkish);
        if (word.Length == 0)
        {
            return true;
        }

        return !word.Any(char.IsDigit) && word.Length <= 5 && !ShortReplies.Contains(word);
    }
}
