using Friday.Core;

namespace Friday.UnitTests;

/// <summary>Kopya dosya bulucu: içerikten gruplama, tutulacak dosyanın seçimi, geri dönüşüm elle denendi (testte kullanıcının Geri Dönüşüm Kutusu'na dosya bırakmasın).</summary>
public class DuplicateFinderTests
{
    [Fact]
    public void KeepsTheOriginal()
    {
        var groups = DuplicateFinder.Find([
            (@"Z:\yok\rapor (1).pdf", 1000, new DateTime(2026, 11, 2)),
            (@"Z:\yok\rapor.pdf", 1000, new DateTime(2026, 11, 3)),
            (@"Z:\yok\baska.pdf", 1000, new DateTime(2026, 11, 1)),
            (@"Z:\yok\tek.pdf", 500, new DateTime(2026, 11, 1))
        ], path => path.Contains("rapor", StringComparison.Ordinal) ? "A" : "B");
        var group = Assert.Single(groups);
        Assert.Equal(@"Z:\yok\rapor.pdf", group.Keep);
        Assert.Equal([@"Z:\yok\rapor (1).pdf"], group.Extras);
    }

    [Theory]
    [InlineData("kopya dosyaları bul", "")]
    [InlineData("indirilenlerdeki aynı dosyaları temizle", "indirilenler")]
    [InlineData("masaüstünde çift dosya var mı", "masaustu")]
    public void QuickPath(string sentence, string place)
    {
        var command = QuickIntents.Match(sentence);
        Assert.Equal("kopyalar", command?.Tool);
        Assert.Equal(place, command!.Arguments.GetValueOrDefault("yer") ?? "");
    }
}
