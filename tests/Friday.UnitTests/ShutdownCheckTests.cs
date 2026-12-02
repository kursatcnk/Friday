using Friday.Core;

namespace Friday.UnitTests;

/// <summary>Kapatmadan önce kontrol: kaydedilmemiş belge ve süren indirme.</summary>
public class ShutdownCheckTests
{
    [Theory]
    [InlineData("*notlar.txt - Not Defteri", true)]
    [InlineData("● app.cs - Friday - Visual Studio Code", true)]
    [InlineData("Belge1 - Word", true)]
    [InlineData("Rapor.docx - Word", false)]
    [InlineData("YouTube - Google Chrome", false)]
    public void Unsaved(string title, bool unsaved) => Assert.Equal(unsaved, ShutdownCheck.IsUnsaved(title));

    [Fact]
    public void AsksWithEverythingFound()
    {
        var warning = ShutdownCheck.Warning(["*notlar.txt - Not Defteri", "YouTube - Google Chrome"], [@"Z:\yok\film.mkv.crdownload", @"Z:\yok\a.pdf"], "09:00'de dişçi randevusu");
        Assert.Equal("Kaydedilmemiş görünen bir belge var (notlar.txt), bir indirme sürüyor. Yarın 09:00'de dişçi randevusu. Yine de kapatayım mı?", warning);
    }

    [Fact]
    public void NothingToWorryAbout() => Assert.Null(ShutdownCheck.Warning(["Rapor.docx - Word"], [@"Z:\yok\a.pdf"], "09:00'de dişçi"));
}
