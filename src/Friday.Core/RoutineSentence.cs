using System.Globalization;
using System.Text.RegularExpressions;

namespace Friday.Core;

/// <summary>
/// Tek cümleden rutin: "her sabah bilgisayarı açınca havayı, takvimi ve hatırlatmaları söyle", "hafta içi her gün 9'da
/// Spotify'ı aç ve sesi 30 yap", "bilgisayara dönünce günün özetini oku". Zaman ve adımlar rutin dosyasındaki biçime
/// çevrilir ("acilis", "09:00 haftaici"; "ozet", "uygulama:Spotify", "ses:30"). Rutin eskiden yalnızca Rutinler
/// sayfasında adım adım kurulabiliyordu. Bir parçası anlaşılmayan cümle rutin sayılmaz (tahmin yürütülmez).
/// </summary>
public static partial class RoutineSentence
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>Kurulacak rutin: adı, adımları, zamanlaması ve okunacak açıklaması.</summary>
    public sealed record Plan(string Name, IReadOnlyList<string> Steps, string Schedule);

    public static Plan? Parse(string sentence)
    {
        var text = Spaces().Replace(sentence.Trim().TrimEnd('.', '!').ToLower(Turkish), " ");
        if (When().Match(text) is not { Success: true } when)
        {
            return null;
        }

        string schedule;
        string name;
        if (when.Groups["start"].Success)
        {
            (schedule, name) = (RoutineSchedule.Startup, "açılış rutini");
        }
        else if (when.Groups["back"].Success)
        {
            (schedule, name) = ("donus", "dönüş rutini");
        }
        else if (when.Groups["app"].Success)
        {
            var app = when.Groups["app"].Value;
            (schedule, name) = ($"uygulama:{app}", $"{app} rutini");
        }
        else
        {
            var hour = int.Parse(when.Groups["h"].Value, CultureInfo.InvariantCulture);
            var minute = when.Groups["m"].Success ? int.Parse(when.Groups["m"].Value, CultureInfo.InvariantCulture) : 0;
            var period = when.Groups["days"].Value;
            if (period is "her akşam" or "her gece" && hour < 12)
            {
                hour += 12;
            }

            if (hour > 23 || minute > 59)
            {
                return null;
            }

            var days = period switch { "hafta içi" => "haftaici", "hafta sonu" => "haftasonu", _ => "hergun" };
            schedule = $"{hour:00}:{minute:00} {days}";
            name = hour < 12 ? "sabah rutini" : hour < 18 ? "öğleden sonra rutini" : "akşam rutini";
        }

        var steps = new List<string>();
        foreach (var clause in Clause().Split(text[(when.Index + when.Length)..].Trim(' ', ',')).Select(part => part.Trim()).Where(part => part.Length > 0))
        {
            if (Step(clause) is not { } step)
            {
                return null;
            }

            if (!steps.Contains(step, StringComparer.Ordinal))
            {
                steps.Add(step);
            }
        }

        return steps.Count == 0 ? null : new Plan(name, steps, schedule);
    }

    /// <summary>Tek bir parçanın rutin adımı; anlaşılmazsa null.</summary>
    private static string? Step(string clause)
    {
        if (Briefing().IsMatch(clause))
        {
            return "ozet";
        }

        if (VolumeLevel().Match(clause) is { Success: true } level)
        {
            return $"ses:{Math.Clamp(int.Parse(level.Groups["n"].Value, CultureInfo.InvariantCulture), 0, 100)}";
        }

        if (VolumeDown().IsMatch(clause))
        {
            return "ses:30";
        }

        if (QuietStep().IsMatch(clause))
        {
            return "sessiz:60";
        }

        if (Focus().Match(clause) is { Success: true } focus)
        {
            return $"ritim:odak {(focus.Groups["n"].Success ? focus.Groups["n"].Value : "25")}";
        }

        if (clause.Contains("pomodoro", StringComparison.Ordinal))
        {
            return "pomodoro:4";
        }

        if (Music().IsMatch(clause))
        {
            return "medya:oynat_duraklat";
        }

        if (CloseApp().Match(clause) is { Success: true } close)
        {
            return $"kapat:{Capital(close.Groups["x"].Value)}";
        }

        if (OpenThing().Match(clause) is { Success: true } open)
        {
            var thing = open.Groups["x"].Value.Trim();
            return Site().IsMatch(thing) ? $"site:{thing}" : $"uygulama:{Capital(thing)}";
        }

        if (SayThis().Match(clause) is { Success: true } say)
        {
            return $"soyle:{TurkishGrammar.Capitalize(say.Groups["x"].Value.Trim())}";
        }

        return null;
    }

    private static string Capital(string name) =>
        string.Join(' ', name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(word => char.ToUpper(word[0], Turkish) + word[1..]));

    [GeneratedRegex(@"^(?:(?:her (?:sabah|gün) )?(?<start>bilgisayar(?:ı|ımı) (?:açınca|açtığımda|açtığım zaman|açılınca))|(?<back>bilgisayar(?:a|ın başına) (?:dönünce|döndüğümde|geldiğimde))|(?<app>[\p{L}]{3,})['’]?(?:ı|i|u|ü|yı|yi|yu|yü)? (?:açınca|açtığımda|açılınca)|(?<days>hafta içi|hafta sonu|her gün|her sabah|her akşam|her gece)(?: her gün)? (?:saat )?(?<h>\d{1,2})(?:[:.](?<m>\d{2}))?(?:['’]?(?:de|da|te|ta))?)(?=[ ,])")]
    private static partial Regex When();

    [GeneratedRegex(@"\s*,\s*(?:ve |sonra |ardından )?|\s+(?:ve|sonra|ardından|ayrıca)\s+")]
    private static partial Regex Clause();

    [GeneratedRegex(@"^(?:bana )?(?:hava\p{L}*|takvim\p{L}*|hatırlatma\p{L}*|gündem\p{L}*|program\p{L}*|günün özeti\p{L}*|özet\p{L}*|brifing\p{L}*)(?: durumunu| durumu)?(?: (?:söyle|oku|anlat|ver))?$")]
    private static partial Regex Briefing();

    [GeneratedRegex(@"^sesi (?:yüzde )?(?<n>\d{1,3})['’]?(?:e|a|ye|ya)? (?:yap|ayarla|getir|indir|çek|kıs)$")]
    private static partial Regex VolumeLevel();

    [GeneratedRegex(@"^sesi (?:biraz )?(?:kıs|azalt|düşür)$")]
    private static partial Regex VolumeDown();

    [GeneratedRegex(@"^(?:sessize al|sessiz moda geç|rahatsız etme(?: modunu aç)?|bildirimleri (?:kapat|sustur))$")]
    private static partial Regex QuietStep();

    [GeneratedRegex(@"^(?:(?<n>\d{1,3}) dakika(?:lık)? )?odak(?: modunu| modu)? (?:başlat|aç)$")]
    private static partial Regex Focus();

    [GeneratedRegex(@"^(?:müzi\p{L}*|şarkı\p{L}*) (?:çal|aç|başlat)$")]
    private static partial Regex Music();

    [GeneratedRegex(@"^(?<x>[\p{L}\d ]{2,30}?)['’]?(?:yi|yı|yu|yü|i|ı|u|ü)? kapat$")]
    private static partial Regex CloseApp();

    [GeneratedRegex(@"^(?<x>[\p{L}\d .]{2,40}?)['’]?(?:yi|yı|yu|yü|i|ı|u|ü)? aç$")]
    private static partial Regex OpenThing();

    [GeneratedRegex(@"\.(?:com|org|net|io|dev|tr|edu)\b")]
    private static partial Regex Site();

    [GeneratedRegex(@"^(?:bana )?(?<x>.{2,80}?) (?:de|diye söyle|söyle)$")]
    private static partial Regex SayThis();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
