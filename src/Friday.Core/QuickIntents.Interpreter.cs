using System.Text.RegularExpressions;

namespace Friday.Core;

/// <summary>
/// Tercüman modu: "tercüman modunu aç", "Almanca tercüman ol", "Rusça konuşan biriyle konuşacağım, tercümanlık yap",
/// "tercümanı kapat". Dil söylenmezse ayarlardaki dil kullanılır.
/// </summary>
public static partial class QuickIntents
{
    private static QuickCommand? Interpreter(string sentence)
    {
        if (!InterpreterWord().IsMatch(sentence) || InterpreterQuestion().IsMatch(sentence))
        {
            return null;
        }

        if (InterpreterStop().IsMatch(sentence))
        {
            return Command("tercuman", ("islem", "kapat"));
        }

        if (!InterpreterStart().IsMatch(sentence))
        {
            return null;
        }

        var language = "";
        foreach (Match word in LanguageWord().Matches(sentence))
        {
            if (Interpreting.Find(word.Value) is { } found)
            {
                language = found.Code;
                break;
            }
        }

        return Command("tercuman", ("islem", "ac"), ("dil", language));
    }

    [GeneratedRegex(@"\b(?:tercüman|çevirmen)\w*")]
    private static partial Regex InterpreterWord();

    [GeneratedRegex(@"\b(?:nedir|ne demek|nasıl (?:olunur|olurum|yapılır)|ne iş yapar|kaç para|maaş\w*)\b")]
    private static partial Regex InterpreterQuestion();

    [GeneratedRegex(@"\b(?:tercüman|çevirmen)\w*\b.*\b(?:kapat|kapa|durdur|bırak|bitir|sonlandır|kes)\w*")]
    private static partial Regex InterpreterStop();

    [GeneratedRegex(@"\b(?:tercüman|çevirmen)\w*(?: modu\w*)?(?: (?:aç|ol|başlat|yap|olur|gerek|lazım|istiyorum)\w*)?(?: m[ıiuü]s[ıiuü]n)?$|\b(?:tercüman|çevirmen)\w* modu\w*\b")]
    private static partial Regex InterpreterStart();

    [GeneratedRegex(@"\b\w+(?:ca|ce|ça|çe)\w*")]
    private static partial Regex LanguageWord();
}
