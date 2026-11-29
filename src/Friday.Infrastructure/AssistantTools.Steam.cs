using Friday.Core;
using Microsoft.Win32;

namespace Friday.Infrastructure;

/// <summary>Steam kütüphanesi: yüklü oyunlar, güncelleme bekleyenler, boyutlar ve son oynanma (yalnızca okunur).</summary>
public sealed partial class AssistantTools
{
    private string SteamAnswer(string action)
    {
        var games = SteamGames();
        if (games is null)
        {
            return "Bu bilgisayarda Steam bulamadım.";
        }

        ledger.Record(DataFlow.Local, "Steam kütüphanesi", $"{games.Count} oyunun kayıt dosyası okundu, hiçbir şey değiştirilmedi");
        var now = DateTime.Now;
        var (title, rows) = SteamLibrary.Card(action, games, now);
        ShowListCard(title, "\uE7FC", rows.Select(row => new CardRow(row.Label, row.Value)));
        return SteamLibrary.Answer(action, games, now);
    }

    /// <summary>Steam kurulu değilse null; her kütüphane klasöründeki appmanifest dosyalarından oyunlar.</summary>
    internal static IReadOnlyList<SteamGame>? SteamGames()
    {
        var root = SteamRoot();
        if (root is null)
        {
            return null;
        }

        var libraries = new List<string> { root };
        var folders = Path.Combine(root, "steamapps", "libraryfolders.vdf");
        try
        {
            if (File.Exists(folders))
            {
                libraries.AddRange(SteamLibrary.LibraryPaths(File.ReadAllText(folders)));
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            FridayLog.Info("Steam kütüphane listesi okunamadı: " + exception.Message);
        }

        var games = new Dictionary<string, SteamGame>();
        foreach (var library in libraries.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var apps = Path.Combine(library, "steamapps");
            if (!Directory.Exists(apps))
            {
                continue;
            }

            foreach (var manifest in Directory.EnumerateFiles(apps, "appmanifest_*.acf"))
            {
                try
                {
                    if (SteamLibrary.ParseManifest(File.ReadAllText(manifest)) is { } game)
                    {
                        games.TryAdd(game.AppId, game);
                    }
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    FridayLog.Info("Steam kaydı okunamadı: " + exception.Message);
                }
            }
        }

        return games.Values.ToList();
    }

    private static string? SteamRoot()
    {
        var path = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
        if (string.IsNullOrWhiteSpace(path))
        {
            path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam");
        }

        path = path.Replace('/', Path.DirectorySeparatorChar);
        return Directory.Exists(Path.Combine(path, "steamapps")) ? path : null;
    }
}
