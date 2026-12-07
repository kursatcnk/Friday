using System.Globalization;
using Friday.Core;

namespace Friday.Infrastructure;

/// <summary>Durum raporu, bilgisayar kontrolü, nöbetçiler, şans, kronometre ve özel komutlar.</summary>
public sealed partial class AssistantTools
{
    private readonly Random _random = new();
    /// <summary>Kronometre (App kalıcı olanını verir; verilmezse bellekte çalışır).</summary>
    public Chronometer Chronometer { get; set; } = new();
    private WatchService? _watches;

    /// <summary>Ekran görüntülerinin kaydedileceği klasör (D:\Friday\data\captures).</summary>
    public string CaptureFolder { get; set; } = "";

    /// <summary>Özel komut sesle eklenince ayarları diske yazar.</summary>
    public Action<FridaySettings>? SaveSettings { get; set; }

    /// <summary>Ayarlar sesle değişti (özel komut eklendi); panel rutin listesini yeniler.</summary>
    public event EventHandler? SettingsChanged;

    public WatchService Watches
    {
        get
        {
            if (_watches is null)
            {
                _watches = new WatchService(ledger);
                _watches.Fired += (_, message) => TimerElapsed?.Invoke(this, message);
            }

            return _watches;
        }
    }

    /// <summary>
    /// "Durum raporu": işlemci, bellek, ekran kartı, disk, sıradaki hatırlatma, günün ritmi, nöbetler ve kurulu kapanma;
    /// bir şey dikkat istiyorsa onu söyler, yoksa "her şey yolunda".
    /// </summary>
    public async Task<QuickReply> StatusReportAsync(CancellationToken cancellationToken)
    {
        var cpuTask = SystemProbe.CpuBusyAsync(TimeSpan.FromMilliseconds(600), cancellationToken);
        var gpuTask = SystemProbe.GpuAsync(cancellationToken);
        var cpu = await cpuTask.ConfigureAwait(false);
        var gpu = await gpuTask.ConfigureAwait(false);
        var memory = SystemProbe.MemoryLoad();
        var now = DateTime.Now;
        ShowStatusCard(cpu, memory, gpu);
        var warnings = new List<string>();
        var parts = new List<string>
        {
            $"İşlemci yüzde {Math.Round(cpu)}, bellek yüzde {memory}" + (gpu is null ? "." : $", ekran kartı {gpu.Temperature} derece.")
        };

        if (cpu > 85)
        {
            warnings.Add("işlemci çok yüklü");
        }

        if (memory > 90)
        {
            warnings.Add("bellek neredeyse dolu");
        }

        if (gpu is { Temperature: > 83 })
        {
            warnings.Add("ekran kartı sıcak");
        }

        foreach (var drive in DriveInfo.GetDrives().Where(drive => drive is { IsReady: true, DriveType: DriveType.Fixed }))
        {
            var free = drive.AvailableFreeSpace / 1024.0 / 1024 / 1024;
            if (free < 15 || drive.AvailableFreeSpace < drive.TotalSize / 10)
            {
                warnings.Add($"{drive.Name.TrimEnd('\\', ':')} diskinde yalnızca {Math.Round(free)} GB boş kaldı");
            }
        }

        if (reminders.Upcoming is [var next, ..] && next.Due.Date <= now.Date.AddDays(1))
        {
            parts.Add($"Sıradaki hatırlatma {TurkishTime.Describe(next.Due, now)}: {(next.Text.Length > 0 ? next.Text : "zamanlayıcı")}.");
        }

        if (Rhythm is { Enabled: true } coach && coach.Today.ActiveMinutes >= 1)
        {
            var stretch = coach.CurrentStretch;
            parts.Add($"Bugün {RhythmCoachLines.Span(TimeSpan.FromMinutes(coach.Today.ActiveMinutes))} bilgisayar başındasın" +
                      (stretch >= TimeSpan.FromMinutes(20) ? $", şu an {RhythmCoachLines.Span(stretch)} aralıksız." : "."));
        }

        if (_watches?.Active is { Count: > 0 } watching)
        {
            parts.Add($"Nöbette: {TurkishGrammar.Join([.. watching.Select(watch => watch.Describe())])} bekliyorum.");
        }

        if (SystemControl.ShutdownAt is { } shutdown && shutdown > now)
        {
            parts.Add($"Bilgisayar {shutdown.ToString("HH:mm", CultureInfo.InvariantCulture)}'{RhythmText.TimeSuffix(shutdown)} kapanacak.");
        }

        parts.Add(warnings.Count == 0 ? "Her şey yolunda." : $"Dikkat: {TurkishGrammar.Join(warnings)}.");
        var address = Settings.AddressAs.Trim();
        ledger.Record(DataFlow.Local, "Durum raporu", "İşlemci, bellek, ekran kartı ve disk ölçüldü");
        return new QuickReply((address.Length > 0 ? $"Durum raporu, {address}. " : "Durum raporu. ") + string.Join(" ", parts));
    }

    private QuickReply SystemCommand(string action, string minutesText)
    {
        // Kapatmadan önce kontrol (Ayarlar'dan kapatılabilir): kaydedilmemiş belge ya da süren indirme varsa önce sorulur.
        if (Simplify(action) == "kapat" && Settings.ShutdownCheck)
        {
            var tomorrow = reminders.Upcoming.Where(item => item.Due.Date == DateTime.Today.AddDays(1)).MinBy(item => item.Due) is { } first
                ? $"{first.Due:HH:mm}'de {TurkishGrammar.ToYou(first.Text)}"
                : null;
            var downloads = Directory.Exists(WatchService.DownloadsFolder()) ? Directory.GetFiles(WatchService.DownloadsFolder()) : [];
            if (ShutdownCheck.Warning(Desktop.Windows().Select(window => window.Title), downloads, tomorrow) is { } warning)
            {
                Ask("kapanis", _ => Task.FromResult(new QuickReply(SystemControl.ScheduleShutdown(
                    int.TryParse(minutesText.Split('.')[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var later) ? later : 1))));
                return new QuickReply(warning);
            }
        }

        var text = Simplify(action) switch
        {
            "kilitle" => SystemControl.Lock(),
            "uyku" => SystemControl.Sleep(),
            "ekrankapat" => SystemControl.MonitorOff(),
            "masaustu" => SystemControl.ShowDesktop(),
            "temakoyu" => SystemControl.SetTheme(dark: true),
            "temaacik" => SystemControl.SetTheme(dark: false),
            "ekrangoruntusu" => Screenshot(),
            "sonekrangoruntusu" => LastScreenshot(),
            "kapat" => SystemControl.ScheduleShutdown(
                int.TryParse(minutesText.Split('.')[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var minutes) ? minutes : 1),
            "kapatiptal" => SystemControl.CancelShutdown(),
            "pil" => SystemControl.Battery(),
            _ => $"Bilinmeyen bilgisayar işlemi: {action}"
        };
        ledger.Record(DataFlow.Local, "Bilgisayar", text);
        return new QuickReply(text);
    }

    private string Screenshot()
    {
        var folder = CaptureFolder.Length > 0 ? CaptureFolder : Path.Combine(AppContext.BaseDirectory, "captures");
        var file = SystemControl.Screenshot(folder);
        return $"Ekran görüntüsünü aldım: {Path.GetFileName(file)}. Friday'in veri klasöründeki captures klasöründe.";
    }

    /// <summary>En son ekran görüntüsünü (Friday'in ya da Windows'un aldığı) varsayılan resim görüntüleyicide açar.</summary>
    private string LastScreenshot()
    {
        var friday = CaptureFolder.Length > 0 ? CaptureFolder : Path.Combine(AppContext.BaseDirectory, "captures");
        var windows = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Screenshots");
        if (ScreenshotFiles.Newest([friday, windows]) is not { } file)
        {
            return "Henüz bir ekran görüntüsü bulamadım; \"ekran görüntüsü al\" dersen alırım.";
        }

        Launch(file.FullName);
        var when = file.LastWriteTime;
        var day = when.Date == DateTime.Today ? "bugün" : when.Date == DateTime.Today.AddDays(-1) ? "dün" : when.ToString("d MMMM", Turkish);
        return $"Son ekran görüntüsünü açtım ({day} {when.ToString("HH:mm", CultureInfo.InvariantCulture)}).";
    }

    private async Task<QuickReply> WatchCommandAsync(string action, string degrees, CancellationToken cancellationToken)
    {
        var text = Simplify(action) switch
        {
            "indirme" => await Watches.StartAsync(new WatchRequest(WatchKind.Download), cancellationToken).ConfigureAwait(false),
            "bosta" => await Watches.StartAsync(new WatchRequest(WatchKind.Idle), cancellationToken).ConfigureAwait(false),
            "internet" => await Watches.StartAsync(new WatchRequest(WatchKind.Internet), cancellationToken).ConfigureAwait(false),
            "gpu" => await Watches.StartAsync(new WatchRequest(WatchKind.GpuTemperature,
                double.TryParse(degrees, NumberStyles.Float, CultureInfo.InvariantCulture, out var limit) ? Math.Clamp(limit, 50, 100) : 85),
                cancellationToken).ConfigureAwait(false),
            "liste" => WatchList(),
            "iptal" => Watches.CancelAll(),
            _ => $"Bilinmeyen nöbet: {action}"
        };
        return new QuickReply(text);
    }

    private string WatchList()
    {
        ShowListCard("Nöbette", "\uE7B3", Watches.Active.Select(watch => new CardRow(TurkishGrammar.Capitalize(watch.Describe()), "bekliyor")));
        return Watches.List();
    }

    private QuickReply LuckCommand(string action, string count, string from, string to)
    {
        static int Number(string text, int fallback) =>
            int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : fallback;

        return new QuickReply(Simplify(action) switch
        {
            "yazitura" => Chance.CoinFlip(_random),
            "zar" => Chance.Dice(_random, Number(count, 1)),
            _ => Chance.Number(_random, Number(from, 1), Number(to, 100))
        });
    }

    /// <summary>Kronometre: başlat (duraklatılmışsa sürdürür), durdur/duraklat, devam, tur, sıfırla, durum.</summary>
    private QuickReply StopwatchCommand(string action)
    {
        var now = DateTime.Now;
        var watch = Chronometer;
        var elapsed = watch.Elapsed(now);
        void Card(string caption) => ShowCard(new AnswerCard("Kronometre", "\uE916") { Big = Chronometer.Clock(watch.Elapsed(now)), BigCaption = caption });
        switch (Simplify(action))
        {
            case "baslat" or "devam" or "surdur":
                if (watch.Running)
                {
                    return new QuickReply($"Kronometre zaten çalışıyor: {SpokenDuration.Of(elapsed)}.");
                }

                watch.Start(now);
                return new QuickReply(elapsed > TimeSpan.Zero ? $"Kronometre kaldığı yerden sürüyor: {SpokenDuration.Of(elapsed)}." : "Kronometre başladı.");
            case "durdur" or "duraklat" or "bitir":
                if (!watch.Pause(now))
                {
                    return new QuickReply(elapsed > TimeSpan.Zero ? $"Kronometre zaten durmuş: {SpokenDuration.Of(elapsed)}." : "Çalışan bir kronometre yok.");
                }

                Card("durdu");
                return new QuickReply($"Kronometreyi durdurdum: {SpokenDuration.Of(elapsed)}." + (watch.Laps.Count > 0 ? $" {watch.Laps.Count} tur var." : ""));
            case "tur":
                if (watch.Lap(now) is not { } lap)
                {
                    return new QuickReply("Kronometre çalışmıyor; önce \"kronometreyi başlat\" de.");
                }

                return new QuickReply(lap.Number == 1
                    ? $"1. tur: {SpokenDuration.Of(lap.Split)}."
                    : $"{lap.Number}. tur: {SpokenDuration.Of(lap.Split)}, toplam {SpokenDuration.Of(lap.Total)}.");
            case "sifirla":
                watch.Reset();
                return new QuickReply(elapsed > TimeSpan.Zero ? $"Kronometreyi sıfırladım; {SpokenDuration.Of(elapsed)} göstermişti." : "Kronometre zaten sıfırda.");
            default:
                if (elapsed <= TimeSpan.Zero)
                {
                    return new QuickReply("Çalışan bir kronometre yok. \"Kronometreyi başlat\" diyebilirsin.");
                }

                Card(watch.Running ? "çalışıyor" : "durdu");
                return new QuickReply($"Kronometre {SpokenDuration.Of(elapsed)} gösteriyor" + (watch.Running ? "." : "; şu an durmuş."));
        }
    }

    /// <summary>"Baha dediğimde 'x' de": özel komutu ayarlara ekler; aynı ifade varsa üzerine yazar.</summary>
    private QuickReply AddCustomCommand(string phrase, string step)
    {
        RoutineStep parsed;
        try
        {
            parsed = RoutineStep.Parse(step);
        }
        catch (FormatException)
        {
            return new QuickReply("Bu komutu anlayamadım; \"X dediğimde Y de\" ya da \"X dediğimde Spotify'ı aç\" gibi söyle.");
        }

        // Yeni söz komutları otomasyon kuralı olur (okunur, onaylanır, Otomasyonlar sayfasında görünür); eskiden
        // tanımlanmış bir sözün komutu Rutinler'de kaldığı için orada güncellenir.
        if (Automations is not null && !Settings.Triggers.ContainsKey(phrase))
        {
            return AddAutomation(AutomationText.Key(AutomationTrigger.Phrase), phrase, parsed.Format(), silent: false);
        }

        Settings.Triggers[phrase] = [parsed.Format()];
        SaveSettings?.Invoke(Settings);
        SettingsChanged?.Invoke(this, EventArgs.Empty);
        ledger.Record(DataFlow.Local, "Özel komut", $"\"{phrase}\" eklendi");
        // "Spotify uygulamasını aç" → "Spotify uygulamasını açacağım".
        var what = parsed.Action == RoutineAction.Say ? $"\"{parsed.Value}\" diyeceğim" : parsed.Describe() + "acağım";
        return new QuickReply($"Tamam, cümlende \"{phrase}\" geçince {what}. Rutinler sayfasından değiştirebilir ya da silebilirsin.");
    }

    /// <summary>Özel komutun adımlarını çalıştırır.</summary>
    private async Task<QuickReply?> TriggerReplyAsync(string name, CancellationToken cancellationToken)
    {
        var match = Settings.Triggers.FirstOrDefault(trigger => string.Equals(trigger.Key, name, StringComparison.OrdinalIgnoreCase));
        if (match.Key is null)
        {
            return await PhraseAutomationReplyAsync(name, cancellationToken).ConfigureAwait(false);
        }

        var reply = await RunStepsAsync(match.Value, cancellationToken).ConfigureAwait(false);
        ledger.Record(DataFlow.Local, "Özel komut", $"\"{match.Key}\" çalıştı");
        return reply is null ? null : reply.Text.Length > 0 || reply.Script is not null ? reply : reply with { Text = "Tamam." };
    }

    /// <summary>
    /// Rutin ya da özel komut adımlarını sırayla çalıştırır; söylenecekler aynı sırayla birleşir. Günün özeti adımı varsa
    /// null döner (özeti dil modeli kurar). Hatalı adım atlanır.
    /// </summary>
    private async Task<QuickReply?> RunStepsAsync(IEnumerable<string> texts, CancellationToken cancellationToken)
    {
        var steps = new List<RoutineStep>();
        foreach (var text in texts)
        {
            try
            {
                steps.Add(RoutineStep.Parse(text));
            }
            catch (FormatException)
            {
                FridayLog.Warn($"Geçersiz adım atlandı: {text}");
            }
        }

        if (steps.Any(step => step.Action == RoutineAction.Briefing))
        {
            return null;
        }

        var said = new List<string>();
        IReadOnlyList<CoachStep>? script = null;
        foreach (var step in steps)
        {
            switch (step.Action)
            {
                case RoutineAction.App:
                    OpenApp(step.Value);
                    break;
                case RoutineAction.Website:
                    OpenWebsite(step.Value);
                    break;
                case RoutineAction.Search:
                    Search(step.Value);
                    break;
                case RoutineAction.Media:
                    await MediaAsync(step.Value).ConfigureAwait(false);
                    break;
                case RoutineAction.LinguaFlow:
                    await LinguaFlowAsync("baslat", cancellationToken).ConfigureAwait(false);
                    break;
                case RoutineAction.Rhythm:
                    var parts = step.Value.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                    var reply = RhythmCommand(parts[0], parts.Length > 1 ? parts[1] : "");
                    script ??= reply.Script;
                    if (reply.Script is null)
                    {
                        said.Add(reply.Text);
                    }

                    break;
                case RoutineAction.Say:
                    said.Add(step.Value);
                    break;
                case RoutineAction.Volume:
                    SystemVolume.Apply(Math.Clamp(step.Number, 0, 100));
                    break;
                case RoutineAction.Wait:
                    await Task.Delay(TimeSpan.FromSeconds(Math.Clamp(step.Number, 0, 60)), cancellationToken).ConfigureAwait(false);
                    break;
                case RoutineAction.Remind:
                    var remind = step.Value.Split('|', 2, StringSplitOptions.TrimEntries);
                    said.Add(ReminderCommand("kur", remind[0], remind[1]));
                    break;
                case RoutineAction.Ambient:
                    var ambient = step.Value.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                    _ = AmbientCommand(ambient[0] == "kapat" ? "kapat" : "ac", ambient[0], ambient.Length > 1 ? ambient[1] : "");
                    break;
                case RoutineAction.Close:
                    _ = CloseAppCommand(step.Value);
                    break;
                case RoutineAction.Open:
                    _ = OpenPath(step.Value);
                    break;
                case RoutineAction.Window:
                    _ = WindowCommand(step.Value);
                    break;
                case RoutineAction.Quiet:
                    _ = QuietControl?.Invoke(TimeSpan.FromMinutes(Math.Clamp(step.Number, 5, 24 * 60)));
                    break;
                case RoutineAction.Pomodoro:
                    said.Add(PomodoroControl?.Invoke(Math.Clamp(step.Number, 1, 8)) ?? "");
                    break;
                case RoutineAction.Workspace:
                    var workspace = await WorkspaceCommandAsync("kur", step.Value, cancellationToken).ConfigureAwait(false);
                    if (workspace.Text.Contains("yok", StringComparison.Ordinal))
                    {
                        said.Add(workspace.Text);
                    }

                    break;
            }
        }

        _ = TakeScript();
        return new QuickReply(string.Join(" ", said), Script: script);
    }
}
