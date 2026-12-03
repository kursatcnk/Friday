using System.Text.RegularExpressions;

namespace Friday.Core;

/// <summary>Tercümanın konuşabildiği bir dil: Whisper'ın verdiği kod, XTTS'in istediği kod, Türkçe adı.</summary>
public sealed record InterpreterLanguage(string Code, string SpeechCode, string Name, string EnglishName);

/// <summary>
/// Tercüman modu: iki kişi farklı dillerde konuşur, Friday araya girer. Türkçe konuşulunca karşı tarafın diline, başka bir
/// dilde konuşulunca Türkçeye çevirip sesli söyler. Hepsi bu bilgisayarda: Whisper dinler, yerel dil modeli çevirir, XTTS
/// söyler.
/// </summary>
public static partial class Interpreting
{
    /// <summary>XTTS'in konuşabildiği ve Whisper'ın tanıdığı diller (Türkçe hariç; o her zaman bir taraf).</summary>
    public static IReadOnlyList<InterpreterLanguage> Languages { get; } =
    [
        new("en", "en", "İngilizce", "English"),
        new("de", "de", "Almanca", "German"),
        new("fr", "fr", "Fransızca", "French"),
        new("es", "es", "İspanyolca", "Spanish"),
        new("it", "it", "İtalyanca", "Italian"),
        new("ru", "ru", "Rusça", "Russian"),
        new("ar", "ar", "Arapça", "Arabic"),
        new("pt", "pt", "Portekizce", "Portuguese"),
        new("nl", "nl", "Felemenkçe", "Dutch"),
        new("ja", "ja", "Japonca", "Japanese"),
        new("ko", "ko", "Korece", "Korean"),
        new("zh", "zh-cn", "Çince", "Chinese")
    ];

    /// <summary>Kod ya da Türkçe ad ("almanca", "Almancaya", "de") → dil; tanınmazsa null.</summary>
    public static InterpreterLanguage? Find(string said)
    {
        var word = said.Trim().ToLower(System.Globalization.CultureInfo.GetCultureInfo("tr-TR"));
        if (word.Length == 0)
        {
            return null;
        }

        foreach (var language in Languages)
        {
            var name = language.Name.ToLower(System.Globalization.CultureInfo.GetCultureInfo("tr-TR"));
            if (word == language.Code || word.StartsWith(name, StringComparison.Ordinal) || (word == "hollandaca" && language.Code == "nl"))
            {
                return language;
            }
        }

        return null;
    }

    /// <summary>Kayıtlı kod için dil; bilinmiyorsa İngilizce.</summary>
    public static InterpreterLanguage Partner(string code) => Find(code) ?? Languages[0];

    /// <summary>
    /// Duyulan satır hangi dile çevrilecek: Türkçe (Whisper bazen kısa Türkçeyi Azerice sanar) → karşı tarafın dili, diğer her
    /// şey → Türkçe.
    /// </summary>
    public static string Target(string detected, string partner)
    {
        var language = detected.Trim().ToLowerInvariant();
        return language is "tr" or "az" ? partner : "tr";
    }

    /// <summary>Çevirinin hangi sesle söyleneceği (XTTS dil kodu).</summary>
    public static string SpeechCode(string target) => target == "tr" ? "tr" : Partner(target).SpeechCode;

    /// <summary>Konuşma çevirisi yönergesi: kısa, doğal, söylenecek gibi.</summary>
    public static string TranslationPrompt(string target) => target == "tr"
        ? "Bir konuşmada tercümanlık yapıyorsun. Kullanıcının SATIR olarak verdiği sözü doğal, konuşur gibi Türkçeye çevir. Yalnızca " +
          "SATIR'ın çevirisini tek satır yaz; tırnak, açıklama, not yok. Adları ve sayıları aynen koru. BAĞLAM bir önceki sözdür, onu çevirme."
        : $"You are interpreting a live conversation. Translate the user's LINE into natural, spoken {Partner(target).EnglishName}, as a person " +
          "would say it. Output only the translation of the LINE, one line, no quotes, no notes. Keep names and numbers exactly. The CONTEXT is " +
          "the previous utterance; do not translate it.";

    /// <summary>Friday'e söylenen söz ("hey Friday", "Friday tercümanı kapat") çevrilip okunmaz.</summary>
    public static bool IsForFriday(string text) => ForFriday().IsMatch(text.Trim().ToLowerInvariant());

    [GeneratedRegex(@"^\W*(?:hey|hi|hello|merhaba|selam)\W*fr(?:i|ay|ai|e)d[ae]y\b|^\W*fr(?:i|ay|ai|e)d[ae]y\W*(?:$|,)|\b(?:tercüman\w*|çevirmen\w*)\b.*\b(?:kapat|durdur|bırak|bitir)\w*")]
    private static partial Regex ForFriday();
}

/// <summary>Tercümanın sesli söyleyeceği çeviri: satır ve çevrildiği dil.</summary>
public sealed record InterpretedLine(CaptionLine Line, string Target);
