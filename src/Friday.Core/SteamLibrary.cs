using System.Globalization;
using System.Text.RegularExpressions;

namespace Friday.Core;

/// <summary>Steam'de yüklü bir oyun: kütüphane klasöründeki appmanifest_*.acf dosyasından okunur.</summary>
public sealed record SteamGame(string AppId, string Name, long Flags, long SizeOnDisk, DateTime? LastPlayed, long BytesToDownload, long BytesDownloaded)
{
    /// <summary>Steam'in "güncelleme gerekli" bayrağı ya da yarım kalmış indirme: kütüphanede "Update Queued" görünen oyunlar.</summary>
    public bool NeedsUpdate => (Flags & 2) != 0 || (Flags & (256 | 512 | 1024 | 1_048_576)) != 0 || BytesDownloaded < BytesToDownload;

    /// <summary>Kalan indirme (bilinmiyorsa 0).</summary>
    public long PendingBytes => Math.Max(0, BytesToDownload - BytesDownloaded);
}

/// <summary>
/// "Steam'de güncellenmesi gereken oyunlar hangileri", "en çok yer kaplayan oyunlarım", "uzun süredir oynamadığım oyunlar":
/// Steam'in kendi kayıt dosyalarından okunur; ekrana bakılmaz, Steam'e bağlanılmaz, hiçbir şey değiştirilmez.
/// Eskiden ekran görüntüsüne bakılıp "sol menüde güncelleme bekleyen bir oyun var, tıklaman yeterli" deniyordu.
/// </summary>
public static partial class SteamLibrary
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>Oyun olmayan Steam bileşenleri.</summary>
    private static readonly HashSet<string> Tools = ["228980", "1070560", "1391110", "1628350", "1493710", "2180100"];

    /// <summary>libraryfolders.vdf içindeki kütüphane klasörleri ("D:\\SteamLibrary" kaçışları çözülür).</summary>
    public static IReadOnlyList<string> LibraryPaths(string libraryFoldersVdf) =>
        PathValue().Matches(libraryFoldersVdf).Select(match => match.Groups["v"].Value.Replace(@"\\", @"\", StringComparison.Ordinal))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    /// <summary>Bir appmanifest dosyasının içeriği; oyun değilse ya da okunamıyorsa null.</summary>
    public static SteamGame? ParseManifest(string acf)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match match in KeyValue().Matches(acf))
        {
            // İlk geçen değer geçerli: iç içe bölümlerdeki ("InstalledDepots" > "size") aynı adlı alanlar karışmaz.
            values.TryAdd(match.Groups["k"].Value, match.Groups["v"].Value);
        }

        if (!values.TryGetValue("appid", out var appId) || !values.TryGetValue("name", out var name) || name.Trim().Length == 0 || Tools.Contains(appId)
            || name.StartsWith("Steamworks", StringComparison.OrdinalIgnoreCase) || name.StartsWith("Proton", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("Steam Linux Runtime", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var lastPlayed = Number(values, "LastPlayed");
        return new SteamGame(appId, name.Trim(), Number(values, "StateFlags"), Number(values, "SizeOnDisk"),
            lastPlayed > 0 ? DateTimeOffset.FromUnixTimeSeconds(lastPlayed).LocalDateTime : null,
            Number(values, "BytesToDownload"), Number(values, "BytesDownloaded"));
    }

    /// <summary>Sorulan şeyin cevabı: "guncelleme", "yuklu", "buyuk", "son", "oynanmayan".</summary>
    public static string Answer(string action, IReadOnlyList<SteamGame> games, DateTime now)
    {
        if (games.Count == 0)
        {
            return "Steam'de yüklü oyun bulamadım.";
        }

        switch (action)
        {
            case "guncelleme":
            {
                var waiting = games.Where(game => game.NeedsUpdate).OrderBy(game => game.Name, StringComparer.Create(Turkish, true)).ToList();
                if (waiting.Count == 0)
                {
                    return $"Steam'de güncelleme bekleyen oyun yok; yüklü {games.Count} oyunun hepsi güncel.";
                }

                var names = waiting.Select(game => game.PendingBytes > 0 ? $"{game.Name} ({SpaceReport.Bytes(game.PendingBytes)} indirilecek)" : game.Name);
                return waiting.Count == 1
                    ? $"Güncelleme bekleyen bir oyun var: {names.First()}. Steam açıkken kendisi indirir; hemen istersen kütüphanede oyunun üstündeki Güncelle düğmesine bas."
                    : $"{waiting.Count} oyun güncelleme bekliyor: {string.Join(", ", names)}. Steam açıkken kendisi indirir; hemen istersen İndirmeler sayfasından başlatabilirsin.";
            }

            case "buyuk":
            {
                var biggest = games.OrderByDescending(game => game.SizeOnDisk).Take(5).Select(game => $"{game.Name} ({SpaceReport.Bytes(game.SizeOnDisk)})");
                return $"Yüklü {games.Count} oyun toplam {SpaceReport.Bytes(games.Sum(game => game.SizeOnDisk))} tutuyor. En büyükleri: {string.Join(", ", biggest)}.";
            }

            case "son":
            {
                var played = games.Where(game => game.LastPlayed is not null).OrderByDescending(game => game.LastPlayed).ToList();
                if (played.Count == 0)
                {
                    return "Steam'de yüklü oyunların hiçbiri bu bilgisayarda açılmamış görünüyor.";
                }

                var last = played[0];
                var rest = played.Skip(1).Take(2).Select(game => $"{game.Name} ({Ago(game.LastPlayed!.Value, now)})").ToList();
                return $"En son {last.Name} oynadın, {Ago(last.LastPlayed!.Value, now)}." + (rest.Count > 0 ? $" Ondan önce: {string.Join(", ", rest)}." : "");
            }

            case "oynanmayan":
            {
                var idle = Idle(games, now);
                if (idle.Count == 0)
                {
                    return "Üç aydır açmadığın yüklü bir oyun yok.";
                }

                var listed = idle.Take(5).Select(game => $"{game.Name} ({SpaceReport.Bytes(game.SizeOnDisk)}, {Ago(game.LastPlayed!.Value, now)})");
                return $"Üç aydır açmadığın {idle.Count} oyun {SpaceReport.Bytes(idle.Sum(game => game.SizeOnDisk))} tutuyor: {string.Join(", ", listed)}. " +
                       "Kaldırmak istersen Steam'de oyuna sağ tıklayıp Yönet > Kaldır; oyun hesabında kalır, istediğinde yeniden indirirsin.";
            }

            default:
            {
                var waiting = games.Count(game => game.NeedsUpdate);
                var names = games.OrderBy(game => game.Name, StringComparer.Create(Turkish, true)).Select(game => game.Name).ToList();
                return $"Steam'de {games.Count} oyun yüklü ({SpaceReport.Bytes(games.Sum(game => game.SizeOnDisk))}): {string.Join(", ", names.Take(12))}" +
                       (names.Count > 12 ? $" ve {names.Count - 12} oyun daha" : "") + "." +
                       (waiting > 0 ? $" {waiting} tanesi güncelleme bekliyor." : "");
            }
        }
    }

    /// <summary>Cevabın yanında gösterilen kartın başlığı ve satırları (oyun · boyut ya da tarih).</summary>
    public static (string Title, IReadOnlyList<(string Label, string Value)> Rows) Card(string action, IReadOnlyList<SteamGame> games, DateTime now)
    {
        var byName = StringComparer.Create(Turkish, true);
        return action switch
        {
            "guncelleme" => ("Güncelleme bekleyenler", games.Where(game => game.NeedsUpdate).OrderBy(game => game.Name, byName)
                .Select(game => (game.Name, game.PendingBytes > 0 ? SpaceReport.Bytes(game.PendingBytes) + " indirilecek" : "sırada")).ToList()),
            "son" => ("En son oynananlar", games.Where(game => game.LastPlayed is not null).OrderByDescending(game => game.LastPlayed)
                .Select(game => (game.Name, Ago(game.LastPlayed!.Value, now))).ToList()),
            "oynanmayan" => ("Üç aydır açılmayanlar", Idle(games, now)
                .Select(game => (game.Name, $"{SpaceReport.Bytes(game.SizeOnDisk)} · {Ago(game.LastPlayed!.Value, now)}")).ToList()),
            _ => ($"Steam · {games.Count} oyun", games.OrderByDescending(game => game.SizeOnDisk)
                .Select(game => (game.Name, SpaceReport.Bytes(game.SizeOnDisk) + (game.NeedsUpdate ? " · güncelleme" : ""))).ToList()),
        };
    }

    /// <summary>
    /// Üç aydan uzun süredir açılmamış oyunlar, büyükten küçüğe. Hiç açılmamış olanlar sayılmaz: kurulma tarihi bilinmez,
    /// dün kurulmuş bir oyun "unutulmuş" görünmesin.
    /// </summary>
    public static IReadOnlyList<SteamGame> Idle(IReadOnlyList<SteamGame> games, DateTime now) =>
        games.Where(game => game.LastPlayed is { } when && now - when > TimeSpan.FromDays(90))
            .OrderByDescending(game => game.SizeOnDisk).ToList();

    private static string Ago(DateTime when, DateTime now)
    {
        var days = (now.Date - when.Date).Days;
        return days switch
        {
            <= 0 => "bugün",
            1 => "dün",
            < 7 => $"{days} gün önce",
            < 30 => $"{days / 7} hafta önce",
            < 365 => $"{days / 30} ay önce",
            _ => $"{days / 365} yıl önce"
        };
    }

    private static long Number(Dictionary<string, string> values, string key) =>
        values.TryGetValue(key, out var text) && long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : 0;

    [GeneratedRegex("\"(?<k>[^\"]+)\"[ \\t]+\"(?<v>[^\"]*)\"")]
    private static partial Regex KeyValue();

    [GeneratedRegex("\"path\"[ \\t]+\"(?<v>[^\"]+)\"", RegexOptions.IgnoreCase)]
    private static partial Regex PathValue();
}
