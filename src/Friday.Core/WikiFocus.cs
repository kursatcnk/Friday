using System.Globalization;
using System.Text.RegularExpressions;

namespace Friday.Core;

/// <summary>
/// Vikipedi maddesinde sorulan ayrıntıyı bulur. Bilgi aracı yalnızca maddenin girişini okuyordu; "Ağrı Dağı'nın zirvesine
/// ilk kim çıktı" sorusunda cevap (Friedrich Parrot, 1829) maddenin "Dağcılık tarihi" bölümündeydi ve Friday "bilgiye
/// ulaşamadım" diyordu.
/// </summary>
public static partial class WikiFocus
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    private static readonly HashSet<string> Stop = new(StringComparer.Ordinal)
    {
        "kim", "kimdir", "kimin", "ne", "nedir", "neydi", "hangi", "hangisi", "kaç", "zaman", "nerede", "nereye", "nasıl", "neden",
        "mı", "mi", "mu", "mü", "ve", "ile", "bu", "şu", "o", "olan", "olarak", "da", "de", "bir", "için", "en", "kişi", "kişiler"
    };

    /// <summary>
    /// Madde adı adayları, uzundan kısaya: "Ağrı Dağı zirvesine çıkan ilk kişi" → aynısı, "Ağrı Dağı zirvesine çıkan ilk",
    /// …, "Ağrı Dağı". Kalan sözcükler aranacak ayrıntıdır.
    /// </summary>
    public static IEnumerable<(string Title, string Remainder)> Candidates(string topic, int limit = 6)
    {
        var words = Spaces().Split(topic.Trim()).Where(word => word.Length > 0).ToArray();
        for (var count = words.Length; count >= 1 && words.Length - count < limit; count--)
        {
            yield return (string.Join(' ', words[..count]), string.Join(' ', words[count..]));
        }
    }

    /// <summary>Maddenin düz metninden ayrıntıyla en çok örtüşen cümleler (madde sırasıyla); örtüşme yoksa boş.</summary>
    public static string Relevant(string article, string detail, int sentences = 3, int maxLength = 700)
    {
        var stems = Stems(detail);
        if (stems.Count == 0)
        {
            return "";
        }

        var text = Spaces().Replace(Heading().Replace(article, " "), " ");
        var scored = SentenceBreak().Split(text)
            .Select((sentence, index) => (Sentence: sentence.Trim(), Index: index, Score: Score(sentence, stems)))
            .Where(item => item.Score > 0 && item.Sentence.Length > 0)
            .OrderByDescending(item => item.Score).ThenBy(item => item.Index)
            .Take(sentences)
            .OrderBy(item => item.Index)
            .Select(item => item.Sentence);
        var joined = string.Join(' ', scored);
        return joined.Length <= maxLength ? joined : joined[..(joined.LastIndexOf(' ', maxLength) is var cut and > 0 ? cut : maxLength)] + " …";
    }

    private static List<string[]> Stems(string detail)
    {
        var stems = new List<string[]>();
        foreach (var raw in Word().Matches(detail.ToLower(Turkish)).Select(match => match.Value))
        {
            var word = raw.Split('\'', '’')[0];
            if (word.Length < 3 || Stop.Contains(word))
            {
                continue;
            }

            var stem = word.Length <= 4 ? word : word[..4];
            // Tırmanmak ve çıkmak aynı soruda birbirinin yerine geçer ("zirveye ilk kim çıktı" ↔ "ilk tırmanış").
            stems.Add(stem.StartsWith("çık", StringComparison.Ordinal) || stem.StartsWith("tırm", StringComparison.Ordinal)
                ? ["çık", "tırm"]
                : [stem]);
        }

        return stems;
    }

    private static int Score(string sentence, List<string[]> stems)
    {
        var words = Word().Matches(sentence.ToLower(Turkish)).Select(match => match.Value).ToList();
        return stems.Count(options => options.Any(stem => words.Any(word => word.StartsWith(stem, StringComparison.Ordinal))));
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"=+[^=\n]*=+")]
    private static partial Regex Heading();

    [GeneratedRegex(@"\p{L}[\p{L}'’]*")]
    private static partial Regex Word();

    // "Prof.", "Dr.", "19." gibi kısaltma ve sıra sayılarında cümle bölünmez.
    [GeneratedRegex(@"(?<=[.!?])(?<!\b(?:\p{Lu}\p{Ll}{0,3}|\d{1,2})\.)\s+")]
    private static partial Regex SentenceBreak();
}
