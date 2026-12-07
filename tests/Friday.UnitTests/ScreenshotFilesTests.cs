using Friday.Core;

namespace Friday.UnitTests;

/// <summary>"Son ekran görüntüsünü göster": Friday'in ve Windows'un klasörleri arasında en yeni resim.</summary>
public sealed class ScreenshotFilesTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [Fact]
    public void PicksTheNewestImageAcrossFolders()
    {
        var friday = Directory.CreateDirectory(Path.Combine(_temp.Path, "captures")).FullName;
        var windows = Directory.CreateDirectory(Path.Combine(_temp.Path, "Screenshots")).FullName;
        var now = DateTime.Now;
        Touch(Path.Combine(friday, "ekran-1.png"), now.AddHours(-2));
        Touch(Path.Combine(windows, "Ekran görüntüsü 2.png"), now.AddMinutes(-5));
        Touch(Path.Combine(windows, "not.txt"), now);

        Assert.Equal("Ekran görüntüsü 2.png", ScreenshotFiles.Newest([friday, windows, Path.Combine(_temp.Path, "yok"), ""])?.Name);
        Assert.Null(ScreenshotFiles.Newest([Path.Combine(_temp.Path, "yok")]));
    }

    private static void Touch(string file, DateTime when)
    {
        File.WriteAllBytes(file, [1]);
        File.SetLastWriteTime(file, when);
    }
}
