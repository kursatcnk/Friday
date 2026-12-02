using System.Text.RegularExpressions;

namespace Friday.Core;

/// <summary>
/// Kapatmadan önce kontrol: kaydedilmemiş görünen belgeler (başlığı "*" ya da "●" ile başlayan pencereler, hiç
/// kaydedilmemiş "Belge1", "Kitap1" gibi Office belgeleri) ve süren indirmeler (yarım dosyalar) varsa kapatmadan önce
/// sorulur. Yarının ilk etkinliği tek başına kapatmayı durdurmaz, yalnızca söylenir.
/// </summary>
public static partial class ShutdownCheck
{
    /// <summary>Kapatmadan önce sorulacak cümle; kaydedilmemiş belge ya da süren indirme yoksa null.</summary>
    public static string? Warning(IEnumerable<string> windowTitles, IEnumerable<string> downloadFiles, string? tomorrow)
    {
        var unsaved = windowTitles.Where(IsUnsaved).Select(Short).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var downloads = downloadFiles.Count(DownloadFiles.IsPartial);
        if (unsaved.Count == 0 && downloads == 0)
        {
            return null;
        }

        var parts = new List<string>();
        if (unsaved.Count > 0)
        {
            parts.Add(unsaved.Count == 1 ? $"kaydedilmemiş görünen bir belge var ({unsaved[0]})" : $"kaydedilmemiş görünen {unsaved.Count} belge var ({string.Join(", ", unsaved.Take(3))})");
        }

        if (downloads > 0)
        {
            parts.Add(downloads == 1 ? "bir indirme sürüyor" : $"{downloads} indirme sürüyor");
        }

        return TurkishGrammar.Capitalize(string.Join(", ", parts)) + "." + (tomorrow is { Length: > 0 } ? $" Yarın {tomorrow}." : "") + " Yine de kapatayım mı?";
    }

    /// <summary>Pencere başlığı kaydedilmemiş bir belgeyi mi gösteriyor?</summary>
    public static bool IsUnsaved(string title)
    {
        var text = title.Trim();
        return text.StartsWith('*') || text.StartsWith('●') || NewOffice().IsMatch(text);
    }

    private static string Short(string title)
    {
        var text = title.Trim().TrimStart('*', '●', ' ');
        var dash = text.LastIndexOf(" - ", StringComparison.Ordinal);
        return dash > 0 ? text[..dash].Trim() : text;
    }

    [GeneratedRegex(@"^(?:Belge|Document|Kitap|Book|Sunu|Presentation)\d+(?:\s*\(\w+\))?\s+-\s+(?:Word|Excel|PowerPoint)$")]
    private static partial Regex NewOffice();
}
