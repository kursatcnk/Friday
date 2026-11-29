using System.Globalization;
using System.Text.RegularExpressions;

namespace Friday.Core;

/// <summary>
/// Konuşulan cümle bitti mi? İnsanlar düşünürken durur: "yarın saat … üçte", "süt, ekmek ve … yumurta". Sessizlik tek başına
/// cümlenin bittiğini göstermez; yarım kalmış görünen cümlede kayıt biraz daha bekler, böylece söz ortadan kesilip iki ayrı,
/// eksik soru olarak gitmez. Bağlaç ve ilgeç gibi kapalı sözcük sınıfları kullanılır: bunların hiçbiri gerçek bir isteğin son
/// sözcüğü olamaz.
/// </summary>
public static partial class SpokenTurn
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>Cümlenin sonunda geldiğinde devamı olduğunu gösteren sözcükler.</summary>
    private static readonly HashSet<string> Continuers =
    [
        "ve", "veya", "ya", "yada", "ama", "fakat", "ancak", "lakin", "sonra", "ardından", "ile", "için", "çünkü", "yani",
        "mesela", "örneğin", "ayrıca", "hem", "ki", "eğer", "şayet", "gibi", "göre", "rağmen", "şey", "ee", "eee",
        "ıı", "ııı", "hmm", "saat", "ayın", "her", "bir", "en", "daha", "çok", "artı", "eksi", "çarpı", "bölü", "virgül",
    ];

    public static bool IsUnfinished(string text)
    {
        var said = text.Trim();
        if (said.Length == 0)
        {
            return false;
        }

        // Yazıya dökücü duraklamaya virgül, kesik söze "..." koyar.
        if (said.EndsWith(',') || said.EndsWith("...", StringComparison.Ordinal) || said.EndsWith('…') || said.EndsWith('-'))
        {
            return true;
        }

        if (said.EndsWith('?') || said.EndsWith('!'))
        {
            return false;
        }

        var words = Word().Matches(said.ToLower(Turkish));
        return words.Count > 0 && Continuers.Contains(words[^1].Value);
    }

    [GeneratedRegex(@"[\p{L}]+")]
    private static partial Regex Word();
}
