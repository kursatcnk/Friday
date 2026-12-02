using System.Globalization;
using System.Text.RegularExpressions;

namespace Friday.Core;

/// <summary>Haritadaki bir bilgi: hafızadaki kimliği (silmek için) ve okunacak metni.</summary>
public sealed record MapFact(string Id, string Text);

/// <summary>Haritadaki bir düğüm: kim (sen, kızın, Mert…) ve onun hakkında bilinenler.</summary>
public sealed record MapNode(string Key, string Name, IReadOnlyList<MapFact> Facts);

/// <summary>
/// Hafıza haritası: Friday'in bildikleri kime ait olduklarına göre kümelenir (bkz. <see cref="FactKey"/>). "Kullanıcının
/// kızının adı Ela" ve "Kızı Kadıköy'deki okula gidiyor" aynı düğümde, "Kızın (Ela)" adıyla durur; sahibi olmayan bilgiler
/// "Sen" düğümündedir. Hafıza eskiden yalnızca düz bir liste olarak görülebiliyordu.
/// </summary>
public static partial class MemoryMap
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>Kendisi: kullanıcının kendi bilgileri.</summary>
    public const string Self = "ben";

    private static readonly Dictionary<string, string> Relations = new(StringComparer.Ordinal)
    {
        ["kız"] = "Kızın", ["oğl"] = "Oğlun", ["eş"] = "Eşin", ["anne"] = "Annen", ["baba"] = "Baban", ["abla"] = "Ablan",
        ["abi"] = "Abin", ["ağabey"] = "Abin", ["kardeş"] = "Kardeşin", ["araba"] = "Araban", ["kedi"] = "Kedin",
        ["köpeğ"] = "Köpeğin", ["sevgili"] = "Sevgilin", ["patron"] = "Patronun", ["müdür"] = "Müdürün", ["doktor"] = "Doktorun",
        ["öğretmen"] = "Öğretmenin", ["arkadaş"] = "Arkadaşın"
    };

    /// <summary>Bilgileri sahiplerine göre kümeler: önce "Sen", sonra en çok bilinenden başlayarak.</summary>
    public static IReadOnlyList<MapNode> Build(IEnumerable<(string Id, string Text, string Display)> items)
    {
        var groups = new Dictionary<string, List<(string Id, string Text, string Display)>>(StringComparer.Ordinal);
        foreach (var item in items)
        {
            var owner = Owner(item.Text);
            if (!groups.TryGetValue(owner, out var list))
            {
                groups[owner] = list = [];
            }

            list.Add(item);
        }

        return [.. groups
            .OrderByDescending(group => group.Key == Self).ThenByDescending(group => group.Value.Count).ThenBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => new MapNode(group.Key, Name(group.Key, group.Value.Select(item => item.Text)),
                [.. group.Value.Select(item => new MapFact(item.Id, item.Display))]))];
    }

    /// <summary>Bilginin sahibi: tamlayan zincirinin ilk halkası ("kız", "ayşe") ya da kullanıcının kendisi.</summary>
    public static string Owner(string text)
    {
        if (FactKey.Of(text) is { } key && key.Split('|')[0] is { } owner && owner != Self)
        {
            return owner.Split('>')[0];
        }

        // Tek değerli özelliği olmayan bilgilerde de baştaki yakınlık sahibidir: "Kullanıcının kızı fıstığa alerjik".
        if (LeadingRelation().Match(text.Trim().ToLower(Turkish)) is { Success: true } relation)
        {
            return relation.Groups["o"].Value;
        }

        // "Ayşe kedileri çok sever": baştaki özel ad sahiptir.
        return LeadingName().Match(text.Trim()) is { Success: true } name && !Common.Contains(name.Groups["n"].Value.ToLower(Turkish))
            ? name.Groups["n"].Value.ToLower(Turkish)
            : Self;
    }

    private static readonly HashSet<string> Common = new(StringComparer.Ordinal)
    {
        "kullanıcı", "kullanıcının", "bugün", "yarın", "her", "bu", "en", "sabah", "akşam", "pazartesi", "salı", "çarşamba", "perşembe", "cuma",
        "cumartesi", "pazar"
    };

    /// <summary>Düğümün adı: "Sen", "Kızın (Ela)", "Mert".</summary>
    private static string Name(string owner, IEnumerable<string> texts)
    {
        if (owner == Self)
        {
            return "Sen";
        }

        if (!Relations.TryGetValue(owner, out var relation))
        {
            return char.ToUpper(owner[0], Turkish) + owner[1..];
        }

        // "Kızının adı Ela" → "Kızın (Ela)".
        var called = texts.Select(text => CalledName().Match(text)).FirstOrDefault(match => match.Success)?.Groups["n"].Value;
        return called is { Length: > 0 } ? $"{relation} ({called})" : relation;
    }

    [GeneratedRegex(@"^(?:kullanıcının\s+)?(?<o>kız|oğl|eş|anne|baba|abla|abi|ağabey|kardeş|araba|kedi|köpeğ|sevgili|patron|müdür|doktor|öğretmen)(?:ı|i|u|ü|sı|si|su|sü|m|ım|im|um|üm|ları|leri)?(?:nın|nin|nun|nün)?\s")]
    private static partial Regex LeadingRelation();

    [GeneratedRegex(@"^(?<n>\p{Lu}[\p{L}]+)(?:['’]\p{L}+)?\s")]
    private static partial Regex LeadingName();

    [GeneratedRegex(@"\b(?:adı|ismi)\s+(?<n>\p{Lu}[\p{L}]+)")]
    private static partial Regex CalledName();
}
