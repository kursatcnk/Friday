using System.Globalization;
using System.Text.RegularExpressions;

namespace Friday.Core;

/// <summary>
/// Hafıza bilgilerinin ekrandaki hali: kullanıcının kendi ağzından, söylediği gibi. Bilgiler artık birinci tekil şahısla
/// kaydediliyor ("Laktoz toleransım düşük."); eskiden model "Kullanıcının laktoz toleransı düşüktür." diye üçüncü kişiden
/// ve resmi bir dille yazıyordu, ekranda yapay duruyordu. Böyle eski kayıtlar gösterilirken çevrilir: "Kullanıcının
/// arabasının muayenesi 28 Kasım'da" → "Arabamın muayenesi 28 Kasım'da", "Kullanıcı kahveyi şekersiz içer" → "Kahveyi
/// şekersiz içerim", sondaki "-dır/-dir" düşer. Kayıt değişmez.
/// </summary>
public static partial class MemoryText
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>Sondaki "-dır/-tir" eki olmayan, öyle biten sözcükler.</summary>
    private static readonly HashSet<string> NotCopula = new(StringComparer.Ordinal) { "kültür", "nadir", "kadir", "hıdır", "tür" };

    public static string ForDisplay(string text)
    {
        var clean = text.Trim();
        if (Owner().Match(clean) is { Success: true } owner)
        {
            return TurkishGrammar.Capitalize(Plain(Mine(owner.Groups["rest"].Value)));
        }

        return Subject().Match(clean) is { Success: true } subject
            ? TurkishGrammar.Capitalize(Plain(FirstPersonVerb(subject.Groups["rest"].Value)))
            : clean;
    }

    /// <summary>Baştaki ilk iyelikli adı birinci kişiye çevirir: "laktoz toleransı" → "laktoz toleransım", "kızının" → "kızımın".</summary>
    private static string Mine(string rest)
    {
        var words = rest.Split(' ');
        var limit = Math.Min(3, words.Length);
        for (var index = 0; index < limit; index++)
        {
            if (Possessive(words[index]) is not { } mine)
            {
                continue;
            }

            // "ilgi alanı", "iş yeri": ünsüzden sonra yalnızca ı/i ile biten ilk söz tamlamanın başıdır, iyelik ikincidedir.
            // "kızı", "eşi" gibi yakınlık adları ise sahibin kendisidir.
            var weak = !Strong().IsMatch(words[index].ToLower(Turkish));
            if (weak && index + 1 < limit && Possessive(words[index + 1]) is not null
                && !Owners.Any(stem => words[index].StartsWith(stem, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            words[index] = mine;
            return string.Join(' ', words);
        }

        return rest;
    }

    private static readonly string[] Owners =
        ["kız", "oğl", "eş", "anne", "baba", "abla", "abi", "ağabey", "kardeş", "araba", "kedi", "köpeğ", "sevgili", "patron", "müdür"];

    /// <summary>Üçüncü kişi iyelik → birinci kişi: arabası → arabam, arabasının → arabamın, kızı → kızım, kızının → kızımın.</summary>
    private static string? Possessive(string word)
    {
        var lower = word.ToLower(Turkish);
        foreach (var (pattern, replacement) in Rules)
        {
            if (Regex.IsMatch(lower, pattern))
            {
                return Regex.Replace(lower, pattern, replacement);
            }
        }

        return null;
    }

    private static readonly (string Pattern, string Replacement)[] Rules =
    [
        (@"^(.+?[aeıioöuü])s([ıiuü])n([ıiuü])n$", "$1m$3n"),
        (@"^(.+?[aeıioöuü])s([ıiuü])n([ae])$", "$1m$3"),
        (@"^(.+?[aeıioöuü])s([ıiuü])n([ıiuü])$", "$1m$3"),
        (@"^(.+?[aeıioöuü])s([ıiuü])$", "$1m"),
        (@"^(.+[^aeıioöuü])([ıiuü])n([ıiuü])n$", "$1$2m$3n"),
        (@"^(.+[^aeıioöuü])([ıiuü])$", "$1$2m"),
    ];

    /// <summary>"Kullanıcı kahveyi şekersiz içer" → "…içerim", "İstanbul'da yaşıyor" → "…yaşıyorum": son fiil birinci kişi olur.</summary>
    private static string FirstPersonVerb(string rest)
    {
        if (LastWord().Match(rest) is not { Success: true } last)
        {
            return rest;
        }

        var word = last.Groups["w"].Value;
        string? mine = word switch
        {
            _ when word.EndsWith("yor", StringComparison.Ordinal) => word + "um",
            _ when Aorist().IsMatch(word) => word + Harmony(word, "ım", "im", "um", "üm"),
            _ => null
        };
        return mine is null ? rest : rest[..last.Groups["w"].Index] + mine + last.Groups["end"].Value;
    }

    /// <summary>Resmi dilin sondaki "-dır/-dir/-tür" eki düşer: "düşüktür" → "düşük", "mavidir" → "mavi".</summary>
    private static string Plain(string text) =>
        Copula().Match(text) is { Success: true } copula && !NotCopula.Contains(copula.Groups["w"].Value + copula.Groups["c"].Value)
            ? text[..copula.Index] + copula.Groups["w"].Value + copula.Groups["end"].Value
            : text;

    private static string Harmony(string word, string back, string front, string backRound, string frontRound)
    {
        var vowel = word.LastOrDefault(letter => "aeıioöuü".Contains(letter));
        return vowel switch { 'a' or 'ı' => back, 'e' or 'i' => front, 'o' or 'u' => backRound, _ => frontRound };
    }

    /// <summary>Açık iyelik: ünlüden sonra "-sı" ya da tamlayan "-ının".</summary>
    [GeneratedRegex(@"[aeıioöuü]s[ıiuü](?:n[ıiuüae]n?)?$|[ıiuü]n[ıiuü]n$")]
    private static partial Regex Strong();

    [GeneratedRegex(@"^Kullanıcının (?<rest>.+)$")]
    private static partial Regex Owner();

    [GeneratedRegex(@"^Kullanıcı(?:ya|yı)? (?<rest>.+)$")]
    private static partial Regex Subject();

    [GeneratedRegex(@"(?<w>\p{Ll}+)(?<end>[.!]?)$")]
    private static partial Regex LastWord();

    /// <summary>Geniş zaman: "içer", "sever", "gelir", "kalkar".</summary>
    [GeneratedRegex(@"[aeıioöuü][rz]$")]
    private static partial Regex Aorist();

    [GeneratedRegex(@"(?<=^|\s)(?<w>\p{Ll}{2,}?)(?<c>[dt][ıiuü]r)(?<end>[.!]?)$")]
    private static partial Regex Copula();
}
