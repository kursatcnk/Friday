using Friday.Core;

namespace Friday.UnitTests;

/// <summary>Sistem sağlığı bekçisi: yalnızca süren sorunlarda ve seyrek konuşur.</summary>
public class HealthWatchTests
{
    private static readonly DateTime Now = new(2026, 12, 2, 15, 0, 0);
    private static readonly (string, double, double, bool)[] RoomyDisk = [(@"C:\", 120, 0.4, true)];

    [Fact]
    public void SustainedMemoryPressure()
    {
        var watch = new HealthWatch();
        var busy = new HealthSample(93, "Chrome", 3_300_000_000L, RoomyDisk);
        Assert.Null(watch.Check(busy, Now));
        Assert.Null(watch.Check(busy, Now.AddMinutes(1)));
        var issue = watch.Check(busy, Now.AddMinutes(2));
        Assert.Equal("Chrome", issue?.CloseApp);
        Assert.Contains("3,1 GB", issue!.Speech, StringComparison.Ordinal);
        // 6 saat içinde tekrar söylenmez.
        for (var minute = 3; minute < 10; minute++)
        {
            Assert.Null(watch.Check(busy, Now.AddMinutes(minute)));
        }
    }

    [Fact]
    public void ShortSpikeIsIgnored()
    {
        var watch = new HealthWatch();
        Assert.Null(watch.Check(new HealthSample(95, "Chrome", 3_000_000_000L, RoomyDisk), Now));
        Assert.Null(watch.Check(new HealthSample(60, null, 0, RoomyDisk), Now.AddMinutes(1)));
        Assert.Null(watch.Check(new HealthSample(95, "Chrome", 3_000_000_000L, RoomyDisk), Now.AddMinutes(2)));
    }

    [Fact]
    public void SystemDriveAlmostFull()
    {
        var issue = new HealthWatch().Check(new HealthSample(40, null, 0, [(@"C:\", 3.6, 0.015, true), (@"D:\", 2, 0.01, false)]), Now);
        Assert.Equal("disk", issue?.Kind);
        Assert.StartsWith(@"C: sürücüsünde 3,6 GB", issue!.Speech, StringComparison.Ordinal);
    }
}
