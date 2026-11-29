using Friday.Core;

namespace Friday.Infrastructure;

/// <summary>"Dün öğleden sonra ne yapıyordum": saatlik ekran süresi, o aralıkta bakılan belgeler ve bitirilen işler.</summary>
public sealed partial class AssistantTools
{
    internal string TimelineAnswer(string when)
    {
        var now = DateTime.Now;
        if (TimeWindow.Parse(when, now) is not { } window)
        {
            return $"\"{when}\" zamanını anlayamadım; ör. \"dün öğleden sonra\", \"salı sabahı\", \"bugün saat 3 civarında\".";
        }

        var label = TurkishGrammar.Capitalize(window.Spoken);
        var apps = Activity?.Between(window.From, window.To) ?? [];
        var reads = Reading?.InPeriod(DateOnly.FromDateTime(window.From), DateOnly.FromDateTime(window.To))
            .Where(entry => entry.LastSeen >= window.From && entry.LastSeen < window.To)
            .OrderByDescending(entry => entry.Seconds)
            .Take(3)
            .ToList() ?? [];
        var done = Todos?.CompletedBetween(window.From, window.To) ?? [];
        ledger.Record(DataFlow.Local, "Zaman tüneli", $"{window.Spoken} soruldu");
        if (apps.Count == 0 && reads.Count == 0 && done.Count == 0)
        {
            return $"{label} için saat saat bir kayıt yok: Friday kapalıydı, bilgisayar kullanılmadı ya da bu kayıt yeni başladı.";
        }

        var parts = new List<string>();
        if (apps.Count > 0)
        {
            var rest = apps.Skip(1).Where(app => app.Seconds >= 120).Take(2).Select(app => $"{app.App} ({ScreenTimeLog.Spoken(app.Seconds)})").ToList();
            parts.Add($"en çok {apps[0].App} kullandın ({ScreenTimeLog.Spoken(apps[0].Seconds)})" + (rest.Count > 0 ? ", sonra " + TurkishGrammar.Join(rest) : ""));
        }

        if (reads.Count > 0)
        {
            parts.Add($"{TurkishGrammar.Join([.. reads.Select(entry => $"\"{entry.Name}\"")])} {(reads.Count == 1 ? "belgesine" : "belgelerine")} baktın");
        }

        if (done.Count > 0)
        {
            parts.Add($"{TurkishGrammar.Join([.. done.Take(3).Select(item => $"\"{item.Text}\"")])} {(done.Count == 1 ? "işini" : "işlerini")} bitirdin");
        }

        return $"{label} {string.Join("; ", parts)}.";
    }
}
