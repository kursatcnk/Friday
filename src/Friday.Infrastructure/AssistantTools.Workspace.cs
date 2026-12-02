using System.Diagnostics;
using Friday.Core;

namespace Friday.Infrastructure;

public sealed partial class AssistantTools
{
    /// <summary>Masa düzenlerinin dosyası (data\\workspaces.json); asistan kurulurken verilir.</summary>
    public WorkspaceStore? Workspaces { get; set; }

    private async Task<QuickReply> WorkspaceCommandAsync(string action, string name, CancellationToken cancellationToken)
    {
        if (Workspaces is not { } store)
        {
            return new QuickReply("Masa düzenleri şu an kullanılamıyor.");
        }

        name = string.IsNullOrWhiteSpace(name) ? "masam" : name.Trim().ToLower(Turkish);
        var title = TurkishGrammar.Capitalize(name);
        switch (action)
        {
            case "kaydet":
                var layout = await Task.Run(Desktop.CaptureLayout, cancellationToken).ConfigureAwait(false);
                if (layout.Count == 0)
                {
                    return new QuickReply("Kaydedilecek açık bir program penceresi yok.");
                }

                store.Save(name, layout);
                ledger.Record(DataFlow.Local, "Masa düzeni", $"{title}: {layout.Count} pencerenin programı ve yeri kaydedildi (içerik değil)");
                var apps = string.Join(", ", layout.Select(window => window.Name).Distinct().Take(6));
                return new QuickReply($"{title} kaydedildi: {layout.Count} pencere ({apps}). \"{name} masasını kur\" dersen hepsini geri yerine koyarım.");
            case "listele":
                return new QuickReply(store.Names.Count == 0
                    ? "Kayıtlı masa düzeni yok. Pencereleri yerleştir ve \"kodlama masasını kaydet\" de."
                    : $"Kayıtlı masalar: {string.Join(", ", store.Names)}.");
            case "sil":
                return new QuickReply(store.Remove(name) ? $"{title} silindi." : $"\"{name}\" adında bir masa düzeni yok.");
            default:
                if (store.Find(name) is not { } saved)
                {
                    return new QuickReply(store.Names.Count == 0
                        ? $"\"{name}\" adında bir masa düzeni yok. Önce pencereleri yerleştirip \"{name} masasını kaydet\" de."
                        : $"\"{name}\" adında bir masa düzeni yok. Kayıtlı olanlar: {string.Join(", ", store.Names)}.");
                }

                var placed = await Desktop.RestoreLayoutAsync(saved, cancellationToken).ConfigureAwait(false);
                ledger.Record(DataFlow.Local, "Masa düzeni", $"{title} kuruldu");
                RecordHabit($"masa:{name}", $"{name} masası");
                return new QuickReply(placed == saved.Count
                    ? $"{title} hazır, {placed} pencere yerinde."
                    : $"{title} kuruldu: {placed}/{saved.Count} pencere yerleşti; açılamayanlar kaldırılmış ya da yönetici izni istiyor olabilir.");
        }
    }

    /// <summary>Rahatsız etme modunu açan/kapatan asistan işlevi (null süre kapatır).</summary>
    public Func<TimeSpan?, string>? QuietControl { get; set; }

    /// <summary>Ses döngüsünün durumu ("beni duyuyor musun"); mikrofonu bilen asistan verir.</summary>
    public Func<string>? VoiceCheckReport { get; set; }

    /// <summary>Rahatsız etmeyi ileri bir zamana kuran asistan işlevi (başlangıç, bitiş).</summary>
    public Func<DateTime, DateTime, string>? QuietSchedule { get; set; }

    private string QuietCommand(string action, string minutes, string start = "")
    {
        var off = Simplify(action) is "kapat" or "bitir" or "iptal";
        var length = int.TryParse(minutes, out var value) && value > 0 ? TimeSpan.FromMinutes(Math.Min(value, 24 * 60)) : (TimeSpan?)null;
        var now = DateTime.Now;
        // "Bu akşam 9'dan sonra": başlangıç ileri bir zamansa sessizlik o zaman başlar; süre söylenmediyse sabah 08:00'e kadar.
        if (!off && QuietSchedule is { } schedule && start.Trim().Length > 0
            && TurkishTime.Parse(Ablative().Replace(start, "$1"), now) is { } from && from > now.AddMinutes(1))
        {
            var morning = from.Date.AddHours(from.Hour < 8 ? 8 : 32);
            return schedule(from, length is { } span ? from + span : morning);
        }

        return QuietControl is not { } control
            ? "Rahatsız etme modu şu an kullanılamıyor."
            : control(off ? null : length ?? TimeSpan.FromMinutes(60));
    }

    /// <summary>"9'dan sonra", "21:00'den itibaren" → "9", "21:00": ayrılma eki saat ayrıştırıcısına girmez.</summary>
    [System.Text.RegularExpressions.GeneratedRegex(@"(\d)['’]?(?:dan|den|tan|ten)(?: sonra| itibaren)?\b")]
    private static partial System.Text.RegularExpressions.Regex Ablative();

    /// <summary>Olay geldi (bilgisayara dönüş ya da bir uygulamanın öne gelmesi): bağlı hatırlatmalar söylenir.</summary>
    public void FireTriggers(string trigger, string? app = null)
    {
        foreach (var reminder in reminders.TakeTriggered(trigger, app))
        {
            RememberFired(reminder);
            TimerElapsed?.Invoke(this, ReminderStore.Announcement(reminder) + (MomentNote(reminder.Text) is { } related ? " " + related : ""));
        }
    }

    /// <summary>Ekran süresi sayacı; ayarlarda kapalıysa null.</summary>
    public ActivityTracker? Activity { get; set; }

    private QuickReply ScreenTimeCommand(string day, string app)
    {
        if (Activity is not { } activity)
        {
            return new QuickReply("Ekran süresi sayacı kapalı; Ayarlar › Akıllı yardımcılar'dan açabilirsin.");
        }

        var yesterday = Simplify(day) is "dun" or "dunku";
        var when = yesterday ? DateTime.Now.AddDays(-1) : DateTime.Now;
        return new QuickReply(activity.Describe(when, yesterday ? "dün" : "bugün", string.IsNullOrWhiteSpace(app) ? null : app));
    }

    /// <summary>
    /// "Çalışma modu rutinine Spotify'ı ekle": rutinin sonuna "uygulama aç" (alan adıysa "site aç") adımı ekler. Eskiden
    /// model "bunu yapamıyorum" diyordu; adımlar yalnızca Rutinler sayfasından eklenebiliyordu.
    /// </summary>
    internal string AddRoutineStep(string name, string target)
    {
        var routine = Settings.Routines.Keys.FirstOrDefault(key => Simplify(key) == Simplify(name));
        if (routine is null)
        {
            return $"'{name}' adında bir rutin yok. Tanımlı rutinler: {string.Join(", ", Settings.Routines.Keys)}.";
        }

        var thing = target.Trim().Contains('.', StringComparison.Ordinal) ? target.Trim() : TurkishGrammar.Capitalize(target.Trim());
        if (thing.Length < 2)
        {
            return "Rutine neyi ekleyeyim?";
        }

        var website = thing.Contains('.', StringComparison.Ordinal) && !thing.Contains(' ', StringComparison.Ordinal);
        var step = website ? $"site:{thing}" : $"uygulama:{thing}";
        var title = TurkishGrammar.Capitalize(routine);
        if (Settings.Routines[routine].Contains(step, StringComparer.OrdinalIgnoreCase))
        {
            return $"{title} rutininde bu adım zaten var.";
        }

        Settings.Routines[routine].Add(step);
        SaveSettings?.Invoke(Settings);
        SettingsChanged?.Invoke(this, EventArgs.Empty);
        ledger.Record(DataFlow.Local, "Rutin", $"{title} rutinine adım eklendi");
        return $"{title} rutininin sonuna ekledim: {thing} {(website ? "sitesini" : "uygulamasını")} aç. Rutinler sayfasından sırasını değiştirebilir ya da kaldırabilirsin.";
    }

    /// <summary>
    /// "rutin_olustur": cümleden çıkarılan rutini kaydeder ve zamanlar (bkz. RoutineSentence). Aynı adda rutin varsa adına
    /// sıra numarası eklenir; mevcut bir rutinin üzerine yazılmaz.
    /// </summary>
    private string CreateRoutine(string name, string steps, string when)
    {
        var list = steps.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        if (list.Count == 0 || RoutineSchedule.Parse(when) is not { } schedule)
        {
            return "Rutini anlayamadım; ne zaman ve ne yapayım, bir daha söyler misin?";
        }

        var title = name;
        for (var number = 2; Settings.Routines.ContainsKey(title); number++)
        {
            title = $"{name} {number}";
        }

        Settings.Routines[title] = list;
        Settings.RoutineSchedules[title] = schedule.Format();
        SaveSettings?.Invoke(Settings);
        SettingsChanged?.Invoke(this, EventArgs.Empty);
        var said = list.Select(RoutineStep.Parse).Select(step =>
        {
            var label = RoutineStep.Kinds.FirstOrDefault(kind => kind.Action == step.Action)?.Label ?? step.Action.ToString();
            return step.Value.Length > 0 ? $"{label.ToLower(Turkish)} ({step.Value})" : label.ToLower(Turkish);
        });
        return $"Tamam, {title} kuruldu: {schedule.Describe().ToLower(Turkish)} {string.Join(", ", said)}. Rutinler sayfasından değiştirebilirsin.";
    }

    /// <summary>"rutin_zamanla": rutini her gün / hafta içi / hafta sonu belirli saatte ya da Friday açılınca çalıştırır.</summary>
    private string ScheduleRoutine(string name, string when)
    {
        var routine = Settings.Routines.Keys.FirstOrDefault(key => Simplify(key) == Simplify(name));
        if (routine is null)
        {
            return $"'{name}' adında bir rutin yok. Tanımlı rutinler: {string.Join(", ", Settings.Routines.Keys)}.";
        }

        if (Simplify(when) is "kapat" or "kaldir" or "iptal" or "")
        {
            Settings.RoutineSchedules.Remove(routine);
            SaveSettings?.Invoke(Settings);
            SettingsChanged?.Invoke(this, EventArgs.Empty);
            return $"{TurkishGrammar.Capitalize(routine)} artık kendiliğinden çalışmayacak.";
        }

        if (RoutineSchedule.Parse(when) is not { } schedule)
        {
            return "Zamanı anlayamadım; '09:00 haftaici', '18:30 hergun' ya da 'acilis' biçiminde ver.";
        }

        Settings.RoutineSchedules[routine] = schedule.Format();
        SaveSettings?.Invoke(Settings);
        SettingsChanged?.Invoke(this, EventArgs.Empty);
        return $"Tamam, {routine} {schedule.Describe().ToLower(Turkish)} kendiliğinden çalışacak.";
    }

    /// <summary>"dosya:" adımı: tam yol ya da masaüstü, belgeler, indirilenler, resimler, müzik, videolar.</summary>
    private static string OpenPath(string value)
    {
        var path = Simplify(value) switch
        {
            "masaustu" => Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            "belgeler" or "belgelerim" => Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "indirilenler" or "indirmeler" => WatchService.DownloadsFolder(),
            "resimler" or "resimlerim" => Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
            "muzik" or "muziklerim" => Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),
            "videolar" or "videolarim" => Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
            _ => Environment.ExpandEnvironmentVariables(value.Trim().Trim('"'))
        };
        if (!File.Exists(path) && !Directory.Exists(path))
        {
            return $"{value} bulunamadı.";
        }

        using var process = Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        var leaf = Path.GetFileName(path.TrimEnd('\\'));
        return $"{(leaf.Length > 0 ? leaf : path)} açıldı.";
    }
}
