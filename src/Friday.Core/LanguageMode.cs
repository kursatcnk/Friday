using System.Globalization;
using System.Text.RegularExpressions;

namespace Friday.Core;

/// <summary>
/// İngilizce konuşma modu: "İngilizce konuşalım" denince Friday dinlemeyi (Whisper), cevabı (dil modeli) ve sesi (XTTS)
/// İngilizceye geçirir; "Türkçe konuşalım" ile döner. Dil pratiği ve yabancı misafirle konuşmak için.
/// </summary>
public static partial class LanguageMode
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>İngilizce modda her soruya eklenen yönerge.</summary>
    public const string EnglishNote =
        "\n[Dil: Kullanıcı İngilizce konuşma modunu açtı. Bu cevabı yalnızca İngilizce ver (araç sonuçlarını da İngilizceye çevirerek söyle); doğal, kısa ve akıcı ol.]";

    /// <summary>İstenen konuşma dili ("en" ya da "tr"); dil değiştirme isteği değilse null.</summary>
    public static string? Requested(string text)
    {
        var lower = Spaces().Replace(text.ToLower(Turkish), " ").Trim();
        if (lower.Length > 60)
        {
            return null;
        }

        return ToEnglish().IsMatch(lower) ? "en" : ToTurkish().IsMatch(lower) ? "tr" : null;
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"^(?:\W*(?:hey |hi )?friday\W*)?(?:(?:hadi|haydi|gel|şimdi|biraz) )?(?:ingilizce (?:konuşalım|konuş|konuşabilir miyiz|konuşur musun|devam edelim|cevap ver)|ingilizceye geç(?:elim)?|let'?s (?:speak|talk) (?:in )?english|speak english|switch to english)\W*$")]
    private static partial Regex ToEnglish();

    [GeneratedRegex(@"^(?:\W*(?:hey |hi )?friday\W*)?(?:(?:hadi|haydi|gel|şimdi|okay|ok) )?(?:t[uü]rk[cç]e (?:konu[sş]al[ıi]m|konu[sş]|devam edelim|cevap ver)|t[uü]rk[cç]eye d[oö]n(?:elim)?|t[uü]rk[cç]eye ge[cç](?:elim)?|let'?s (?:speak|talk) (?:in )?turkish|speak turkish|switch (?:back )?to turkish|back to turkish)\W*$")]
    private static partial Regex ToTurkish();
}
