using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Friday.Core;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

namespace Friday.Infrastructure;

/// <summary>
/// Otomasyon kurallarını izler ve zamanı gelen kuralı <see cref="Due"/> ile bildirir. Yalnızca o türden açık bir kural
/// varken yoklar: saat ve işlemci 5 sn'de, uygulama kapanması, internet ve ekrandaki yazı 10 sn'de, pil 30 sn'de bir.
/// Ekrandaki yazı için öndeki pencerenin görüntüsü bu bilgisayarda Windows OCR ile okunur; görüntü ve metin saklanmaz,
/// bilgisayardan çıkmaz. Durum değişimi kuralları (pil, işlemci, internet, ekran, pencere) yalnızca durum değiştiğinde
/// tetiklenir; Friday açıldığında zaten doğru olan koşul kendiliğinden konuşturmaz.
/// </summary>
public sealed class AutomationEngine : IDisposable
{
    private static readonly TimeSpan Tick = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan CpuSustain = TimeSpan.FromSeconds(30);

    private readonly AutomationBook _book;
    private readonly PrivacyLedger _ledger;
    private readonly AutomationGuard _guard = new();
    private readonly AutomationEdges _edges = new();
    private readonly Dictionary<string, DateTime> _cpuSince = [];
    private readonly Dictionary<string, string> _processOf = new(StringComparer.OrdinalIgnoreCase);
    private Timer? _timer;
    private int _ticking;
    private long _ticks;
    private (ulong Idle, ulong Total)? _lastCpu;
    private OcrEngine? _ocr;
    private bool _ocrTried;
    private bool _screenNoted;
    private string _lastTitle = "";

    public AutomationEngine(AutomationBook book, PrivacyLedger ledger)
    {
        _book = book;
        _ledger = ledger;
    }

    /// <summary>Kuralın eylemi şimdi yapılmalı.</summary>
    public event EventHandler<AutomationRule>? Due;

    /// <summary>Döngü koruması bir kuralı durdurdu; söylenecek açıklama.</summary>
    public event EventHandler<string>? Stopped;

    /// <summary>Kullanıcı bilgisayar başında mı (ekran okuması yalnızca o zaman yapılır).</summary>
    public Func<bool> UserPresent { get; set; } = () => true;

    public void Start()
    {
        _timer ??= new Timer(_ => _ = TickAsync(), null, Tick, Tick);
        // "Bilgisayar açılınca": Friday açılışta ayağa kalkınca bir kez.
        _ = Task.Run(async () =>
        {
            await Task.Delay(TimeSpan.FromSeconds(20)).ConfigureAwait(false);
            foreach (var rule in _book.Active(AutomationTrigger.Time).Where(rule => RoutineSchedule.Parse(rule.Value) is { OnStart: true }))
            {
                TryFire(rule);
            }
        });
    }

    /// <summary>Bir uygulama ya da site öne geldi (etkinlik izleyicisinden).</summary>
    public void AppFocused(string label, string process)
    {
        lock (_processOf)
        {
            _processOf[label] = process;
        }

        foreach (var rule in _book.Active(AutomationTrigger.AppOpened))
        {
            if (ReminderStore.AppMatches(rule.Value, label) || ReminderStore.AppMatches(rule.Value, process))
            {
                TryFire(rule);
            }
        }
    }

    /// <summary>Öndeki pencerenin başlığı (kullanıcı başındayken 15 sn'de bir).</summary>
    public void WindowTitle(string title)
    {
        _lastTitle = title;
        foreach (var rule in _book.Active(AutomationTrigger.WindowTitle))
        {
            if (_edges.Rose(rule.Id, Contains(title, rule.Value)))
            {
                TryFire(rule);
            }
        }
    }

    /// <summary>Söz kuralı: kullanıcının cümlesinde geçen bir kural varsa döndürür ve çalıştı sayar (ya da durdurur).</summary>
    public AutomationRule? Phrase(string phrase)
    {
        var rule = _book.Active(AutomationTrigger.Phrase).FirstOrDefault(rule => string.Equals(rule.Value, phrase, StringComparison.OrdinalIgnoreCase));
        return rule is not null && Allow(rule) ? _book.Find(rule.Id) : null;
    }

    private void TryFire(AutomationRule rule)
    {
        if (Allow(rule) && _book.Find(rule.Id) is { } fired)
        {
            FridayLog.Info($"Otomasyon çalışıyor: {fired.Describe()}");
            Due?.Invoke(this, fired);
        }
    }

    /// <summary>Bekleme süresi ve döngü koruması; çalışacaksa çalıştı olarak işaretler.</summary>
    private bool Allow(AutomationRule rule)
    {
        var now = DateTime.Now;
        switch (_guard.Decide(rule, now))
        {
            case AutomationVerdict.Wait:
                return false;
            case AutomationVerdict.Stop:
                _book.SetEnabled(rule.Id, enabled: false, AutomationGuard.StopReason);
                _ledger.Record(DataFlow.Local, "Otomasyon", $"Döngü koruması durdurdu: {rule.Describe()}");
                FridayLog.Warn($"Otomasyon durduruldu ({AutomationGuard.StopReason}): {rule.Describe()}");
                Stopped?.Invoke(this, $"“{rule.When}” kuralı {AutomationGuard.StopReason}; döngü olmasın diye durdurdum. Otomasyonlar sayfasından yeniden açabilirsin.");
                return false;
            default:
                _book.MarkFired(rule.Id, now);
                _ledger.Record(DataFlow.Local, "Otomasyon", $"Çalıştı: {rule.Describe()}");
                return true;
        }
    }

    private async Task TickAsync()
    {
        if (Interlocked.Exchange(ref _ticking, 1) == 1)
        {
            return;
        }

        try
        {
            var tick = Interlocked.Increment(ref _ticks);
            var rules = _book.Rules.Where(rule => rule.Enabled).ToList();
            if (rules.Count == 0)
            {
                _lastCpu = null;
                return;
            }

            var now = DateTime.Now;
            foreach (var rule in rules.Where(rule => rule.Trigger == AutomationTrigger.Time))
            {
                if (RoutineSchedule.Parse(rule.Value) is { } schedule && schedule.IsDue(now, rule.LastFired))
                {
                    TryFire(rule);
                }
            }

            CheckCpu(rules.Where(rule => rule.Trigger == AutomationTrigger.CpuAbove).ToList(), now);
            if (tick % 2 == 0)
            {
                CheckClosedApps(rules.Where(rule => rule.Trigger == AutomationTrigger.AppClosed).ToList());
                CheckInternet(rules.Where(rule => rule.Trigger is AutomationTrigger.InternetLost or AutomationTrigger.InternetBack).ToList());
                await CheckScreenAsync(rules.Where(rule => rule.Trigger == AutomationTrigger.ScreenText).ToList()).ConfigureAwait(false);
            }

            if (tick % 6 == 0)
            {
                CheckBattery(rules.Where(rule => rule.Trigger == AutomationTrigger.BatteryBelow).ToList());
            }
        }
        catch (Exception exception) when (exception is InvalidOperationException or IOException or UnauthorizedAccessException
                                              or System.ComponentModel.Win32Exception or COMException or ArgumentException)
        {
            FridayLog.Warn($"Otomasyon yoklaması: {exception.Message}");
        }
        finally
        {
            Volatile.Write(ref _ticking, 0);
        }
    }

    private void CheckCpu(List<AutomationRule> rules, DateTime now)
    {
        if (rules.Count == 0)
        {
            _lastCpu = null;
            return;
        }

        var times = SystemProbe.CpuTimes();
        if (_lastCpu is not { } last)
        {
            _lastCpu = times;
            return;
        }

        _lastCpu = times;
        var busy = SystemProbe.CpuBusy(last, times);
        foreach (var rule in rules)
        {
            var limit = int.TryParse(rule.Value, out var value) ? value : 90;
            bool high;
            lock (_cpuSince)
            {
                if (busy >= limit)
                {
                    _cpuSince.TryAdd(rule.Id, now);
                }
                else
                {
                    _cpuSince.Remove(rule.Id);
                }

                high = _cpuSince.TryGetValue(rule.Id, out var since) && now - since >= CpuSustain;
            }

            if (_edges.Rose(rule.Id, high))
            {
                TryFire(rule);
            }
        }
    }

    private void CheckClosedApps(List<AutomationRule> rules)
    {
        if (rules.Count == 0)
        {
            return;
        }

        var running = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                running.Add(process.ProcessName);
            }
        }

        foreach (var rule in rules)
        {
            string? known;
            lock (_processOf)
            {
                known = _processOf.FirstOrDefault(pair => ReminderStore.AppMatches(rule.Value, pair.Key)).Value;
            }

            var open = running.Any(name => ReminderStore.AppMatches(rule.Value, name) || (known is not null && name.Equals(known, StringComparison.OrdinalIgnoreCase)));
            if (_edges.Rose(rule.Id, !open))
            {
                TryFire(rule);
            }
        }
    }

    private void CheckInternet(List<AutomationRule> rules)
    {
        if (rules.Count == 0)
        {
            return;
        }

        var online = Online();
        foreach (var rule in rules)
        {
            if (_edges.Rose(rule.Id, rule.Trigger == AutomationTrigger.InternetLost ? !online : online))
            {
                TryFire(rule);
            }
        }
    }

    /// <summary>
    /// Ağ geçidi olan ve çalışan bir bağlantı var mı; Friday dışarıya tek bir paket göndermez (Windows'un kendi
    /// bağlantı denetimi de varsa ona bakılır).
    /// </summary>
    private static bool Online()
    {
        try
        {
            if (Type.GetTypeFromCLSID(new Guid("DCB00C01-570F-4A9B-8D69-199FDBA5723B")) is { } type
                && Activator.CreateInstance(type) is { } manager)
            {
                try
                {
                    return (bool)type.InvokeMember("IsConnectedToInternet", System.Reflection.BindingFlags.GetProperty, null, manager, null, System.Globalization.CultureInfo.InvariantCulture)!;
                }
                finally
                {
                    Marshal.ReleaseComObject(manager);
                }
            }
        }
        catch (Exception exception) when (exception is COMException or MissingMethodException or System.Reflection.TargetInvocationException or InvalidCastException)
        {
            // Aşağıdaki ağ geçidi bakışı yeter.
        }

        return NetworkInterface.GetAllNetworkInterfaces().Any(network => network.OperationalStatus == OperationalStatus.Up
            && network.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
            && network.GetIPProperties().GatewayAddresses.Any(gateway => !gateway.Address.Equals(System.Net.IPAddress.Any)
                                                                      && !gateway.Address.Equals(System.Net.IPAddress.IPv6Any)));
    }

    private void CheckBattery(List<AutomationRule> rules)
    {
        if (rules.Count == 0 || SystemControl.BatteryLevel() is not { } battery)
        {
            return;
        }

        foreach (var rule in rules)
        {
            var limit = int.TryParse(rule.Value, out var value) ? value : 20;
            if (_edges.Rose(rule.Id, !battery.Charging && battery.Percent < limit))
            {
                TryFire(rule);
            }
        }
    }

    private async Task CheckScreenAsync(List<AutomationRule> rules)
    {
        if (rules.Count == 0 || !UserPresent())
        {
            return;
        }

        if (!_screenNoted)
        {
            _screenNoted = true;
            _ledger.Record(DataFlow.Local, "Otomasyon",
                "Ekranda yazı kuralı için öndeki pencere 10 sn'de bir bu bilgisayarda okunuyor (Windows OCR); görüntü ve metin saklanmıyor");
        }

        var text = _lastTitle + "\n" + (await ReadForegroundAsync().ConfigureAwait(false) ?? "");
        foreach (var rule in rules)
        {
            if (_edges.Rose(rule.Id, Contains(text, rule.Value)))
            {
                TryFire(rule);
            }
        }
    }

    /// <summary>Öndeki pencerenin yazısı (Windows OCR, yerel); OCR yoksa ya da okunamazsa null.</summary>
    private async Task<string?> ReadForegroundAsync()
    {
        if (!_ocrTried)
        {
            _ocrTried = true;
            _ocr = OcrEngine.TryCreateFromLanguage(new Windows.Globalization.Language("tr")) ?? OcrEngine.TryCreateFromUserProfileLanguages();
            if (_ocr is null)
            {
                FridayLog.Warn("Otomasyon: Windows OCR dili bulunamadı; ekranda yazı kuralları yalnızca pencere başlığına bakacak.");
            }
        }

        if (_ocr is not { } engine || Desktop.Foreground() is null)
        {
            return null;
        }

        var shot = ScreenCapture.Capture(wholeScreen: false);
        using var stream = new InMemoryRandomAccessStream();
        await stream.WriteAsync(shot.Jpeg.AsBuffer());
        stream.Seek(0);
        var decoder = await BitmapDecoder.CreateAsync(stream);
        using var bitmap = await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied);
        var result = await engine.RecognizeAsync(bitmap);
        return shot.Title + "\n" + result.Text;
    }

    /// <summary>Büyük-küçük harf ve Türkçe karakter farkı gözetmeden içeriyor mu ("Göktuğ" ↔ "GOKTUG").</summary>
    internal static bool Contains(string text, string words)
    {
        var needle = AutomationBook.Fold(words);
        return needle.Length >= 2 && AutomationBook.Fold(text).Contains(needle, StringComparison.Ordinal);
    }

    public void Dispose()
    {
        _timer?.Dispose();
        _timer = null;
    }
}
