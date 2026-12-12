using System.Security.Cryptography;
using Friday.Core;

namespace Friday.Infrastructure;

/// <summary>
/// Dosya zaman makinesi: seçilen klasörlerdeki dosyalar değiştikçe bir kopyası D: altındaki veri klasörüne sürüm olarak
/// konur ("rapor [2026-12-03 14.05.12].docx"). Kopya, aynı içerik tekrar kaydedildiyse alınmaz; eski sürümler seyreltilir,
/// toplam boyut sınırı aşılınca en eskiler silinir. Asıl dosyaya hiç yazılmaz; geri getirilen sürüm asılın yanına ayrı adla
/// konur. Hiçbir şey bilgisayardan çıkmaz.
/// </summary>
public sealed class FileTimeMachine : IDisposable
{
    private static readonly TimeSpan Settle = TimeSpan.FromSeconds(5);

    private readonly string _store;
    private readonly Func<DateTime> _clock;
    private readonly List<FileSystemWatcher> _watchers = [];
    private readonly Dictionary<string, DateTime> _pending = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _lastHash = new(StringComparer.OrdinalIgnoreCase);
    private readonly Lock _gate = new();
    private Timer? _timer;
    private CancellationTokenSource? _baseline;
    private IReadOnlyList<string> _folders = [];
    private DateTime _lastPrune;

    /// <summary>Ayarlardaki sınırlar (en büyük dosya, toplam yer, saklama süresi, hariç uzantılar).</summary>
    public FileHistoryLimits Limits { get; set; } = FileHistoryLimits.Default;

    public FileTimeMachine(string store, Func<DateTime>? clock = null)
    {
        _store = store;
        _clock = clock ?? (() => DateTime.Now);
    }

    /// <summary>Klasör seçilmediyse izlenenler: Belgeler ve Masaüstü.</summary>
    public static List<string> DefaultFolders() =>
        [Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), Environment.GetFolderPath(Environment.SpecialFolder.Desktop)];

    /// <summary>İzlenen klasörler (yalnızca var olanlar).</summary>
    public IReadOnlyList<string> Folders => _folders;

    public bool IsRunning => _watchers.Count > 0;

    /// <summary>Sürümlerin durduğu klasör.</summary>
    public string Store => _store;

    /// <summary>Açıksa verilen klasörleri izlemeye başlar (ilk açılışta her dosyanın bir ilk kopyası alınır); kapalıysa durur.</summary>
    public void Configure(bool enabled, IEnumerable<string> folders)
    {
        var wanted = enabled
            ? folders.Select(folder => folder.Trim().Trim('"')).Where(folder => folder.Length > 3 && Directory.Exists(folder) && !IsInsideStore(folder) && !ContainsStore(folder))
                .Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase).ToList()
            : [];
        if (wanted.SequenceEqual(_folders, StringComparer.OrdinalIgnoreCase) && (wanted.Count == 0) == !IsRunning)
        {
            return;
        }

        Stop();
        _folders = wanted;
        if (wanted.Count == 0)
        {
            return;
        }

        foreach (var folder in wanted)
        {
            try
            {
                var watcher = new FileSystemWatcher(folder)
                {
                    IncludeSubdirectories = true,
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size,
                    InternalBufferSize = 64 * 1024
                };
                watcher.Changed += (_, args) => Queue(args.FullPath);
                watcher.Created += (_, args) => Queue(args.FullPath);
                watcher.Renamed += (_, args) => Queue(args.FullPath);
                watcher.EnableRaisingEvents = true;
                _watchers.Add(watcher);
            }
            catch (Exception exception) when (exception is IOException or ArgumentException or UnauthorizedAccessException)
            {
                FridayLog.Warn($"Dosya geçmişi klasörü izlenemedi ({folder}): {exception.Message}");
            }
        }

        _timer = new Timer(_ => FridayLog.Guard("Dosya geçmişi", () => Flush()), null, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(2));
        var cancel = _baseline = new CancellationTokenSource();
        _ = Task.Run(() => Baseline(wanted, cancel.Token), cancel.Token);
        FridayLog.Info($"Dosya geçmişi açık: {wanted.Count} klasör");
    }

    private void Stop()
    {
        _baseline?.Cancel();
        _baseline?.Dispose();
        _baseline = null;
        _timer?.Dispose();
        _timer = null;
        foreach (var watcher in _watchers)
        {
            watcher.Dispose();
        }

        _watchers.Clear();
        lock (_gate)
        {
            _pending.Clear();
        }
    }

    private void Queue(string path)
    {
        if (IsInsideStore(path))
        {
            return;
        }

        lock (_gate)
        {
            _pending[path] = _clock();
        }
    }

    /// <summary>Son değişikliğinin üstünden 5 saniye geçmiş dosyaların kopyasını alır.</summary>
    internal void Flush(bool all = false)
    {
        List<string> ready;
        var now = _clock();
        lock (_gate)
        {
            ready = _pending.Where(pair => all || now - pair.Value >= Settle).Select(pair => pair.Key).ToList();
            foreach (var path in ready)
            {
                _pending.Remove(path);
            }
        }

        var kept = false;
        foreach (var path in ready)
        {
            kept |= Keep(path) is not null;
        }

        if (kept && now - _lastPrune > TimeSpan.FromHours(1))
        {
            _lastPrune = now;
            Prune();
        }
    }

    private void Baseline(IReadOnlyList<string> folders, CancellationToken cancellationToken)
    {
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.Hidden | FileAttributes.System };
        var count = 0;
        try
        {
            foreach (var file in folders.SelectMany(folder => Directory.EnumerateFiles(folder, "*", options)))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!HasVersion(file) && Keep(file) is not null)
                {
                    count++;
                }
            }

            Prune();
            if (count > 0)
            {
                FridayLog.Info($"Dosya geçmişi: {count} dosyanın ilk kopyası alındı");
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            FridayLog.Warn($"Dosya geçmişi taraması yarıda kaldı: {exception.Message}");
        }
    }

    private bool HasVersion(string file) =>
        VersionFolder(file) is { } folder && Directory.Exists(folder)
        && Directory.EnumerateFiles(folder).Any(path => FileHistory.ParseVersion(Path.GetFileName(path)) is { } parsed
                                                         && string.Equals(parsed.Original, Path.GetFileName(file), StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Dosyanın şimdiki hâlinin sürümünü alır; atlanacak bir dosyaysa, okunamıyorsa ya da içerik son sürümle aynıysa
    /// null. Alınan sürümün yolunu döndürür.
    /// </summary>
    internal string? Keep(string path, DateTime? at = null)
    {
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists || IsInsideStore(path) || (info.Attributes & (FileAttributes.Hidden | FileAttributes.System | FileAttributes.Temporary)) != 0
                || !FileHistory.ShouldKeep(RelativeToWatched(info.FullName), info.Length, Limits) || VersionFolder(path) is not { } folder)
            {
                return null;
            }

            using var source = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var hash = Convert.ToHexString(SHA256.HashData(source));
            var versions = Versions(path);
            string? last;
            lock (_gate)
            {
                if (!_lastHash.TryGetValue(path, out last) && versions.Count > 0)
                {
                    last = HashOf(versions[0].Path);
                }
            }

            if (last == hash)
            {
                lock (_gate)
                {
                    _lastHash[path] = hash;
                }

                return null;
            }

            Directory.CreateDirectory(folder);
            var when = at ?? _clock();
            var target = Path.Combine(folder, FileHistory.VersionName(info.Name, when));
            if (File.Exists(target))
            {
                return null;
            }

            var temporary = target + ".kopyalaniyor";
            source.Position = 0;
            using (var copy = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                source.CopyTo(copy);
            }

            File.Move(temporary, target);
            File.SetLastWriteTime(target, info.LastWriteTime);
            lock (_gate)
            {
                _lastHash[path] = hash;
            }

            foreach (var old in FileHistory.Thin(Versions(path), when, Limits.KeepDays))
            {
                File.Delete(old.Path);
            }

            return target;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            // Kilitli ya da o an yazılan dosya: bir sonraki değişiklikte yeniden denenir.
            return null;
        }
    }

    private static string? HashOf(string path)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            return Convert.ToHexString(SHA256.HashData(stream));
        }
        catch (IOException)
        {
            return null;
        }
    }

    /// <summary>Bir dosyanın sürümleri, en yeniden eskiye.</summary>
    public IReadOnlyList<FileVersion> Versions(string original)
    {
        if (VersionFolder(original) is not { } folder || !Directory.Exists(folder))
        {
            return [];
        }

        var name = Path.GetFileName(original);
        return Directory.EnumerateFiles(folder)
            .Select(path => (path, parsed: FileHistory.ParseVersion(Path.GetFileName(path))))
            .Where(item => item.parsed is { } parsed && string.Equals(parsed.Original, name, StringComparison.OrdinalIgnoreCase))
            .Select(item => new FileVersion(item.path, original, item.parsed!.Value.At, new FileInfo(item.path).Length))
            .OrderByDescending(version => version.At)
            .ToList();
    }

    /// <summary>Adı söylenen dosyanın saklanan kopyaları olan asıl yolları; en son değişen önce.</summary>
    public IReadOnlyList<string> Find(string name)
    {
        if (!Directory.Exists(_store))
        {
            return [];
        }

        return Directory.EnumerateFiles(_store, "*", SearchOption.AllDirectories)
            .Select(path => (path, parsed: FileHistory.ParseVersion(Path.GetFileName(path))))
            .Where(item => item.parsed is { } parsed && FileHistory.NameMatches(parsed.Original, name))
            .GroupBy(item => Path.Combine(OriginalFolder(Path.GetDirectoryName(item.path)!) ?? "", item.parsed!.Value.Original), StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Key.Length > 3)
            .OrderByDescending(group => ExactName(group.Key, name))
            .ThenByDescending(group => group.Max(item => item.parsed!.Value.At))
            .Select(group => group.Key)
            .ToList();
    }

    private static bool ExactName(string path, string name) =>
        string.Equals(Path.GetFileNameWithoutExtension(path), name, StringComparison.OrdinalIgnoreCase)
        || string.Equals(Path.GetFileName(path), name, StringComparison.OrdinalIgnoreCase);

    /// <summary>Sürümü asıl dosyanın yanına "rapor (2 Aralık 18.40 hali).docx" adıyla kopyalar; asıl dosyaya dokunmaz.</summary>
    public string Restore(FileVersion version)
    {
        var folder = Path.GetDirectoryName(version.Original) is { Length: > 0 } parent && Directory.Exists(parent)
            ? parent
            : Path.Combine(_store, "Geri getirilenler");
        Directory.CreateDirectory(folder);
        var name = FileHistory.RestoredName(Path.GetFileName(version.Original), version.At);
        var target = Path.Combine(folder, name);
        for (var index = 2; File.Exists(target); index++)
        {
            target = Path.Combine(folder, $"{Path.GetFileNameWithoutExtension(name)} {index}{Path.GetExtension(name)}");
        }

        File.Copy(version.Path, target);
        return target;
    }

    /// <summary>Saklanan dosya sayısı, sürüm sayısı ve toplam boyut.</summary>
    public (int Files, int Versions, long Bytes) Totals()
    {
        if (!Directory.Exists(_store))
        {
            return (0, 0, 0);
        }

        var versions = Directory.EnumerateFiles(_store, "*", SearchOption.AllDirectories)
            .Select(path => (path, parsed: FileHistory.ParseVersion(Path.GetFileName(path))))
            .Where(item => item.parsed is not null)
            .ToList();
        var files = versions.Select(item => Path.Combine(Path.GetDirectoryName(item.path)!, item.parsed!.Value.Original)).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        return (files, versions.Count, versions.Sum(item => new FileInfo(item.path).Length));
    }

    /// <summary>Toplam boyut sınırı aşıldıysa en eski sürümleri siler (her dosyanın en yeni sürümü kalır).</summary>
    internal void Prune(long? limit = null)
    {
        var cap = limit ?? Limits.MaxTotalBytes;
        if (!Directory.Exists(_store))
        {
            return;
        }

        var all = Directory.EnumerateFiles(_store, "*", SearchOption.AllDirectories)
            .Select(path => (path, parsed: FileHistory.ParseVersion(Path.GetFileName(path)), size: new FileInfo(path).Length))
            .Where(item => item.parsed is not null)
            .ToList();
        var total = all.Sum(item => item.size);
        if (total <= cap)
        {
            return;
        }

        var newest = all.GroupBy(item => Path.Combine(Path.GetDirectoryName(item.path)!, item.parsed!.Value.Original), StringComparer.OrdinalIgnoreCase)
            .Select(group => group.MaxBy(item => item.parsed!.Value.At).path)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var item in all.Where(item => !newest.Contains(item.path)).OrderBy(item => item.parsed!.Value.At))
        {
            if (total <= cap)
            {
                break;
            }

            try
            {
                File.Delete(item.path);
                total -= item.size;
            }
            catch (IOException)
            {
            }
        }
    }

    /// <summary>"E:\Belgeler\Ödev" → "&lt;depo&gt;\E\Belgeler\Ödev": sürümler asıl klasörün aynısı bir yerde durur.</summary>
    internal string? VersionFolder(string file)
    {
        var full = Path.GetFullPath(file);
        var root = Path.GetPathRoot(full);
        if (root is not { Length: 3 } || root[1] != ':')
        {
            return null;
        }

        var relative = Path.GetDirectoryName(full)![root.Length..];
        return Path.Combine(_store, root[..1].ToUpperInvariant(), relative);
    }

    private string? OriginalFolder(string versionFolder)
    {
        var relative = Path.GetRelativePath(_store, versionFolder);
        return relative.Length >= 1 && char.IsLetter(relative[0]) && (relative.Length == 1 || relative[1] == Path.DirectorySeparatorChar)
            ? relative[..1] + @":\" + (relative.Length > 2 ? relative[2..] : "")
            : null;
    }

    private bool IsInsideStore(string path) =>
        Path.GetFullPath(path).StartsWith(Path.GetFullPath(_store).TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)
        || string.Equals(Path.GetFullPath(path).TrimEnd('\\'), Path.GetFullPath(_store).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Atlanacak klasör kuralları (bin, node_modules, .git…) yalnızca izlenen klasörün içinde uygulanır: izlenen klasörün
    /// kendisi bir "bin" altında olabilir.
    /// </summary>
    private string RelativeToWatched(string path)
    {
        var root = _folders.FirstOrDefault(folder => path.StartsWith(folder.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase));
        return root is null ? Path.GetFileName(path) : Path.GetRelativePath(root, path);
    }

    /// <summary>Klasör sürüm deposunu içine alıyorsa izlenmez (kendi kopyalarını kopyalamasın).</summary>
    private bool ContainsStore(string folder) =>
        Path.GetFullPath(_store).StartsWith(Path.GetFullPath(folder).TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);

    public void Dispose() => Stop();
}
