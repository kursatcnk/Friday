using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Friday.Core;

namespace Friday.Infrastructure;

/// <summary>Arka planda araştırma raporu, takvim, İndirilenler'i düzenleme, gün sonu özeti ve evet/hayır onayları.</summary>
public sealed partial class AssistantTools
{
    private static readonly TimeSpan ConfirmationLife = TimeSpan.FromMinutes(3);
    private static readonly JsonSerializerOptions UndoJson = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private readonly CancellationTokenSource _background = new();
    private Task _research = Task.CompletedTask;
    private string _researchTopic = "";
    private string? _lastReport;
    private CalendarService? _calendar;
    private Func<CancellationToken, Task<QuickReply>>? _pendingAction;
    private DateTime _pendingAt;

    /// <summary>Raporların yazılacağı klasör (D:\Friday\data\reports).</summary>
    public string ReportFolder { get; set; } = "";

    /// <summary>İndirilenler düzenlemesinin geri alma kaydı (D:\Friday\data\downloads-undo.json).</summary>
    public string UndoFile { get; set; } = "";

    /// <summary>Dil modelinin hazır olduğu an (ilk açılışta arkada yüklenir); arka plan raporu bunu bekler.</summary>
    public Task BrainReady { get; set; } = Task.CompletedTask;

    public CalendarService Calendar
    {
        get
        {
            if (_calendar is null)
            {
                _calendar = new CalendarService(http, ledger);
                _calendar.Alert += (_, message) => TimerElapsed?.Invoke(this, message);
            }

            return _calendar;
        }
    }

    private readonly System.Collections.Concurrent.ConcurrentQueue<DownloadOffer> _downloadOffers = new();

    /// <summary>İndirilen bir belgeden çıkan öneri; uygun anda sorulur (bkz. <see cref="NextDownloadOffer"/>).</summary>
    public void QueueDownloadOffer(DownloadOffer offer) => _downloadOffers.Enqueue(offer);

    /// <summary>
    /// Sırada bekleyen indirme önerisi: söylenecek cümle; "evet" denirse hatırlatma kurulur. Zamanı geçmiş öneriler atlanır.
    /// </summary>
    public string? NextDownloadOffer(DateTime now)
    {
        if (!Settings.DownloadOffers)
        {
            _downloadOffers.Clear();
            return null;
        }

        while (_downloadOffers.TryDequeue(out var offer))
        {
            if (offer.ReminderAt <= now)
            {
                continue;
            }

            Ask("indirme", _ => Task.FromResult(new QuickReply(
                ReminderCommand("ekle", offer.ReminderAt.ToString("d MMMM HH:mm", Turkish), offer.ReminderText))));
            return offer.Speech;
        }

        return null;
    }

    private DateOnly _routineIdeaDay;
    private readonly HealthWatch _health = new();

    /// <summary>
    /// Sistem sağlığı bekçisi (dakikada bir): bellek uzun süre doluysa en çok kullanan uygulamayı kapatmayı, sistem
    /// sürücüsü dolmak üzereyse disk analizini önerir (bkz. HealthWatch). "Evet" denince uygulama nazikçe kapatılır.
    /// </summary>
    public string? HealthNudge(DateTime now)
    {
        if (!Settings.HealthAlerts)
        {
            return null;
        }

        string? top = null;
        long topBytes = 0;
        if (SystemProbe.MemoryLoad() >= 90)
        {
            var processes = System.Diagnostics.Process.GetProcesses();
            (string Name, long Bytes) heaviest;
            try
            {
                heaviest = processes
                .GroupBy(process => process.ProcessName, StringComparer.OrdinalIgnoreCase)
                .Select(group => (Name: group.Key, Bytes: group.Sum(process => { try { return process.WorkingSet64; } catch (InvalidOperationException) { return 0L; } })))
                .Where(item => !item.Name.Equals("Friday", StringComparison.OrdinalIgnoreCase) && !item.Name.Equals("ollama", StringComparison.OrdinalIgnoreCase)
                               && !item.Name.StartsWith("ollama", StringComparison.OrdinalIgnoreCase) && item.Name is not ("System" or "Memory Compression" or "Idle"))
                .MaxBy(item => item.Bytes);
            }
            finally
            {
                foreach (var process in processes)
                {
                    process.Dispose();
                }
            }

            (top, topBytes) = (heaviest.Name is { Length: > 0 } name ? char.ToUpper(name[0], Turkish) + name[1..] : null, heaviest.Bytes);
        }

        var system = Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\";
        var drives = DriveInfo.GetDrives().Where(drive => drive is { IsReady: true, DriveType: DriveType.Fixed })
            .Select(drive => (drive.Name, drive.AvailableFreeSpace / 1024.0 / 1024 / 1024, (double)drive.AvailableFreeSpace / drive.TotalSize,
                drive.Name.Equals(system, StringComparison.OrdinalIgnoreCase)))
            .ToList();
        if (_health.Check(new HealthSample(SystemProbe.MemoryLoad(), top, topBytes, drives), now) is not { } issue)
        {
            return null;
        }

        Ask("sistem", issue.CloseApp is { } app
            ? _ => Task.FromResult(CloseAppCommand(app) ?? new QuickReply($"{app} zaten kapanmış."))
            : _ => Task.FromResult(new QuickReply(DiskReport())));
        return issue.Speech;
    }

    /// <summary>
    /// Alışkanlıktan rutin önerisi (günde en fazla bir kez): sabah ilk iş hep aynı uygulamalar açılıyorsa bunları açılışta
    /// kendiliğinden açan bir rutin önerilir; "evet" denince kurulur (bkz. RoutineSuggestion, CreateRoutine).
    /// </summary>
    public string? RoutineIdeaNudge(DateTime now)
    {
        var today = DateOnly.FromDateTime(now);
        if (!Settings.RoutineIdeas || Activity is not { } activity || _routineIdeaDay == today)
        {
            return null;
        }

        _routineIdeaDay = today;
        var inRoutines = Settings.Routines.Values.SelectMany(steps => steps)
            .Where(step => step.StartsWith("uygulama:", StringComparison.OrdinalIgnoreCase)).Select(step => step[9..].Trim()).ToList();
        if (RoutineSuggestion.Suggest(activity.Between, now, inRoutines) is not { } idea)
        {
            return null;
        }

        Ask("rutin_onerisi", _ => Task.FromResult(new QuickReply(
            CreateRoutine("sabah rutini", string.Join("|", idea.Apps.Select(app => "uygulama:" + app)), RoutineSchedule.Startup))));
        return idea.Speech;
    }

    /// <summary>"Evet" ya da "hayır" bekleyen bir soru var mı (ör. İndirilenler'i düzenleyeyim mi?).</summary>
    public bool HasPendingConfirmation => _pendingAction is not null && DateTime.Now - _pendingAt < ConfirmationLife;

    /// <summary>Bir soru sorulur; "evet" denince bu iş yapılır (3 dk içinde).</summary>
    private void Ask(string kind, Func<CancellationToken, Task<QuickReply>> run)
    {
        _pendingAction = run;
        _pendingAt = DateTime.Now;
        _pendingKind = kind;
        ledger.Record(DataFlow.Local, kind, "Onay bekleniyor");
    }

    // ---------- Araştırma raporu ----------

    private QuickReply ResearchCommand(string action, string topic)
    {
        if (Simplify(action) == "ac")
        {
            var report = _lastReport ?? LatestReport();
            if (report is null)
            {
                return new QuickReply("Henüz hazırladığım bir rapor yok. \"X hakkında rapor hazırla\" diyebilirsin.");
            }

            OpenFile(report);
            return new QuickReply("Raporu açtım.", Silent: true);
        }

        if (!_research.IsCompleted)
        {
            return new QuickReply($"Şu an \"{_researchTopic}\" hakkında bir rapor hazırlıyorum; bitince haber vereceğim.");
        }

        _researchTopic = topic.Trim();
        _research = Task.Run(() => ResearchAsync(_researchTopic, _background.Token));
        return new QuickReply($"Tamam, \"{_researchTopic}\" konusunu araştırıyorum. Birkaç dakika sürebilir; sen işine devam et, hazır olunca haber veririm.");
    }

    /// <summary>
    /// Arama → en iyi dört sayfanın okunması → yerel modelle kaynaklı bir Markdown raporu. Bitince sesli haber verilir.
    /// Rapor yalnızca D:\Friday\data\reports altına yazılır.
    /// </summary>
    private async Task ResearchAsync(string topic, CancellationToken cancellationToken)
    {
        try
        {
            await BrainReady.WaitAsync(cancellationToken).ConfigureAwait(false);
            ledger.Record(DataFlow.Outbound, "Araştırma", $"duckduckgo.com · \"{topic}\"");
            var results = await _web.SearchAsync(topic, cancellationToken).ConfigureAwait(false);
            var readable = results.Where(result => !result.Url.Contains("youtube.com", StringComparison.OrdinalIgnoreCase)).Take(4).ToList();
            if (readable.Count == 0)
            {
                TimerElapsed?.Invoke(this, $"\"{topic}\" için internette bir şey bulamadım.");
                return;
            }

            var pages = await Task.WhenAll(readable.Select(async result =>
            {
                try
                {
                    return (result, text: await _web.ReadAsync(new Uri(result.Url), 3500, cancellationToken, topic).ConfigureAwait(false));
                }
                catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or UriFormatException)
                {
                    return (result, text: result.Snippet);
                }
            })).ConfigureAwait(false);

            var sources = new StringBuilder();
            for (var index = 0; index < pages.Length; index++)
            {
                ledger.Record(DataFlow.Outbound, "Web sayfası", $"{new Uri(pages[index].result.Url).Host} okundu (rapor)");
                sources.AppendLine(CultureInfo.InvariantCulture, $"[{index + 1}] {pages[index].result.Title} ({pages[index].result.Url})")
                    .AppendLine(pages[index].text).AppendLine();
            }

            var instruction =
                $"Aşağıdaki kaynaklara dayanarak \"{topic}\" hakkında Türkçe bir rapor yaz. Biçim Markdown olsun: önce '## Özet' başlığı " +
                "altında 3-4 cümlelik özet; sonra konuya uygun 3-5 başlık altında madde işaretli önemli noktalar (rakamları, tarihleri ve " +
                "isimleri koru); en sonda '## Sonuç' başlığı altında 2 cümle. Her bilgi kaynaklarda geçmeli, kaynaklarda olmayan bilgi " +
                "uydurma. Bilginin hangi kaynaktan geldiğini [1] biçiminde belirt.";
            var body = WithoutTitle(await chat.CompleteAsync(Settings.OllamaModel, instruction, sources.ToString(), null, null, cancellationToken).ConfigureAwait(false));
            var folder = ReportFolder.Length > 0 ? ReportFolder : Path.Combine(AppContext.BaseDirectory, "reports");
            Directory.CreateDirectory(folder);
            var file = Path.Combine(folder, $"{DateTime.Now:yyyy-MM-dd-HHmm}-{Slug(topic)}.md");
            var document = new StringBuilder()
                .AppendLine(CultureInfo.InvariantCulture, $"# {TurkishGrammar.Capitalize(topic)}").AppendLine()
                .AppendLine(CultureInfo.InvariantCulture, $"_{DateTime.Now.ToString("d MMMM yyyy HH:mm", Turkish)} · Friday araştırma raporu_").AppendLine()
                .AppendLine(body).AppendLine()
                .AppendLine("## Kaynaklar").AppendLine();
            for (var index = 0; index < pages.Length; index++)
            {
                document.AppendLine(CultureInfo.InvariantCulture, $"{index + 1}. [{pages[index].result.Title}]({pages[index].result.Url})");
            }

            await File.WriteAllTextAsync(file, document.ToString(), cancellationToken).ConfigureAwait(false);
            _lastReport = file;
            ledger.Record(DataFlow.Local, "Rapor", $"\"{topic}\" raporu {Path.GetFileName(file)} olarak kaydedildi");
            var summary = Summary(body);
            TimerElapsed?.Invoke(this, $"\"{topic}\" raporu hazır. {summary} Görmek istersen raporu aç de.");
        }
        catch (OperationCanceledException)
        {
            // Friday kapandı.
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or UnauthorizedAccessException)
        {
            FridayLog.Error("Rapor hazırlanamadı", exception);
            TimerElapsed?.Invoke(this, $"\"{topic}\" raporunu hazırlayamadım: {(exception is HttpRequestException ? "internete ulaşamadım" : "dosyaya yazamadım")}.");
        }
    }

    /// <summary>Modelin kendi eklediği "# Başlık" satırları atılır; raporun başlığını Friday koyar.</summary>
    public static string WithoutTitle(string markdown) =>
        string.Join('\n', markdown.Replace("\r", "", StringComparison.Ordinal).Split('\n')
            .SkipWhile(line => line.Trim().Length == 0 || (line.StartsWith("# ", StringComparison.Ordinal)))).Trim();

    /// <summary>Raporun "Özet" bölümünün ilk iki cümlesi (okumak için).</summary>
    public static string Summary(string markdown)
    {
        var lines = markdown.Replace("\r", "", StringComparison.Ordinal).Split('\n');
        var start = Array.FindIndex(lines, line => line.TrimStart('#', ' ').StartsWith("Özet", StringComparison.OrdinalIgnoreCase));
        var text = string.Join(' ', lines.Skip(start + 1).TakeWhile(line => !line.StartsWith('#')).Select(line => line.Trim().TrimStart('-', '*', ' ')));
        text = System.Text.RegularExpressions.Regex.Replace(text, @"\s*\[\d+\]|\*\*|__", "").Trim();
        var sentences = text.Split(". ", StringSplitOptions.RemoveEmptyEntries).Take(2).ToList();
        return sentences.Count == 0 ? "" : string.Join(". ", sentences).TrimEnd('.') + ".";
    }

    /// <summary>"Yapay Zekâ Ajanları" → "yapay-zeka-ajanlari".</summary>
    public static string Slug(string text)
    {
        var map = new Dictionary<char, char> { ['ı'] = 'i', ['ş'] = 's', ['ğ'] = 'g', ['ü'] = 'u', ['ö'] = 'o', ['ç'] = 'c', ['â'] = 'a', ['î'] = 'i', ['û'] = 'u' };
        var slug = new StringBuilder();
        foreach (var letter in text.ToLower(Turkish))
        {
            var mapped = map.GetValueOrDefault(letter, letter);
            slug.Append(char.IsAsciiLetterOrDigit(mapped) ? mapped : '-');
        }

        var clean = System.Text.RegularExpressions.Regex.Replace(slug.ToString(), "-+", "-").Trim('-');
        return clean.Length == 0 ? "rapor" : clean[..Math.Min(clean.Length, 50)].TrimEnd('-');
    }

    private string? LatestReport()
    {
        var folder = ReportFolder.Length > 0 ? ReportFolder : Path.Combine(AppContext.BaseDirectory, "reports");
        return Directory.Exists(folder) ? Directory.GetFiles(folder, "*.md").OrderByDescending(File.GetLastWriteTime).FirstOrDefault() : null;
    }

    private static void OpenFile(string file)
    {
        try
        {
            Process.Start(new ProcessStartInfo(file) { UseShellExecute = true })?.Dispose();
        }
        catch (System.ComponentModel.Win32Exception)
        {
            // .md dosyası bir uygulamayla ilişkilendirilmemişse Not Defteri açar.
            Process.Start(new ProcessStartInfo("notepad.exe", $"\"{file}\"") { UseShellExecute = true })?.Dispose();
        }
    }

    // ---------- Takvim ----------

    /// <summary>
    /// "Bugün/yarın/bu hafta neler var": takvim bağlıysa etkinlikleri, her durumda da hatırlatmalar, son günü gelen ve
    /// gecikmiş işler, özel günler, ödeme günü gelen sabit giderler ve haftalık tekrarlar (bkz. <see cref="DayAgenda"/>).
    /// </summary>
    private async Task<QuickReply> CalendarCommandAsync(string day, CancellationToken cancellationToken)
    {
        var now = DateTime.Now;
        var today = DateOnly.FromDateTime(now);
        var kind = Simplify(day);
        if (kind == "sonraki")
        {
            return await NextEventAsync(now, cancellationToken).ConfigureAwait(false);
        }

        // "Pazartesi neler var": haftanın o günü (bugünse bugün, değilse sıradaki).
        var named = WeeklyFacts.Parse("her " + day.Trim().ToLower(Turkish)) is { Days.Count: 1 } weekly
            ? Enumerable.Range(0, 7).Select(today.AddDays).First(date => date.DayOfWeek == weekly.Days.First())
            : (DateOnly?)null;
        var (from, to, label) = kind switch
        {
            "yarin" => (today.AddDays(1), today.AddDays(2), "Yarın"),
            "hafta" => (today, today.AddDays(7), "Önümüzdeki 7 günde"),
            _ when named is { } date && date != today => (date, date.AddDays(1), date == today.AddDays(1) ? "Yarın" : TurkishGrammar.Capitalize(WeeklyFacts.DayName(date))),
            _ => (today, today.AddDays(1), "Bugün")
        };
        IReadOnlyList<CalendarEvent> events = Calendar.IsConfigured
            ? await Calendar.EventsAsync(from == today ? now : from.ToDateTime(TimeOnly.MinValue), to.ToDateTime(TimeOnly.MinValue), cancellationToken).ConfigureAwait(false)
            : [];
        var agenda = DayAgenda.Build(from, to, now, events, reminders.Upcoming, Todos?.Open ?? [], memory.Items, Expenses?.Bills ?? []);
        ledger.Record(DataFlow.Local, "Gündem", $"{label.ToLower(Turkish)} için {agenda.Count} kayıt bir araya getirildi");
        ShowListCard($"Gündem · {label.ToLower(Turkish)}", "\uE787", agenda.Select(item => new CardRow(item.Text,
            (to.DayNumber - from.DayNumber > 1 ? DayAgenda.DayLabel(item.Day, today) + " " : "")
            + (item.Time is { } time ? time.ToString("HH:mm", CultureInfo.InvariantCulture) : AgendaLabel(item.Kind)))));
        if (agenda.Count == 0)
        {
            return new QuickReply(Calendar.IsConfigured
                ? (kind == "bugun" ? "Bugün için takviminde ve kayıtlarında başka bir şey yok." : $"{label} takviminde ve kayıtlarında bir şey yok.")
                : $"{(kind == "bugun" ? "Bugün için" : label)} kayıtlarında bir şey yok. Toplantıların da gelsin istersen Ayarlar › Takvim'e takviminin gizli iCal adresini yapıştır.");
        }

        return new QuickReply(DayAgenda.Describe(agenda, from, to, today, label));
    }

    private static string AgendaLabel(AgendaKind kind) => kind switch
    {
        AgendaKind.Overdue => "gecikmiş",
        AgendaKind.Deadline => "son gün",
        AgendaKind.SpecialDay => "özel gün",
        AgendaKind.Bill => "ödeme",
        AgendaKind.Weekly => "her hafta",
        _ => "tüm gün"
    };

    private async Task<QuickReply> NextEventAsync(DateTime now, CancellationToken cancellationToken)
    {
        if (!Calendar.IsConfigured)
        {
            return reminders.Upcoming.Where(item => item.Trigger is null && item.Due > now).OrderBy(item => item.Due).FirstOrDefault() is { } reminder
                ? new QuickReply($"Takvimin bağlı değil; sıradaki hatırlatman {TurkishTime.Describe(reminder.Due, now)}: {TurkishGrammar.ToYou(reminder.Text)}.")
                : new QuickReply("Takvimini henüz bağlamadık. Ayarlar › Takvim bölümüne Google ya da Outlook takviminin gizli iCal adresini yapıştırman yeter.");
        }

        var events = await Calendar.EventsAsync(now, now.AddDays(30), cancellationToken).ConfigureAwait(false);
        if (events.FirstOrDefault(item => !item.AllDay) is not { } next)
        {
            return new QuickReply("Önümüzdeki 30 günde takviminde bir toplantı görünmüyor.");
        }

        return new QuickReply($"Sıradaki etkinliğin {Friday.Core.Calendar.Describe(next, now)}: {next.Title}" + (next.Location is { } place ? $", {place}." : "."));
    }

    // ---------- İndirilenler ----------

    private QuickReply DownloadsCommand(string action, string place = "")
    {
        if (Simplify(action) == "gerial")
        {
            return UndoSort();
        }

        // "Masaüstümü düzenle" İndirilenler'le aynı yoldan: önce plan, onayla taşıma, "geri al" ile dönüş. Kısayollar
        // (.lnk, .url) ve tanınmayan türler yerinde kalır.
        var desktop = Simplify(place) == "masaustu";
        var name = desktop ? "Masaüstü" : "İndirilenler";
        var folder = desktop ? Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory) : WatchService.DownloadsFolder();
        if (!Directory.Exists(folder))
        {
            return new QuickReply($"{name} klasörünü bulamadım.");
        }

        var files = Directory.GetFiles(folder).Select(file => (file, File.GetLastWriteTime(file)));
        var plan = DownloadSorter.Plan(folder, files, DateTime.Now);
        if (plan.Count == 0)
        {
            return new QuickReply($"{name} zaten düzenli; ayıracak dosya yok.");
        }

        Ask(name, _ => Task.FromResult(ApplySort(plan)));
        ShowListCard(name, "\uE896", plan
            .GroupBy(move => Path.GetFileName(Path.GetDirectoryName(move.To)) ?? "")
            .OrderByDescending(group => group.Count())
            .Select(group => new CardRow(group.Key, $"{group.Count()} dosya")));
        return new QuickReply($"{(desktop ? "Masaüstünde" : "İndirilenler'de")} {DownloadSorter.Summarize(plan)} var. Bunları Belgeler, Resimler gibi klasörlere ayırayım mı? Evet ya da hayır de.");
    }

    /// <summary>
    /// "dosya_duzenle": türe, aya ya da adı söylenen klasöre göre düzenleme planı (bkz. FileTidy). Plan kartta gösterilir,
    /// "evet" denince taşınır; "düzenlemeyi geri al" hepsini geri koyar.
    /// </summary>
    private QuickReply TidyCommand(string place, string kind, string monthly, string target)
    {
        var request = new TidyRequest(place, kind.Length > 0 ? kind : null, monthly == "evet", target.Length > 0 ? target : null);
        var (folder, name) = place switch
        {
            "masaustu" => (Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Masaüstü"),
            "belgeler" => (Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Belgeler"),
            "resimler" => (Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Resimler"),
            _ => (WatchService.DownloadsFolder(), "İndirilenler")
        };
        if (!Directory.Exists(folder))
        {
            return new QuickReply($"{name} klasörünü bulamadım.");
        }

        var plan = FileTidy.Plan(folder, Directory.GetFiles(folder).Select(file => (file, File.GetLastWriteTime(file))), request, DateTime.Now);
        if (plan.Count == 0)
        {
            return new QuickReply($"{name} klasöründe buna uyan, taşınacak bir dosya yok.");
        }

        Ask(name, _ => Task.FromResult(ApplySort(plan)));
        ShowListCard(name, "", plan
            .GroupBy(move => Path.GetRelativePath(folder, Path.GetDirectoryName(move.To)!))
            .OrderBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
            .Select(group => new CardRow(group.Key, $"{group.Count()} dosya")));
        return new QuickReply($"{name} klasöründe {FileTidy.Describe(request, plan)} taşıyacağım. Onaylıyor musun? Evet ya da hayır de.");
    }

    /// <summary>
    /// "Kopya dosyaları bul": İndirilenler ve Masaüstü'nün üst düzeyinde içeriği aynı dosyalar (bkz. DuplicateFinder). Fazlalar
    /// onayla Geri Dönüşüm Kutusu'na gider; kalıcı silinmez.
    /// </summary>
    private QuickReply DuplicatesCommand(string place)
    {
        var folders = place switch
        {
            "masaustu" => [Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)],
            "indirilenler" => [WatchService.DownloadsFolder()],
            _ => new[] { WatchService.DownloadsFolder(), Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory) }
        };
        var files = folders.Where(Directory.Exists).SelectMany(Directory.GetFiles)
            .Where(file => !DownloadFiles.IsPartial(file) && Path.GetExtension(file).ToLowerInvariant() is not (".lnk" or ".url" or ".ini"))
            .Select(file => new FileInfo(file)).Where(info => info.Length <= 4L << 30)
            .Select(info => (info.FullName, info.Length, info.LastWriteTime)).ToList();
        var groups = DuplicateFinder.Find(files, Hash);
        if (groups.Count == 0)
        {
            return new QuickReply("İçeriği aynı olan kopya dosya bulamadım.");
        }

        Ask("kopyalar", _ =>
        {
            var moved = groups.SelectMany(group => group.Extras).Count(RecycleBin.Send);
            ledger.Record(DataFlow.Local, "Kopya dosyalar", $"{moved} kopya Geri Dönüşüm Kutusu'na gönderildi");
            return Task.FromResult(new QuickReply($"{moved} kopyayı Geri Dönüşüm Kutusu'na gönderdim; gerekirse oradan geri alabilirsin."));
        });
        ShowListCard("Kopya dosyalar", "", groups.Take(MaxCardRows)
            .Select(group => new CardRow(Path.GetFileName(group.Keep), $"{group.Extras.Count} kopya · {DuplicateFinder.Size(group.Size * group.Extras.Count)}")));
        return new QuickReply(DuplicateFinder.Describe(groups) + ". Göndereyim mi? Evet ya da hayır de.");

        static string? Hash(string path)
        {
            try
            {
                using var stream = File.OpenRead(path);
                return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                return null;
            }
        }
    }

    /// <summary>Bekleyen soruya verilen "evet" ya da "hayır".</summary>
    private async Task<QuickReply> ConfirmAsync(bool yes, CancellationToken cancellationToken)
    {
        var pending = HasPendingConfirmation ? _pendingAction : null;
        var kind = NudgeKey(_pendingKind);
        _pendingAction = null;
        if (pending is null || !yes)
        {
            return new QuickReply("Tamam, dokunmadım." + (pending is null ? "" : Learn(kind, accepted: false)));
        }

        _ = Learn(kind, accepted: true);
        return await pending(cancellationToken).ConfigureAwait(false);
    }

    private QuickReply ApplySort(IReadOnlyList<FileMove> plan)
    {
        var done = new List<FileMove>();
        foreach (var move in plan)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(move.To)!);
                File.Move(move.From, move.To);
                done.Add(move);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Açık ya da kilitli dosya yerinde kalır.
            }
        }

        if (UndoFile.Length > 0)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(UndoFile)!);
            File.WriteAllText(UndoFile, JsonSerializer.Serialize(done, UndoJson));
        }

        ledger.Record(DataFlow.Local, "İndirilenler", $"{done.Count} dosya klasörlere taşındı (geri alınabilir)");
        return new QuickReply(done.Count == plan.Count
            ? $"{done.Count} dosyayı klasörlere ayırdım. Beğenmezsen \"düzenlemeyi geri al\" de."
            : $"{done.Count} dosyayı taşıdım; {plan.Count - done.Count} dosya açık olduğu için yerinde kaldı.");
    }

    private QuickReply UndoSort()
    {
        if (UndoFile.Length == 0 || !File.Exists(UndoFile))
        {
            return new QuickReply("Geri alınacak bir düzenleme yok.");
        }

        var moves = JsonSerializer.Deserialize<List<FileMove>>(File.ReadAllText(UndoFile)) ?? [];
        var restored = 0;
        foreach (var move in moves.Where(move => File.Exists(move.To) && !File.Exists(move.From)))
        {
            try
            {
                File.Move(move.To, move.From);
                restored++;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Kilitli dosya taşındığı yerde kalır.
            }
        }

        // Boşalan tür klasörleri silinir.
        foreach (var folder in moves.Select(move => Path.GetDirectoryName(move.To)).OfType<string>().Distinct())
        {
            if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any())
            {
                Directory.Delete(folder);
            }
        }

        File.Delete(UndoFile);
        ledger.Record(DataFlow.Local, "İndirilenler", $"Düzenleme geri alındı, {restored} dosya eski yerinde");
        return new QuickReply(restored == 0 ? "Geri alınacak dosya kalmamış." : $"{restored} dosyayı eski yerine koydum.");
    }

    // ---------- Gün sonu ----------

    /// <summary>"Günü kapat": bugünün kısa özeti ve yarına bakış (hatırlatmalar, takvim, hava).</summary>
    private async Task<QuickReply> DayEndAsync(CancellationToken cancellationToken)
    {
        var now = DateTime.Now;
        var parts = new List<string> { "Günün özeti." };
        var rows = new List<CardRow>();
        if (Rhythm is { Enabled: true } coach && coach.Today is { ActiveMinutes: >= 1 } today)
        {
            parts.Add(RhythmCoachLines.Status(today, TimeSpan.Zero));
            rows.Add(new CardRow("Bilgisayar başında", RhythmText.Compact(today.ActiveMinutes)));
            rows.Add(new CardRow("Mola", today.Breaks.ToString(CultureInfo.InvariantCulture)));
        }

        var talks = history.Read(history.Today).Count;
        if (talks > 0)
        {
            parts.Add($"Bugün benimle {talks} kez konuştun.");
            rows.Add(new CardRow("Sohbet", $"{talks} soru"));
        }

        var tomorrow = now.Date.AddDays(1);
        var dueTomorrow = reminders.Upcoming.Where(item => item.Due.Date == tomorrow).ToList();
        var events = Calendar.IsConfigured
            ? await Calendar.EventsAsync(tomorrow, tomorrow.AddDays(1), cancellationToken).ConfigureAwait(false)
            : [];
        if (events.Count > 0)
        {
            var first = events[0];
            parts.Add($"Yarın {events.Count} etkinliğin var; ilki {(first.AllDay ? "tüm gün" : first.Start.ToString("HH:mm", CultureInfo.InvariantCulture) + "'" + RhythmText.TimeSuffix(first.Start))} {first.Title}.");
            rows.Add(new CardRow("Yarın ilk etkinlik", first.AllDay ? first.Title : $"{first.Start:HH:mm} {first.Title}"));
        }

        if (dueTomorrow.Count > 0)
        {
            parts.Add($"Yarın için {dueTomorrow.Count} hatırlatma kurulu; ilki {dueTomorrow[0].Due.ToString("HH:mm", CultureInfo.InvariantCulture)}'{RhythmText.TimeSuffix(dueTomorrow[0].Due)}.");
            rows.Add(new CardRow("Yarın hatırlatma", $"{dueTomorrow.Count}"));
        }

        LifeDayEnd(parts, rows, now);

        try
        {
            parts.Add(await WeatherSpeechAsync("", "yarin", rainQuestion: false, cancellationToken).ConfigureAwait(false));
            _ = TakeCard();
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            // İnternet yoksa hava atlanır.
        }

        var address = Settings.AddressAs.Trim();
        parts.Add((now.Hour >= 21 || now.Hour < 4 ? "İyi geceler" : "İyi akşamlar") + (address.Length > 0 ? $", {address}." : "."));
        ShowCard(new AnswerCard("Gün sonu", "\uE708") { Rows = rows });
        return new QuickReply(string.Join(" ", parts));
    }
}
