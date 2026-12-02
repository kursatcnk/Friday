using System.Globalization;

namespace Friday.Core;

/// <summary>Bir anlık ölçüm: bellek doluluğu (%), en çok bellek kullanan uygulama ve sabit diskler.</summary>
public sealed record HealthSample(int MemoryLoad, string? TopApp, long TopAppBytes, IReadOnlyList<(string Drive, double FreeGigabytes, double FreeShare, bool System)> Drives);

/// <summary>Söylenecek uyarı ve "evet" denirse yapılacak iş (uygulamayı kapatma ya da disk analizi).</summary>
public sealed record HealthIssue(string Kind, string Speech, string? CloseApp);

/// <summary>
/// Sistem sağlığı bekçisi: sorun çıkmadan önce, yalnızca bilgisayar gerçekten zorlanırken söyler. Bellek en az üç ölçüm
/// boyunca %90'ın üstündeyse ve tek bir uygulama 1,5 GB'tan fazla kullanıyorsa onu kapatmayı; sistem sürücüsünde 5 GB'tan
/// ya da %5'ten az yer kaldıysa disk analizi önerir. Aynı tür uyarı en fazla 6 saatte bir gelir. İşlemci anlık
/// sıçradığı için uyarı sebebi sayılmaz.
/// </summary>
public sealed class HealthWatch
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");
    private static readonly TimeSpan Cooldown = TimeSpan.FromHours(6);
    private readonly Dictionary<string, DateTime> _said = new(StringComparer.Ordinal);
    private int _highMemory;

    public HealthIssue? Check(HealthSample sample, DateTime now)
    {
        _highMemory = sample.MemoryLoad >= 90 ? _highMemory + 1 : 0;
        if (_highMemory >= 3 && sample is { TopApp: { Length: > 0 } app, TopAppBytes: >= 1_500_000_000L } && Allowed("bellek", now))
        {
            _highMemory = 0;
            var size = (sample.TopAppBytes / 1024.0 / 1024 / 1024).ToString("0.0", Turkish);
            return new HealthIssue("bellek",
                $"Bellek yüzde {sample.MemoryLoad} dolu, bilgisayar yavaşlayabilir. En çok {app} kullanıyor ({size} GB). Kapatayım mı? Kaydedilmemiş bir şey varsa önce kendisi sorar.",
                app);
        }

        if (sample.Drives.FirstOrDefault(drive => drive.System && (drive.FreeGigabytes < 5 || drive.FreeShare < 0.05)) is { Drive.Length: > 0 } full
            && Allowed("disk", now))
        {
            return new HealthIssue("disk",
                $"{full.Drive.TrimEnd('\\')} sürücüsünde {full.FreeGigabytes.ToString("0.#", Turkish)} GB yer kaldı. Neler yer kaplıyor bakayım mı?", null);
        }

        return null;
    }

    private bool Allowed(string kind, DateTime now)
    {
        if (_said.TryGetValue(kind, out var last) && now - last < Cooldown)
        {
            return false;
        }

        _said[kind] = now;
        return true;
    }
}
