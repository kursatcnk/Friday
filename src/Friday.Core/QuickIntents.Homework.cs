using System.Text.RegularExpressions;

namespace Friday.Core;

/// <summary>
/// "Ödevlerim neler", "bilişim hukuku ödevi ne zaman": listedeki işlerden anında cevap. Eskiden dil modeline gidiyor,
/// model bazen 20 sn susup sonra kayıtlarda arama yapıyordu.
/// </summary>
public static partial class QuickIntents
{
    private static QuickCommand? Homework(string sentence)
    {
        if (HomeworkList().IsMatch(sentence))
        {
            return Command("yapilacak", ("islem", "listele"), ("metin", "ödev"));
        }

        // Geçici: listede böyle bir iş ya da son günü yoksa soru dil modeline gider ("bayram ne zaman").
        return TaskDue().Match(sentence) is { Success: true } due
            ? new QuickCommand("is_ne_zaman", new Dictionary<string, string> { ["metin"] = due.Groups["x"].Value.Trim() }, Tentative: true)
            : null;
    }

    [GeneratedRegex(@"^(?:bugün |bu hafta )?(?:hangi ödevlerim var|ödevlerim(?: neler| ne| var mı| hangileri)?|ödevim var mı|(?:teslim edilecek|bekleyen|kalan) ödevlerim(?: neler| var mı)?)$")]
    private static partial Regex HomeworkList();

    [GeneratedRegex(@"^(?<x>\p{L}[\p{L} ]{2,60}?) (?:ne zaman(?: teslim(?: edilecek| ediliyor| edeceğim| etmem lazım)?| bitmeli| bitecek)?|ne zamana kadar|son günü(?: ne zaman| ne| hangi gün)|teslim tarihi(?: ne zaman| ne)?)$")]
    private static partial Regex TaskDue();
}
