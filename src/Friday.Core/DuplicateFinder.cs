using System.Globalization;
using System.Text.RegularExpressions;

namespace Friday.Core;

/// <summary>İçeriği aynı dosyalar: tutulacak olan, fazlalar ve her birinin boyutu.</summary>
public sealed record DuplicateGroup(string Keep, IReadOnlyList<string> Extras, long Size);

/// <summary>
/// Kopya dosya bulucu: aynı boyuttaki dosyaların içerik özeti karşılaştırılır (ad değil içerik). Her grupta "(1)", "kopya"
/// gibi eki olmayan, yoksa en eski dosya tutulur; fazlalar onayla Geri Dönüşüm Kutusu'na gider (kalıcı silinmez).
/// </summary>
public static partial class DuplicateFinder
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    /// <param name="hash">Dosyanın içerik özeti; yalnızca boyutu başka bir dosyayla aynı olanlar için çağrılır.</param>
    public static IReadOnlyList<DuplicateGroup> Find(IEnumerable<(string Path, long Size, DateTime Modified)> files, Func<string, string?> hash)
    {
        var groups = new List<DuplicateGroup>();
        foreach (var sameSize in files.Where(file => file.Size > 0).GroupBy(file => file.Size).Where(group => group.Count() > 1))
        {
            foreach (var same in sameSize.Select(file => (File: file, Hash: hash(file.Path))).Where(item => item.Hash is not null)
                         .GroupBy(item => item.Hash, StringComparer.Ordinal).Where(group => group.Count() > 1))
            {
                var ordered = same.Select(item => item.File)
                    .OrderBy(file => CopyMark().IsMatch(Path.GetFileNameWithoutExtension(file.Path)) ? 1 : 0)
                    .ThenBy(file => file.Modified).ThenBy(file => file.Path.Length).ToList();
                groups.Add(new DuplicateGroup(ordered[0].Path, [.. ordered.Skip(1).Select(file => file.Path)], sameSize.Key));
            }
        }

        return groups;
    }

    /// <summary>"Aynı içerikte 5 fazla dosya buldum; silinirse 1,2 GB yer açılır."</summary>
    public static string Describe(IReadOnlyList<DuplicateGroup> groups)
    {
        var extras = groups.Sum(group => group.Extras.Count);
        var bytes = groups.Sum(group => group.Size * group.Extras.Count);
        return $"Aynı içerikte {extras} fazla dosya buldum; Geri Dönüşüm Kutusu'na gönderilirse {Size(bytes)} yer açılır";
    }

    public static string Size(long bytes) => bytes >= 1L << 30
        ? (bytes / (double)(1L << 30)).ToString("0.0", Turkish) + " GB"
        : Math.Max(1, bytes / (1L << 20)).ToString(Turkish) + " MB";

    [GeneratedRegex(@"\(\d+\)$|\s-\s(?:kopya|copy)(?:\s\(\d+\))?$|\s(?:kopya|copy)$", RegexOptions.IgnoreCase)]
    private static partial Regex CopyMark();
}
