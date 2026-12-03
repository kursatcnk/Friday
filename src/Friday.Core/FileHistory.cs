using System.Globalization;
using System.Text.RegularExpressions;

namespace Friday.Core;

/// <summary>Bir dosyanın saklanan bir sürümü: sürüm dosyasının yeri, asıl dosyanın adı ve kaydedildiği an.</summary>
public sealed record FileVersion(string Path, string Original, DateTime At, long Size);

/// <summary>Zaman makinesinin ayarlardan gelen sınırları: en büyük dosya, toplam yer, saklama süresi, hariç uzantılar.</summary>
public sealed record FileHistoryLimits(long MaxFileBytes, long MaxTotalBytes, int KeepDays, IReadOnlyList<string> Excluded)
{
    public static FileHistoryLimits Default { get; } = new(FileHistory.MaxFileBytes, FileHistory.MaxTotalBytes, FileHistory.KeepDays, []);

    /// <summary>Ayarlardaki değerler makul aralığa çekilir (elle bozulmuş ayar dosyası diski doldurmasın).</summary>
    public static FileHistoryLimits From(FridaySettings settings) => new(
        Math.Clamp(settings.FileHistoryMaxFileMb, 1, 4096) * (1L << 20),
        Math.Clamp(settings.FileHistoryMaxTotalGb, 1, 500) * (1L << 30),
        Math.Clamp(settings.FileHistoryKeepDays, 7, 3650),
        FileHistory.ParseExtensions(settings.FileHistoryExcluded));
}

/// <summary>
/// Dosya zaman makinesi kuralları: hangi dosyalar saklanır, sürüm dosyasının adı, eski sürümlerin seyreltilmesi ve
/// "dünkü hali", "bu sabahki hali", "2 saat önceki hali" gibi sözlerin hangi sürüme denk geldiği.
/// </summary>
public static partial class FileHistory
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>Bundan büyük dosyalar saklanmaz (video, disk görüntüsü).</summary>
    public const long MaxFileBytes = 200L << 20;

    /// <summary>Sürümlerin toplam üst sınırı; aşılınca en eski sürümler silinir.</summary>
    public const long MaxTotalBytes = 10L << 30;

    /// <summary>Varsayılan saklama süresi (gün); daha eski sürümler silinir.</summary>
    public const int KeepDays = 180;

    /// <summary>"psd, .zip; MP3" → [".psd", ".zip", ".mp3"].</summary>
    public static IReadOnlyList<string> ParseExtensions(string text) =>
    [
        .. text.Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(item => "." + item.TrimStart('.', '*').ToLowerInvariant())
            .Where(item => item.Length > 1)
            .Distinct()
    ];

    private static readonly string[] SkippedExtensions =
    [
        ".tmp", ".temp", ".crdownload", ".part", ".partial", ".download", ".lnk", ".lock", ".swp", ".swo", ".bak", ".log",
        ".ldb", ".db-journal", ".db-wal", ".db-shm", ".pyc", ".obj", ".pdb", ".dll", ".exe", ".iso", ".mp4", ".mkv", ".avi",
    ];

    private static readonly string[] SkippedFolders =
    [
        ".git", ".vs", ".idea", "node_modules", "bin", "obj", "__pycache__", ".venv", "venv", "$recycle.bin", ".cache",
    ];

    /// <summary>Saklanmaya değer mi: geçici, kilit ve derleme dosyaları, gizli klasörler ve çok büyük dosyalar atlanır.</summary>
    public static bool ShouldKeep(string path, long size, FileHistoryLimits? limits = null)
    {
        var rules = limits ?? FileHistoryLimits.Default;
        var name = System.IO.Path.GetFileName(path);
        if (name.Length == 0 || size <= 0 || size > rules.MaxFileBytes || name.StartsWith("~$", StringComparison.Ordinal)
            || name.StartsWith(".~", StringComparison.Ordinal) || name.StartsWith('~') || name.EndsWith('~')
            || name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase) || name.Equals("thumbs.db", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var extension = System.IO.Path.GetExtension(name).ToLowerInvariant();
        if (SkippedExtensions.Contains(extension) || rules.Excluded.Contains(extension))
        {
            return false;
        }

        var parts = path.Split(['\\', '/'], StringSplitOptions.RemoveEmptyEntries);
        return !parts.Take(parts.Length - 1).Any(part => SkippedFolders.Contains(part.ToLowerInvariant()));
    }

    /// <summary>"rapor.docx" → "rapor [2026-12-03 14.05.12].docx": uzantı korunur, sürüm çift tıklayınca açılır.</summary>
    public static string VersionName(string fileName, DateTime at)
    {
        var extension = System.IO.Path.GetExtension(fileName);
        var stem = fileName[..^extension.Length];
        return $"{stem} [{at.ToString("yyyy-MM-dd HH.mm.ss", CultureInfo.InvariantCulture)}]{extension}";
    }

    /// <summary>Sürüm dosyasının adından asıl adı ve zamanı çıkarır; sürüm dosyası değilse null.</summary>
    public static (string Original, DateTime At)? ParseVersion(string versionName)
    {
        var match = VersionPattern().Match(versionName);
        return match.Success && DateTime.TryParseExact(match.Groups["t"].Value, "yyyy-MM-dd HH.mm.ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var at)
            ? (match.Groups["s"].Value + match.Groups["e"].Value, at)
            : null;
    }

    /// <summary>
    /// Seyreltme: son 24 saatte 10 dakikada bir, son 7 günde saatte bir, son 30 günde günde bir, daha eskide haftada bir
    /// sürüm kalır; saklama süresinden (varsayılan 180 gün) eskiler silinir. En yeni sürüm her zaman kalır. Silinecek sürümleri döndürür.
    /// </summary>
    public static IReadOnlyList<FileVersion> Thin(IEnumerable<FileVersion> versions, DateTime now, int keepDays = KeepDays)
    {
        var ordered = versions.OrderByDescending(version => version.At).ToList();
        var remove = new List<FileVersion>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var index = 0; index < ordered.Count; index++)
        {
            var version = ordered[index];
            if (index == 0)
            {
                seen.Add(Bucket(version.At, now));
                continue;
            }

            var age = now - version.At;
            if (age > TimeSpan.FromDays(keepDays) || !seen.Add(Bucket(version.At, now)))
            {
                remove.Add(version);
            }
        }

        return remove;
    }

    private static string Bucket(DateTime at, DateTime now)
    {
        var age = now - at;
        return age < TimeSpan.FromDays(1) ? "m" + at.ToString("yyyyMMddHH", CultureInfo.InvariantCulture) + (at.Minute / 10)
            : age < TimeSpan.FromDays(7) ? "h" + at.ToString("yyyyMMddHH", CultureInfo.InvariantCulture)
            : age < TimeSpan.FromDays(30) ? "d" + at.ToString("yyyyMMdd", CultureInfo.InvariantCulture)
            : "w" + ISOWeek.GetYear(at) + "-" + ISOWeek.GetWeekOfYear(at);
    }

    /// <summary>
    /// Söylenen zamanın sınırı: o andan önce kaydedilmiş en yeni sürüm istenir. "dünkü" → bugünün başı, "bu sabahki" →
    /// bugün 12.00, "dün akşamki" → bugünün başı, "geçen haftaki" → 7 gün önce, "2 saat önceki" → 2 saat önce,
    /// "pazartesiki" → o günün sonu. "önceki", "eski", "son" gibi zamansız sözler için null (bir önceki sürüm).
    /// </summary>
    public static DateTime? Cutoff(string phrase, DateTime now)
    {
        var said = phrase.Trim().ToLower(Turkish);
        if (said.Length == 0)
        {
            return null;
        }

        if (AgoPattern().Match(said) is { Success: true } ago
            && (ago.Groups["n"].Value == "yarım" ? 0.5 : QuickIntents.ParseAmount(ago.Groups["n"].Value)) is { } amount)
        {
            var unit = ago.Groups["u"].Value;
            return unit.StartsWith("dakika", StringComparison.Ordinal) ? now.AddMinutes(-amount)
                : unit.StartsWith("saat", StringComparison.Ordinal) ? now.AddHours(-amount)
                : unit.StartsWith("gün", StringComparison.Ordinal) ? now.Date.AddDays(1 - amount)
                : now.Date.AddDays(1 - (7 * amount));
        }

        if (said.Contains("geçen hafta", StringComparison.Ordinal))
        {
            return now.Date.AddDays(-6);
        }

        if (said.Contains("evvelsi", StringComparison.Ordinal) || said.Contains("önceki gün", StringComparison.Ordinal))
        {
            return now.Date.AddDays(-1);
        }

        if (said.Contains("dün", StringComparison.Ordinal))
        {
            return said.Contains("sabah", StringComparison.Ordinal) ? now.Date.AddDays(-1).AddHours(12)
                : said.Contains("öğle", StringComparison.Ordinal) ? now.Date.AddDays(-1).AddHours(15)
                : now.Date;
        }

        if (said.Contains("sabah", StringComparison.Ordinal))
        {
            return now.Date.AddHours(12);
        }

        if (said.Contains("öğle", StringComparison.Ordinal))
        {
            return now.Date.AddHours(15);
        }

        foreach (var (name, day) in Weekdays)
        {
            if (said.StartsWith(name, StringComparison.Ordinal))
            {
                var back = ((int)now.DayOfWeek - (int)day + 7) % 7;
                return now.Date.AddDays(-(back == 0 ? 7 : back) + 1);
            }
        }

        return null;
    }

    private static readonly (string Name, DayOfWeek Day)[] Weekdays =
    [
        ("pazartesi", DayOfWeek.Monday), ("salı", DayOfWeek.Tuesday), ("çarşamba", DayOfWeek.Wednesday), ("perşembe", DayOfWeek.Thursday),
        ("cuma", DayOfWeek.Friday), ("cumartesi", DayOfWeek.Saturday), ("pazar", DayOfWeek.Sunday)
    ];

    /// <summary>
    /// İstenen sürüm: sınır verildiyse ondan önceki en yeni sürüm; verilmediyse bugünkü dosyadan farklı en yeni sürüm
    /// (en yeni sürüm şimdiki dosyanın aynısı olabilir). Bulunamazsa null.
    /// </summary>
    public static FileVersion? Pick(IEnumerable<FileVersion> versions, DateTime? cutoff, DateTime currentWrite)
    {
        var ordered = versions.OrderByDescending(version => version.At).ToList();
        return cutoff is { } limit
            ? ordered.FirstOrDefault(version => version.At < limit)
            : ordered.FirstOrDefault(version => version.At < currentWrite.AddSeconds(-2)) ?? (ordered.Count > 1 ? ordered[1] : null);
    }

    /// <summary>"raporun" → "rapor", "ödevin" → "ödev", "proje.docx'in" → "proje.docx", "sunumumun" → "sunumum".</summary>
    public static string StripGenitive(string word)
    {
        var clean = word.Trim().Trim('"', '\'', '“', '”');
        if (clean.Contains('\'', StringComparison.Ordinal) || clean.Contains('’', StringComparison.Ordinal))
        {
            return clean.Split('\'', '’')[0];
        }

        foreach (var suffix in (string[])["nın", "nin", "nun", "nün", "ın", "in", "un", "ün"])
        {
            if (clean.Length > suffix.Length + 2 && clean.EndsWith(suffix, StringComparison.Ordinal))
            {
                return clean[..^suffix.Length];
            }
        }

        return clean;
    }

    /// <summary>Asıl dosya adı aranan sözle eşleşiyor mu (Türkçe harf ve büyük/küçük farkı gözetmeden, uzantısız da)?</summary>
    public static bool NameMatches(string fileName, string wanted)
    {
        var name = wanted.Trim();
        if (name.Length < 2)
        {
            return false;
        }

        var stem = System.IO.Path.GetFileNameWithoutExtension(fileName);
        var options = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;
        return Turkish.CompareInfo.Compare(fileName, name, options) == 0
               || Turkish.CompareInfo.Compare(stem, name, options) == 0
               || Turkish.CompareInfo.IsPrefix(stem, name, options)
               || Turkish.CompareInfo.IndexOf(stem, name, options) >= 0;
    }

    /// <summary>Geri getirilen sürümün asıl dosyanın yanına konacak adı: "rapor (2 Aralık 18.40 hali).docx".</summary>
    public static string RestoredName(string original, DateTime at)
    {
        var extension = System.IO.Path.GetExtension(original);
        var stem = original[..^extension.Length];
        return $"{stem} ({at.ToString("d MMMM HH.mm", Turkish)} hali){extension}";
    }

    /// <summary>Boyut: "840 KB", "12,4 MB", "1,2 GB".</summary>
    public static string Size(long bytes) =>
        bytes >= 1L << 30 ? (bytes / (double)(1L << 30)).ToString("0.0", Turkish) + " GB"
        : bytes >= 1L << 20 ? (bytes / (double)(1L << 20)).ToString("0.0", Turkish) + " MB"
        : Math.Max(1, bytes / 1024).ToString(Turkish) + " KB";

    [GeneratedRegex(@"^(?<s>.*) \[(?<t>\d{4}-\d{2}-\d{2} \d{2}\.\d{2}\.\d{2})\](?<e>\.[^.\\/]+)?$")]
    private static partial Regex VersionPattern();

    [GeneratedRegex(@"(?<n>\d+|bir|iki|üç|dört|beş|altı|yedi|sekiz|dokuz|on|yarım) (?<u>dakika|saat|gün|hafta)")]
    private static partial Regex AgoPattern();
}
