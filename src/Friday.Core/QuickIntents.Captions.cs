using System.Text.RegularExpressions;

namespace Friday.Core;

/// <summary>
/// Canlı altyazı: "canlı altyazı aç", "bu videoya Türkçe altyazı aç", "konuşmamı altyazıya dök", "İngilizce altyazı ver",
/// "altyazıyı kapat", "altyazıyı kaydet". LinguaFlow adı geçiyorsa LinguaFlow aracına (dil modeline) bırakılır.
/// </summary>
public static partial class QuickIntents
{
    private static QuickCommand? Captions(string sentence)
    {
        if (!CaptionWord().IsMatch(sentence) && !LiveTranslation().IsMatch(sentence)
            || sentence.Contains("linguaflow", StringComparison.Ordinal) || CaptionQuestion().IsMatch(sentence))
        {
            return null;
        }

        if (CaptionStop().IsMatch(sentence))
        {
            return Command("canli_altyazi", ("islem", "kapat"));
        }

        if (CaptionSave().IsMatch(sentence))
        {
            return Command("canli_altyazi", ("islem", "kaydet"));
        }

        if (!CaptionStart().IsMatch(sentence) && !LiveTranslation().IsMatch(sentence))
        {
            return null;
        }

        var translation = NoTranslation().IsMatch(sentence) ? "yok"
            : CaptionTarget().Match(sentence) is { Success: true } target ? (target.Groups["l"].Value.StartsWith("türk", StringComparison.Ordinal) ? "turkce" : "ingilizce")
            : LiveTranslation().IsMatch(sentence) ? "turkce"
            : "";
        var source = CaptionMicrophone().IsMatch(sentence) ? "mikrofon" : "";
        return Command("canli_altyazi", ("islem", "ac"), ("kaynak", source), ("ceviri", translation));
    }

    [GeneratedRegex(@"\balt ?yazı")]
    private static partial Regex CaptionWord();

    /// <summary>"Canlı çeviriyi aç", "toplantıyı canlı çevir": altyazının çevirili hâli.</summary>
    [GeneratedRegex(@"\bcanlı çeviri(?:yi)? (?:aç|başlat|ver|göster)$|\bcanlı (?:olarak )?(?:türkçeye |ingilizceye )?çevir$")]
    private static partial Regex LiveTranslation();

    [GeneratedRegex(@"\b(?:nasıl|nedir|ne demek|neden|niye)\b|\bmı(?:sın)?$|\bmi(?:sin)?$")]
    private static partial Regex CaptionQuestion();

    [GeneratedRegex(@"\b(?:kapat|kapa|durdur|bitir|kaldır|gizle|sonlandır|sustur)\w*\b")]
    private static partial Regex CaptionStop();

    [GeneratedRegex(@"\b(?:kaydet|not al|not et|sakla|dosyaya (?:yaz|kaydet))\w*\b")]
    private static partial Regex CaptionSave();

    [GeneratedRegex(@"\b(?:aç|başlat|ver|göster|çıkar|koy|ekle|istiyorum|dök|yaz|lazım|çevir)\w*$|^(?:canlı |türkçe |ingilizce )*alt ?yazı$")]
    private static partial Regex CaptionStart();

    [GeneratedRegex(@"\b(?<l>türkçe|ingilizce)(?:ye| ?çevirili| ?çeviriyle)? (?:alt ?yazı|çevir)|\b(?<l>türkçe|ingilizce)ye çevir")]
    private static partial Regex CaptionTarget();

    [GeneratedRegex(@"\b(?:çevirmeden|çevirisiz|çeviri olmadan|çeviri yapmadan|sadece yazıya|yalnızca yazıya)\b")]
    private static partial Regex NoTranslation();

    [GeneratedRegex(@"\b(?:mikrofon\w*|konuşmamı|konuştuklarımı|söylediklerimi|sesimi|beni|odadakileri|odadaki|sınıftaki)\b")]
    private static partial Regex CaptionMicrophone();
}
