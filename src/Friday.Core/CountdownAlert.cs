using System.Globalization;

namespace Friday.Core;

/// <summary>Süresi dolan zamanlayıcı için ekranda gösterilen kartın yazıları.</summary>
/// <param name="Title">Ne için kurulduysa o ("Çay"); notsuz zamanlayıcıda "Süre doldu".</param>
/// <param name="Detail">Süre ve bittiği saat: "30 saniye doldu · 19:07".</param>
public sealed record CountdownAlert(string Title, string Detail)
{
    public static CountdownAlert For(Reminder reminder)
    {
        var detail = $"{TurkishGrammar.Duration((reminder.Due - reminder.Created).TotalMinutes)} doldu · {reminder.Due.ToString("HH:mm", CultureInfo.InvariantCulture)}";
        // Sesli duyurudaki gibi: "çayı" → "Çayı unutma", "çay molası" → "Çay molası".
        var note = TurkishGrammar.ToYou(reminder.Text.Trim());
        var title = note.Length == 0 ? "Süre doldu" : TurkishGrammar.Capitalize(note) + (TurkishGrammar.IsAccusative(note) ? " unutma" : "");
        return new CountdownAlert(title, detail);
    }
}
