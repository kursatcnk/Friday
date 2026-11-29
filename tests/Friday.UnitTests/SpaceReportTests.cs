using Friday.Core;

namespace Friday.UnitTests;

/// <summary>"Diskte yer aç" raporu ve "masaüstümü düzenle".</summary>
public class SpaceReportTests
{
    private const long Mb = 1024L * 1024;
    private static readonly DateTime Now = new(2026, 11, 29, 12, 0, 0);

    private static readonly ScannedFile[] Files =
    [
        new(@"C:\u\Downloads\setup-old.exe", 900 * Mb, Now.AddDays(-60), "İndirilenler"),
        new(@"C:\u\Downloads\drivers.zip", 1500 * Mb, Now.AddDays(-45), "İndirilenler"),
        new(@"C:\u\Downloads\new-setup.exe", 300 * Mb, Now.AddDays(-2), "İndirilenler"),
        new(@"C:\u\Videos\tatil.mp4", 4400 * Mb, Now.AddDays(-200), "Videolar"),
        new(@"C:\u\Documents\rapor.pdf", 2 * Mb, Now.AddDays(-3), "Belgeler"),
    ];

    [Fact]
    public void FindsForgottenInstallersAndArchivesInDownloads()
    {
        var old = SpaceReport.OldDownloads(Files, Now);
        Assert.Equal(["drivers.zip", "setup-old.exe"], old.Select(file => Path.GetFileName(file.Path)));
    }

    [Theory]
    [InlineData(350 * Mb, "350 MB")]
    [InlineData(1536 * Mb, "1,5 GB")]
    [InlineData(20L * 1024 * Mb, "20 GB")]
    public void FormatsSizes(long size, string spoken) => Assert.Equal(spoken, SpaceReport.Bytes(size));

    [Theory]
    [InlineData("diskte yer aç")]
    [InlineData("en büyük dosyalarım neler")]
    [InlineData("disk doldu")]
    public void AsksForTheSpaceReport(string sentence) => Assert.Equal("disk_analizi", QuickIntents.Match(sentence)?.Tool);

    [Fact]
    public void TidiesTheDesktopLikeDownloads()
    {
        var command = QuickIntents.Match("masaüstümü düzenle");
        Assert.Equal("indirilenler", command?.Tool);
        Assert.Equal("masaustu", command!.Arguments["klasor"]);
    }
}
