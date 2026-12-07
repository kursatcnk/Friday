namespace Friday.Core;

/// <summary>
/// "Son ekran görüntüsünü göster": Friday'in aldıkları (veri klasöründe captures) ve Windows'un kaydettikleri (Win+PrtSc,
/// Ekran Alıntısı Aracı; Resimler\Screenshots) arasında en yenisi.
/// </summary>
public static class ScreenshotFiles
{
    private static readonly string[] Extensions = [".png", ".jpg", ".jpeg"];

    public static FileInfo? Newest(IEnumerable<string> folders) => folders
        .Where(folder => folder.Length > 0 && Directory.Exists(folder))
        .SelectMany(folder => new DirectoryInfo(folder).EnumerateFiles())
        .Where(file => Extensions.Contains(file.Extension, StringComparer.OrdinalIgnoreCase))
        .MaxBy(file => file.LastWriteTimeUtc);
}
