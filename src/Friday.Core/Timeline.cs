using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Friday.Core;

/// <summary>
/// Saat saat ekran süresi: hangi saatte hangi uygulamada ne kadar kalındı. Pencere başlığı, ekran görüntüsü ya da tuş
/// saklanmaz; yalnızca uygulama adı ve saniye. 14 gün tutulur. "Dün öğleden sonra ne yapıyordum" buna dayanır.
/// </summary>
public sealed class HourlyActivity
{
    private const int KeepDays = 14;

    private readonly Dictionary<string, Dictionary<string, int>> _hours;

    public HourlyActivity()
        : this(new Dictionary<string, Dictionary<string, int>>())
    {
    }

    private HourlyActivity(Dictionary<string, Dictionary<string, int>> hours) => _hours = hours;

    public void Add(DateTime when, string label, int seconds)
    {
        var key = Key(when);
        if (!_hours.TryGetValue(key, out var apps))
        {
            _hours[key] = apps = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var oldest = Key(when.AddDays(-KeepDays));
            foreach (var old in _hours.Keys.Where(hour => string.CompareOrdinal(hour, oldest) < 0).ToList())
            {
                _hours.Remove(old);
            }
        }

        apps[label] = apps.GetValueOrDefault(label) + seconds;
    }

    /// <summary>[from, to) aralığındaki saatlerin uygulama toplamları, en çok önce.</summary>
    public IReadOnlyList<(string App, int Seconds)> Between(DateTime from, DateTime to)
    {
        var first = Key(from);
        var last = Key(to.AddTicks(-1));
        return [.. _hours.Where(pair => string.CompareOrdinal(pair.Key, first) >= 0 && string.CompareOrdinal(pair.Key, last) <= 0)
            .SelectMany(pair => pair.Value)
            .GroupBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase)
            .Select(group => (group.Key, group.Sum(pair => pair.Value)))
            .OrderByDescending(item => item.Item2)];
    }

    public string ToJson() => JsonSerializer.Serialize(_hours);

    public static HourlyActivity FromJson(string json) =>
        new(JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, int>>>(json)?
                .ToDictionary(pair => pair.Key, pair => new Dictionary<string, int>(pair.Value, StringComparer.OrdinalIgnoreCase))
            ?? []);

    private static string Key(DateTime when) => when.ToString("yyyy-MM-dd'T'HH", CultureInfo.InvariantCulture);
}

/// <summary>Söylenen zaman aralığı: başlangıç, bitiş ve cevapta kullanılacak ad ("dün öğleden sonra").</summary>
public sealed partial record TimeWindow(DateTime From, DateTime To, string Spoken)
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>
    /// "dün öğleden sonra", "salı sabahı", "bu sabah", "bugün saat 3 civarında", "dün akşam", "geçen cuma öğlen".
    /// Günün bir bölümü ya da saat yoksa null (yalnızca gün için "dün ne yaptım" gün hikâyesini kullanır).
    /// </summary>
    public static TimeWindow? Parse(string text, DateTime now)
    {
        var said = text.Trim().ToLower(Turkish);
        if (Shape().Match(said) is not { Success: true } match)
        {
            return null;
        }

        var dayText = match.Groups["d"].Value.Trim();
        var today = DateOnly.FromDateTime(now);
        DateOnly day;
        if (dayText is "" or "bu")
        {
            day = today;
        }
        else if (DayStory.Parse(dayText, today) is { } parsed)
        {
            day = parsed;
        }
        else
        {
            return null;
        }

        var start = day.ToDateTime(TimeOnly.MinValue);
        var dayName = dayText switch
        {
            "" or "bu" or "bugün" => "bugün",
            _ => dayText
        };
        if (match.Groups["h"].Success && int.TryParse(match.Groups["h"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var hour) && hour is >= 0 and <= 23)
        {
            // "Saat 3 civarı" öğleden sonradır; sabah 8'den önceki küçük saatler 12 eklenerek okunur.
            var evening = match.Groups["p"].Value.StartsWith("akşam", StringComparison.Ordinal) || match.Groups["p"].Value.StartsWith("gece", StringComparison.Ordinal);
            hour = hour < 12 && (evening || (hour < 8 && !match.Groups["p"].Success)) ? hour + 12 : hour;
            var at = start.AddHours(hour);
            return new TimeWindow(at.AddMinutes(-60), at.AddMinutes(60), $"{dayName} saat {hour:00}.00 civarında");
        }

        var (from, to, name) = match.Groups["p"].Value switch
        {
            "sabah" or "sabahı" or "sabahleyin" => (6, 12, "sabah"),
            "öğlen" or "öğle" or "öğleyin" => (11, 14, "öğlen"),
            "öğleden sonra" => (12, 18, "öğleden sonra"),
            "akşam" or "akşamı" or "akşamleyin" => (18, 23, "akşam"),
            "gece" or "gecesi" => (21, 24, "gece"),
            _ => (-1, -1, "")
        };
        if (from < 0)
        {
            return null;
        }

        var window = new TimeWindow(start.AddHours(from), start.AddHours(to), dayText is "bu" or "" ? $"bu {name}" : $"{dayName} {name}");
        return window.From > now ? null : window with { To = window.To > now ? now : window.To };
    }

    [GeneratedRegex(@"^(?:(?<d>bugün|dün|önceki gün|evvelsi gün|bu|(?:geçen (?:hafta )?)?(?:pazartesi|salı|çarşamba|perşembe|cuma|cumartesi|pazar)) ?)?(?:(?<p>sabahı|sabahleyin|sabah|öğleden sonra|öğleyin|öğlen|öğle|akşamı|akşamleyin|akşam|gecesi|gece))?(?: ?saat (?<h>\d{1,2})(?:[:.]\d{2})?(?:['’]?(?:te|ta|de|da|e|a|ya|ye))? ?(?:civarında|civarı|gibi|sularında|sıralarında|dolaylarında)?)?$")]
    private static partial Regex Shape();
}
