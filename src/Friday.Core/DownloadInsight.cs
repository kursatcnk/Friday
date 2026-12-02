using System.Globalization;
using System.Text.RegularExpressions;

namespace Friday.Core;

/// <summary>İndirilen bir belgeden çıkan öneri: söylenecek cümle ve "evet" denirse kurulacak hatırlatma.</summary>
public sealed record DownloadOffer(string Kind, string Speech, string ReminderText, DateTime ReminderAt);

/// <summary>
/// İndirilen belgeyi okuyup işe yarar bir adım önerir: fatura (tutar ve son ödeme tarihi), bilet ya da rezervasyon (tarih ve
/// saat), teslim tarihi olan bir ödev ya da duyuru. Bir şey bulamazsa susar (her indirmede konuşmaz). Belge bilgisayardan
/// çıkmaz; yalnızca metni yerelde okunur.
/// </summary>
public static partial class DownloadInsight
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    public static DownloadOffer? Analyze(string fileName, string text, DateTime now)
    {
        var lower = (fileName + "\n" + text).ToLower(Turkish);
        if (Invoice().IsMatch(lower) && DateAfter(lower, DueWords(), now) is { } due)
        {
            var amount = Amount().Match(lower) is { Success: true } money ? money.Groups["a"].Value + " TL" : null;
            var what = Utility().Match(lower) is { Success: true } kind ? TurkishGrammar.Capitalize(kind.Value) + " faturası" : "Bir fatura";
            var remindAt = due.Date.AddDays(-1).AddHours(10) is var dayBefore && dayBefore > now ? dayBefore : due.Date.AddHours(10);
            if (remindAt <= now)
            {
                return null;
            }

            return new DownloadOffer("fatura",
                $"{what} indi{(amount is null ? "" : $": {amount}")}, son ödeme {Day(due)}. {(remindAt.Date < due.Date ? "Bir gün önce" : "O gün")} hatırlatayım mı?",
                $"{what.ToLower(Turkish)} öde{(amount is null ? "" : $" ({amount})")}", remindAt);
        }

        if (Ticket().IsMatch(lower) && DateAfter(lower, TravelWords(), now) is { } trip)
        {
            var hasTime = trip.TimeOfDay != TimeSpan.Zero;
            var remindAt = hasTime ? trip.AddHours(-3) : trip.Date.AddDays(-1).AddHours(20);
            return remindAt <= now
                ? null
                : new DownloadOffer("bilet", $"Bir bilet ya da rezervasyon indi: {Day(trip)}{(hasTime ? $" {trip:HH:mm}" : "")}. {(hasTime ? "3 saat önce" : "Bir gün önce akşam")} hatırlatayım mı?",
                    "bilet: " + Day(trip) + (hasTime ? $" {trip:HH:mm}" : ""), remindAt);
        }

        if (DateAfter(lower, DeadlineWords(), now) is { } deadline)
        {
            var remindAt = deadline.Date.AddDays(-1).AddHours(20);
            return remindAt <= now
                ? null
                : new DownloadOffer("teslim", $"İndirdiğin belgede bir teslim tarihi var: {Day(deadline)}. Bir gün önce akşam hatırlatayım mı?",
                    $"{Path.GetFileNameWithoutExtension(fileName)} teslimi ({Day(deadline)})", remindAt);
        }

        return null;
    }

    /// <summary>Anahtar sözcükten hemen sonra gelen ilk gelecek tarih ("son ödeme tarihi: 15.12.2026", "kalkış 20 Aralık 2026 14:30").</summary>
    private static DateTime? DateAfter(string text, Regex keyword, DateTime now)
    {
        foreach (Match key in keyword.Matches(text))
        {
            var tail = text.Substring(key.Index + key.Length, Math.Min(60, text.Length - key.Index - key.Length));
            if (DateIn(tail, now) is { } found && found > now.AddDays(-1))
            {
                return found;
            }
        }

        return null;
    }

    private static DateTime? DateIn(string text, DateTime now)
    {
        DateTime? date = null;
        if (NumericDate().Match(text) is { Success: true } numeric)
        {
            var year = numeric.Groups["y"].Success ? int.Parse(numeric.Groups["y"].Value, CultureInfo.InvariantCulture) : now.Year;
            year = year < 100 ? 2000 + year : year;
            date = Safe(year, int.Parse(numeric.Groups["m"].Value, CultureInfo.InvariantCulture), int.Parse(numeric.Groups["d"].Value, CultureInfo.InvariantCulture));
        }
        else if (WordDate().Match(text) is { Success: true } words)
        {
            var month = Array.FindIndex(Turkish.DateTimeFormat.MonthNames, name => name.Length > 0 && words.Groups["m"].Value.StartsWith(name.ToLower(Turkish)[..Math.Min(3, name.Length)], StringComparison.Ordinal)) + 1;
            var year = words.Groups["y"].Success ? int.Parse(words.Groups["y"].Value, CultureInfo.InvariantCulture) : now.Year;
            date = month > 0 ? Safe(year, month, int.Parse(words.Groups["d"].Value, CultureInfo.InvariantCulture)) : null;
        }

        if (date is { } day && Clock().Match(text) is { Success: true } clock)
        {
            date = day.AddHours(int.Parse(clock.Groups["h"].Value, CultureInfo.InvariantCulture)).AddMinutes(int.Parse(clock.Groups["n"].Value, CultureInfo.InvariantCulture));
        }

        return date;
    }

    private static DateTime? Safe(int year, int month, int day) =>
        month is >= 1 and <= 12 && day >= 1 && day <= DateTime.DaysInMonth(Math.Clamp(year, 1, 9999), month) ? new DateTime(year, month, day) : null;

    private static string Day(DateTime date) => date.ToString("d MMMM", Turkish);

    [GeneratedRegex(@"\bfatura|son ödeme|ödenecek tutar")]
    private static partial Regex Invoice();

    [GeneratedRegex(@"son ödeme(?: tarihi)?|vade(?: tarihi)?|ödeme tarihi")]
    private static partial Regex DueWords();

    [GeneratedRegex(@"(?:ödenecek tutar|fatura tutarı|toplam tutar|genel toplam|toplam)\s*[:\-]?\s*(?<a>\d{1,3}(?:\.\d{3})*(?:,\d{2})?)\s*(?:tl|₺|try)")]
    private static partial Regex Amount();

    [GeneratedRegex(@"\b(?:elektrik|doğalgaz|doğal gaz|su|internet|telefon|aidat|kira)\b")]
    private static partial Regex Utility();

    [GeneratedRegex(@"\b(?:bilet|biniş kartı|pnr|rezervasyon|e-bilet|boarding)")]
    private static partial Regex Ticket();

    [GeneratedRegex(@"kalkış(?: tarihi)?|uçuş tarihi|sefer tarihi|giriş tarihi|check-in|etkinlik tarihi|tarih")]
    private static partial Regex TravelWords();

    [GeneratedRegex(@"son teslim(?: tarihi)?|teslim tarihi|deadline|son başvuru(?: tarihi)?")]
    private static partial Regex DeadlineWords();

    [GeneratedRegex(@"(?<d>\d{1,2})[./](?<m>\d{1,2})(?:[./](?<y>\d{2,4}))?")]
    private static partial Regex NumericDate();

    [GeneratedRegex(@"(?<d>\d{1,2})\s+(?<m>ocak|şubat|mart|nisan|mayıs|haziran|temmuz|ağustos|eylül|ekim|kasım|aralık)\p{L}*(?:\s+(?<y>\d{4}))?")]
    private static partial Regex WordDate();

    [GeneratedRegex(@"\b(?<h>[01]?\d|2[0-3]):(?<n>[0-5]\d)\b")]
    private static partial Regex Clock();
}
