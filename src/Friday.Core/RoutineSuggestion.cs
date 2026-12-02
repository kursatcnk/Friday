namespace Friday.Core;

/// <summary>Önerilecek rutin: söylenecek cümle ve "evet" denirse kurulacak adımlar.</summary>
public sealed record RoutineIdea(IReadOnlyList<string> Apps, string Speech);

/// <summary>
/// Alışkanlıktan rutin: son 7 günde günün ilk etkin saatinde hep aynı uygulamalar açılıyorsa ("Teams, Outlook, Chrome")
/// bunları bilgisayar açılınca kendiliğinden açan bir rutin önerilir. Saatlik etkinlik yalnızca uygulama adı ve süre
/// tutar; pencere başlığı ya da içerik kullanılmaz.
/// </summary>
public static class RoutineSuggestion
{
    /// <summary>Bir uygulamanın o saatte "kullanıldı" sayılması için en az süre.</summary>
    private const int UsedSeconds = 120;

    /// <summary>Kaç günde tekrar etmesi gerekir.</summary>
    private const int MinimumDays = 4;

    private static readonly HashSet<string> Ignored = new(StringComparer.OrdinalIgnoreCase)
    {
        "Friday", "explorer", "Dosya Gezgini", "File Explorer", "Windows Gezgini", "Ayarlar", "Settings", "Görev Yöneticisi", "Task Manager",
        "SearchHost", "ShellExperienceHost", "StartMenuExperienceHost", "LockApp", "Masaüstü", "Desktop"
    };

    /// <param name="hourOf">Bir saatlik aralığın uygulama süreleri (bkz. <see cref="HourlyActivity.Between"/>).</param>
    /// <param name="inRoutines">Zaten bir rutinde açılan uygulamalar; onlar yeniden önerilmez.</param>
    public static RoutineIdea? Suggest(Func<DateTime, DateTime, IReadOnlyList<(string App, int Seconds)>> hourOf, DateTime now, IReadOnlyCollection<string> inRoutines)
    {
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var back = 1; back <= 7; back++)
        {
            var day = now.Date.AddDays(-back);
            // Günün ilk etkin saati: 05:00'ten sonra toplam en az 5 dakika kullanım olan ilk saat.
            for (var hour = 5; hour < 14; hour++)
            {
                var from = day.AddHours(hour);
                var apps = hourOf(from, from.AddHours(1));
                if (apps.Sum(app => app.Seconds) < 300)
                {
                    continue;
                }

                foreach (var (app, seconds) in apps.Where(app => app.Seconds >= UsedSeconds && !Ignored.Contains(app.App)))
                {
                    counts[app] = counts.GetValueOrDefault(app) + 1;
                }

                break;
            }
        }

        var regular = counts.Where(pair => pair.Value >= MinimumDays && !inRoutines.Contains(pair.Key, StringComparer.OrdinalIgnoreCase))
            .OrderByDescending(pair => pair.Value).ThenBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase)
            .Take(3).Select(pair => pair.Key).ToList();
        if (regular.Count < 2)
        {
            return null;
        }

        var names = regular.Count == 2 ? $"{regular[0]} ve {regular[1]}" : $"{regular[0]}, {regular[1]} ve {regular[2]}";
        return new RoutineIdea(regular,
            $"Son günlerde sabah ilk iş {names} açıyorsun. Bilgisayar açılınca bunları kendiliğinden açan bir sabah rutini kurayım mı?");
    }
}
