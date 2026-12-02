using Friday.Core;

namespace Friday.Infrastructure;

/// <summary>
/// İndirilenler klasörünü izler: biten bir PDF ya da Word belgesi yerelde okunur, fatura, bilet ya da teslim tarihi
/// bulunursa öneri olarak bildirilir (bkz. DownloadInsight). Yarım indirmeler ve klasörün alt dizinleri izlenmez; metin
/// bilgisayardan çıkmaz.
/// </summary>
public sealed class DownloadWatcher : IDisposable
{
    private static readonly HashSet<string> Readable = new(StringComparer.OrdinalIgnoreCase) { ".pdf", ".docx", ".doc", ".txt" };
    private readonly HashSet<string> _seen = new(StringComparer.OrdinalIgnoreCase);
    private FileSystemWatcher? _watcher;

    /// <summary>Bir belgeden öneri çıktı.</summary>
    public event EventHandler<DownloadOffer>? Found;

    public void Start(string folder)
    {
        if (_watcher is not null || !Directory.Exists(folder))
        {
            return;
        }

        _watcher = new FileSystemWatcher(folder) { IncludeSubdirectories = false, EnableRaisingEvents = true };
        _watcher.Created += (_, args) => Consider(args.FullPath);
        _watcher.Renamed += (_, args) => Consider(args.FullPath);
    }

    private void Consider(string path)
    {
        if (!Readable.Contains(Path.GetExtension(path)) || DownloadFiles.IsPartial(path))
        {
            return;
        }

        lock (_seen)
        {
            if (!_seen.Add(path))
            {
                return;
            }
        }

        _ = Task.Run(async () =>
        {
            try
            {
                // Tarayıcı dosyayı yazmayı bitirsin.
                await Task.Delay(TimeSpan.FromSeconds(4)).ConfigureAwait(false);
                if (!File.Exists(path) || new FileInfo(path).Length > 30_000_000)
                {
                    return;
                }

                var text = DocumentText.Extract(path, 20_000);
                if (DownloadInsight.Analyze(Path.GetFileName(path), text, DateTime.Now) is { } offer)
                {
                    FridayLog.Info($"İndirilen belgede öneri: {offer.Kind}");
                    Found?.Invoke(this, offer);
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException or InvalidOperationException)
            {
                FridayLog.Error("İndirilen belge okunamadı", exception);
            }
        });
    }

    public void Dispose() => _watcher?.Dispose();
}
