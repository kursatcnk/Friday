using System.Globalization;

namespace Friday.Core;

/// <summary>Taranan bir dosya: yolu, boyutu, son değişme zamanı ve hangi kullanıcı klasöründe olduğu ("İndirilenler").</summary>
public sealed record ScannedFile(string Path, long Size, DateTime Modified, string Folder);

/// <summary>
/// Disk analizinin yardımcıları: İndirilenler'de bir aydan eski kurulum ve arşiv dosyaları ve boyutların okunuşu.
/// Yalnızca rapor içindir; hiçbir şey silinmez.
/// </summary>
public static class SpaceReport
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    private static readonly HashSet<string> Leftovers = new(StringComparer.OrdinalIgnoreCase)
    {
        ".exe", ".msi", ".msix", ".appx", ".zip", ".rar", ".7z", ".iso", ".tar", ".gz"
    };

    /// <summary>İndirilenler'de 30 günden eski kurulum ve arşiv dosyaları: çoğu kurulduktan sonra unutulur.</summary>
    public static IReadOnlyList<ScannedFile> OldDownloads(IEnumerable<ScannedFile> files, DateTime now) =>
        [.. files.Where(file => file.Folder == "İndirilenler" && Leftovers.Contains(System.IO.Path.GetExtension(file.Path)) && now - file.Modified > TimeSpan.FromDays(30))
            .OrderByDescending(file => file.Size)];

    /// <summary>4 400 000 000 → "4,1 GB"; 350 000 000 → "334 MB".</summary>
    public static string Bytes(long size) => size >= 1024L * 1024 * 1024
        ? (size / (1024.0 * 1024 * 1024)).ToString(size >= 10L * 1024 * 1024 * 1024 ? "0" : "0.0", Turkish) + " GB"
        : Math.Max(1, size / (1024 * 1024)).ToString(Turkish) + " MB";
}
