namespace Friday.Core;

/// <summary>Windows'un bildirim merkezindeki bir bildirim: uygulama, başlık (çoğu kez gönderen), metin ve zaman.</summary>
public sealed record SeenNotification(string App, string Title, string Body, DateTime At);

/// <summary>
/// "Ben yokken ne geldi": uzaktayken gelen Windows bildirimlerini uygulamaya göre tek cümlede özetler. Sesli özette yalnızca
/// uygulama, sayı ve başlık (gönderen) söylenir; mesajların içeriği okunmaz (yanında biri olabilir), kartta görünür.
/// Bildirimler bilgisayardan çıkmaz.
/// </summary>
public static class NotificationDigest
{
    /// <summary>Okunacak özet; <paramref name="away"/> true ise "sen yokken", değilse "son 3 saatte".</summary>
    public static string Summarize(IReadOnlyList<SeenNotification> items, bool away) => Summarize(items, away ? "Sen yokken" : "Son 3 saatte");

    /// <summary>Okunacak özet; <paramref name="when"/> cümlenin başıdır ("Sen yokken", "Odaktayken").</summary>
    public static string Summarize(IReadOnlyList<SeenNotification> items, string when)
    {
        if (items.Count == 0)
        {
            return $"{when} yeni bir bildirim gelmedi.";
        }

        var groups = items.GroupBy(item => item.App, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(group => group.Count()).ThenBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
            .Take(4)
            .Select(group =>
            {
                var who = group.Select(item => item.Title.Trim()).Where(title => title.Length is > 0 and <= 40)
                    .Distinct(StringComparer.OrdinalIgnoreCase).Take(3).ToList();
                return $"{group.Key}{Ablative(group.Key)} {group.Count()}" + (who.Count > 0 ? $" ({string.Join(", ", who)})" : "");
            });
        var more = items.Select(item => item.App).Distinct(StringComparer.OrdinalIgnoreCase).Count() > 4 ? " ve diğer uygulamalardan" : "";
        return $"{when} {items.Count} bildirim geldi: {string.Join(", ", groups)}{more}.";
    }

    private static readonly Dictionary<string, string> Spoken = new(StringComparer.Ordinal)
    {
        ["teams"] = "'ten", ["microsoft teams"] = "'ten", ["steam"] = "'den", ["spotify"] = "'dan", ["gmail"] = "'den", ["mail"] = "'den"
    };

    /// <summary>Ayrılma eki: WhatsApp'tan, Outlook'tan, Teams'ten, Discord'dan.</summary>
    public static string Ablative(string word)
    {
        var lower = word.Trim().ToLower(System.Globalization.CultureInfo.GetCultureInfo("tr-TR"));
        if (lower.Length == 0)
        {
            return "";
        }

        // Okunuşu yazılışından farklı uygulamalar: "Tims'ten", "Stim'den", "Spotifay'dan", "Ciymeyl'den".
        if (Spoken.TryGetValue(lower, out var suffix))
        {
            return suffix;
        }

        var vowel = lower.LastOrDefault(letter => "aeıioöuü".Contains(letter, StringComparison.Ordinal));
        var back = vowel == default || "aıou".Contains(vowel, StringComparison.Ordinal);
        var hard = "fstkçşhp".Contains(lower[^1], StringComparison.Ordinal);
        return "'" + (hard ? "t" : "d") + (back ? "an" : "en");
    }
}
