using System.Globalization;
using System.Text.RegularExpressions;

namespace Friday.Core;

/// <summary>Sesle dosya düzenleme isteği: hangi klasör, hangi tür dosyalar, aylara göre mi, hangi klasöre.</summary>
/// <param name="Place">indirilenler, masaustu, belgeler ya da resimler.</param>
/// <param name="Kind">pdf, ekran, resim, video, belge, muzik, arsiv, kurulum; null ise hepsi.</param>
/// <param name="ByMonth">Dosyalar değişme aylarına göre "2026-11 Kasım" gibi klasörlere ayrılır.</param>
/// <param name="Target">Toplanacak klasörün adı ("Ödevler"); null ise türün adı.</param>
public sealed record TidyRequest(string Place, string? Kind, bool ByMonth, string? Target);

/// <summary>
/// "İndirilenlerdeki PDF'leri aylara göre klasörle", "masaüstündeki ekran görüntülerini bir klasöre topla", "belgelerdeki
/// Word dosyalarını Ödevler klasörüne taşı": türe göre süzer, aylara ya da adı söylenen klasöre ayırır. Eskiden yalnızca
/// İndirilenler ve Masaüstü bütün olarak türlerine göre ayrılabiliyordu. Plan önce gösterilir, onayla uygulanır, geri
/// alınabilir (bkz. <see cref="DownloadSorter"/>); yarım indirmeler, kısayollar ve son iki dakikada değişen dosyalar
/// yerinde kalır, hiçbir dosyanın üzerine yazılmaz.
/// </summary>
public static partial class FileTidy
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>İstek; dosya düzenleme isteği değilse ya da yalnızca "türlerine göre ayır"sa null (o eski yoldan gider).</summary>
    public static TidyRequest? Parse(string sentence)
    {
        var text = sentence.Trim().TrimEnd('.', '!', '?').ToLower(Turkish).Replace('’', '\'');
        if (!Verb().IsMatch(text) || Place().Match(text) is not { Success: true } place)
        {
            return null;
        }

        var kind = Kinds.FirstOrDefault(entry => entry.Pattern.IsMatch(text)).Key;
        var byMonth = Month().IsMatch(text);
        var target = TargetFolder().Match(text) is { Success: true } named && !Generic().IsMatch(named.Groups["x"].Value)
            ? Capital(named.Groups["x"].Value.Trim())
            : null;
        if (kind is null && !byMonth && target is null)
        {
            return null;
        }

        var where = place.Groups["p"].Value switch
        {
            var said when said.StartsWith("masaüst", StringComparison.Ordinal) => "masaustu",
            var said when said.StartsWith("belge", StringComparison.Ordinal) => "belgeler",
            var said when said.StartsWith("resim", StringComparison.Ordinal) => "resimler",
            _ => "indirilenler"
        };
        return new TidyRequest(where, kind, byMonth, target);
    }

    /// <summary>Taşıma planı; klasörün yalnızca üst düzeyindeki dosyalar ele alınır.</summary>
    public static IReadOnlyList<FileMove> Plan(string folder, IEnumerable<(string Path, DateTime Modified)> files, TidyRequest request, DateTime now)
    {
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var moves = new List<FileMove>();
        foreach (var (path, modified) in files.OrderBy(file => file.Path, StringComparer.OrdinalIgnoreCase))
        {
            var extension = Path.GetExtension(path).ToLowerInvariant();
            if (DownloadFiles.IsPartial(path) || extension is ".lnk" or ".url" or ".ini" || now - modified < TimeSpan.FromMinutes(2)
                || (request.Kind is { } kind && !Matches(path, kind)))
            {
                continue;
            }

            var group = request.Target ?? (request.Kind is { } named ? Label(named) : null);
            var month = request.ByMonth ? $"{modified:yyyy-MM} {modified.ToString("MMMM", Turkish)}" : null;
            var directory = Path.Combine(new[] { folder, group, month }.OfType<string>().ToArray());
            var target = Path.Combine(directory, Path.GetFileName(path));
            for (var counter = 2; taken.Contains(target) || File.Exists(target); counter++)
            {
                target = Path.Combine(directory, $"{Path.GetFileNameWithoutExtension(path)} ({counter}){Path.GetExtension(path)}");
            }

            taken.Add(target);
            moves.Add(new FileMove(path, target));
        }

        return moves;
    }

    /// <summary>Planın okunacak hali: "18 PDF, 4 klasöre (2026-09 Eylül … 2026-12 Aralık)".</summary>
    public static string Describe(TidyRequest request, IReadOnlyList<FileMove> plan)
    {
        var folders = plan.Select(move => Path.GetDirectoryName(move.To)).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        var what = request.Kind is { } kind ? Label(kind) : "dosya";
        return folders == 1
            ? $"{plan.Count} {Singular(what)} \"{Path.GetFileName(Path.GetDirectoryName(plan[0].To))}\" klasörüne"
            : $"{plan.Count} {Singular(what)} {folders} klasöre";
    }

    /// <summary>Türün klasör adı.</summary>
    public static string Label(string kind) => kind switch
    {
        "pdf" => "PDF'ler", "ekran" => "Ekran görüntüleri", "resim" => "Resimler", "video" => "Videolar", "belge" => "Belgeler",
        "word" => "Word belgeleri", "muzik" => "Müzik", "arsiv" => "Arşivler", "kurulum" => "Kurulumlar", _ => "Dosyalar"
    };

    private static string Singular(string label) => label switch
    {
        "PDF'ler" => "PDF", "Ekran görüntüleri" => "ekran görüntüsü", "Resimler" => "resim", "Videolar" => "video", "Belgeler" => "belge",
        "Word belgeleri" => "Word belgesi", "Arşivler" => "arşiv", "Kurulumlar" => "kurulum dosyası", "Müzik" => "müzik dosyası", _ => "dosya"
    };

    private static bool Matches(string path, string kind)
    {
        var name = Path.GetFileName(path).ToLower(Turkish);
        var category = DownloadSorter.CategoryOf(path);
        return kind switch
        {
            "pdf" => name.EndsWith(".pdf", StringComparison.Ordinal),
            "word" => name.EndsWith(".doc", StringComparison.Ordinal) || name.EndsWith(".docx", StringComparison.Ordinal),
            "ekran" => category == "Resimler" && (name.StartsWith("screenshot", StringComparison.Ordinal) || name.StartsWith("ekran görüntüsü", StringComparison.Ordinal)
                                                   || name.StartsWith("capture", StringComparison.Ordinal) || name.StartsWith("ekran alıntısı", StringComparison.Ordinal)),
            "resim" => category == "Resimler",
            "video" => category == "Videolar",
            "belge" => category == "Belgeler",
            "muzik" => category == "Müzik",
            "arsiv" => category == "Arşivler",
            "kurulum" => category == "Kurulumlar",
            _ => true
        };
    }

    private static string Capital(string name) =>
        string.Join(' ', name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(word => char.ToUpper(word[0], Turkish) + word[1..]));

    private static readonly (string Key, Regex Pattern)[] Kinds =
    [
        ("ekran", new Regex(@"ekran (?:görüntü|alıntı)", RegexOptions.CultureInvariant)),
        ("pdf", new Regex(@"\bpdf", RegexOptions.CultureInvariant)),
        ("word", new Regex(@"\bword\b", RegexOptions.CultureInvariant)),
        ("video", new Regex(@"\bvideo", RegexOptions.CultureInvariant)),
        ("resim", new Regex(@"\b(?:resim|fotoğraf|görsel)", RegexOptions.CultureInvariant)),
        ("muzik", new Regex(@"\b(?:müzik|şarkı|mp3)", RegexOptions.CultureInvariant)),
        ("arsiv", new Regex(@"\b(?:zip|rar|arşiv)", RegexOptions.CultureInvariant)),
        ("kurulum", new Regex(@"\b(?:kurulum|setup|exe)", RegexOptions.CultureInvariant)),
        ("belge", new Regex(@"\b(?:belgeleri|dokümanları|dökümanları)\b", RegexOptions.CultureInvariant)),
    ];

    [GeneratedRegex(@"\b(?<p>indirilenler|indirdiklerim|masaüstü|masaüstüm|belgeler|belgelerim|resimler|resimlerim)\p{L}*")]
    private static partial Regex Place();

    [GeneratedRegex(@"\b(?:klasörle|klasörlere ayır|düzenle|topla|taşı|ayır|grupla)\p{L}*$")]
    private static partial Regex Verb();

    [GeneratedRegex(@"\b(?:aylara|aya|tarihlerine|tarihe) göre")]
    private static partial Regex Month();

    [GeneratedRegex(@"(?:^|\s)(?<x>[\p{L}\d]{2,30}) (?:adlı |isimli )?klasörüne")]
    private static partial Regex TargetFolder();

    [GeneratedRegex(@"^(?:bir|ayrı bir|tek bir|yeni bir|aynı|ayrı)$")]
    private static partial Regex Generic();
}
