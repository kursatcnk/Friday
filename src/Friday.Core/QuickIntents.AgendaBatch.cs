using System.Globalization;
using System.Text.RegularExpressions;

namespace Friday.Core;

/// <summary>
/// Haftalık program tek cümlede: "Salı günü 10.25'e okul yaz, Çarşamba 10.22'ye deneme yaz, Cumartesi'ye deneme yaz".
/// Her parça bir gün (ve isterse saat) ile başlar; fiil (yaz/ekle/koy) her parçada ya da yalnızca sonda olabilir.
/// Eskiden model bunu anlamayıp Friday'in neler yapabildiğini anlatıyordu.
/// </summary>
public static partial class QuickIntents
{
    /// <summary>Ajandaya eklenecek tek bir öğe: gün, saat (yoksa null) ve iş.</summary>
    public sealed record AgendaEntry(string Day, string Part, TimeOnly? Time, string Text)
    {
        /// <summary>Ajandaya verilen söyleniş: "salı saat 10:25'te okul", "cumartesi deneme".</summary>
        public string Spoken => string.Join(' ', new[]
        {
            Day, Part,
            Time is { } time ? $"saat {time.ToString("HH:mm", CultureInfo.InvariantCulture)}'{RhythmText.TimeSuffix(DateTime.Today.Add(time.ToTimeSpan()))}" : "",
            Text,
        }.Where(piece => piece.Length > 0));

        /// <summary>Özet için: "salı 10:25 okul", "cumartesi deneme".</summary>
        public string Label => string.Join(' ', new[]
        {
            Day, Part, Time?.ToString("HH:mm", CultureInfo.InvariantCulture) ?? "", Text,
        }.Where(piece => piece.Length > 0));
    }

    /// <summary>Ajanda öğeleri arasında kullanılan ayraç (komut argümanında).</summary>
    public const string AgendaSeparator = " | ";

    private static QuickCommand? AgendaBatch(string sentence)
    {
        var entries = AgendaEntries(sentence);
        // Tek öğeli "pazartesi 10'da toplantı takvimime ekle" ajanda ekleme yolundan olduğu gibi gider.
        if (entries is { Count: 1 } && AgendaAddRequest().IsMatch(sentence))
        {
            return null;
        }

        return entries is { Count: > 0 }
            ? Command("ajanda_toplu", ("ogeler", string.Join(AgendaSeparator, entries.Select(entry => entry.Spoken))), ("ozet", string.Join(AgendaSeparator, entries.Select(entry => entry.Label))))
            : null;
    }

    /// <summary>Cümle baştan sona gün + iş parçalarından oluşuyorsa öğeler; değilse null.</summary>
    public static IReadOnlyList<AgendaEntry>? AgendaEntries(string sentence)
    {
        var parts = AgendaClauseBreak().Split(sentence.Trim().TrimEnd('.', '!'))
            .Select(part => part.Trim())
            .Where(part => part.Length > 0)
            .ToArray();
        if (parts.Length == 0)
        {
            return null;
        }

        var entries = new List<AgendaEntry>();
        for (var index = 0; index < parts.Length; index++)
        {
            if (AgendaClause().Match(parts[index]) is not { Success: true } match)
            {
                return null;
            }

            // Fiil en azından son parçada olmalı: "salı okul, çarşamba deneme yaz". Tek parçada fiilsiz cümle ("salı okul") değil.
            var hasVerb = match.Groups["v"].Success;
            if (!hasVerb && index == parts.Length - 1)
            {
                return null;
            }

            TimeOnly? time = null;
            if (match.Groups["h"].Success)
            {
                var hour = int.Parse(match.Groups["h"].Value, CultureInfo.InvariantCulture);
                var minute = match.Groups["m"].Success ? int.Parse(match.Groups["m"].Value, CultureInfo.InvariantCulture) : 0;
                if (hour > 23 || minute > 59)
                {
                    return null;
                }

                time = new TimeOnly(hour, minute);
            }

            var text = match.Groups["x"].Value.Trim();
            // Harcama, liste ve alışkanlık cümleleri kendi araçlarına gider: "bugün öğlen 150 lira yemek ekle".
            if (text.Length < 2 || text.StartsWith("için ", StringComparison.Ordinal) || NotAgenda().IsMatch(text))
            {
                return null;
            }

            // Tek parçada gün sözü ajanda olduğunu göstermeli: saat, gün bölümü, "günü" ya da yönelme eki ("cumartesi'ye").
            // "Yarın bir mail yaz" bir yazma isteğidir, ajanda değil.
            if (parts.Length == 1 && time is null && !match.Groups["p"].Success && !match.Groups["s"].Success && !match.Groups["g"].Success)
            {
                return null;
            }

            var part = match.Groups["p"].Value switch { "sabahı" => "sabah", "akşamı" => "akşam", "gecesi" => "gece", var said => said };
            entries.Add(new AgendaEntry(match.Groups["d"].Value, part, time, text));
        }

        return entries;
    }

    [GeneratedRegex(@"\s*[,;]\s*(?:ve\s+)?|\s+ve\s+(?=(?:bugün|yarın|öbür gün|pazartesi|salı|çarşamba|perşembe|cuma|cumartesi|pazar)\b)")]
    private static partial Regex AgendaClauseBreak();

    [GeneratedRegex(@"^(?<d>bugün|yarından sonra|yarın|öbür gün|pazartesi|salı|çarşamba|perşembe|cumartesi|cuma|pazar)(?<s>['’]?(?:ya|ye|na|ne|a|e))?(?<g> günü(?:ne)?)?(?: (?<p>sabahı|sabah|öğleden sonra|öğlen|akşamı|akşam|gecesi|gece))?(?: (?:saat )?(?<h>\d{1,2})(?:[:.](?<m>\d{2}))?(?:['’]?(?:ye|ya|e|a|de|da|te|ta))?)? (?<x>.+?)(?: (?:ajandam|ajanda|takvimim|takvim|programım|program)(?:a|ya|e|ye))?(?: (?<v>yaz|ekle|koy|kaydet|gir))?$")]
    private static partial Regex AgendaClause();

    [GeneratedRegex(@"\b(?:lira|tl|₺|euro|dolar|listesine|listeye|listeme|alışkanlık|kelime)")]
    private static partial Regex NotAgenda();
}
