using Microsoft.Win32;

namespace Friday.Desktop;

/// <summary>
/// Dosya Gezgini'nde belgelere sağ tıklayınca "Friday ile özetle / Türkçeye çevir / bu belge ne anlatıyor". Yalnızca
/// kullanıcının kendi kayıt defteri dalına (HKCU\Software\Classes) yazılır; yönetici izni gerekmez, hiçbir şey kurulmaz.
/// Menü yalnızca Friday'in okuyabildiği türlerde (PDF, Word, PowerPoint, Excel, metin…) görünür. Windows 11'de klasik
/// menüdedir ("Diğer seçenekleri göster").
/// </summary>
public static class ExplorerMenu
{
    private const string ShellKey = @"Software\Classes\*\shell\";

    private static readonly (string Key, string Title, string Action)[] Entries =
    [
        ("Friday.Ozetle", "Friday ile özetle", "ozetle"),
        ("Friday.Cevir", "Friday ile Türkçeye çevir", "cevir"),
        ("Friday.Acikla", "Friday'e sor: bu belge ne anlatıyor", "acikla"),
    ];

    private const string AppliesTo =
        "System.FileExtension:=\".pdf\" OR System.FileExtension:=\".docx\" OR System.FileExtension:=\".pptx\" OR " +
        "System.FileExtension:=\".xlsx\" OR System.FileExtension:=\".txt\" OR System.FileExtension:=\".md\" OR " +
        "System.FileExtension:=\".csv\" OR System.FileExtension:=\".html\" OR System.FileExtension:=\".htm\" OR System.FileExtension:=\".rtf\"";

    public static bool IsEnabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(ShellKey + Entries[0].Key);
            return key is not null;
        }
    }

    /// <returns>İstenen duruma geçilebildiyse true.</returns>
    public static bool Set(bool enabled)
    {
        try
        {
            foreach (var (name, title, action) in Entries)
            {
                if (!enabled)
                {
                    Registry.CurrentUser.DeleteSubKeyTree(ShellKey + name, throwOnMissingSubKey: false);
                    continue;
                }

                using var entry = Registry.CurrentUser.CreateSubKey(ShellKey + name, writable: true);
                entry.SetValue("", title);
                entry.SetValue("MUIVerb", title);
                entry.SetValue("Icon", $"\"{Environment.ProcessPath}\",0");
                entry.SetValue("AppliesTo", AppliesTo);
                using var command = entry.CreateSubKey("command", writable: true);
                command.SetValue("", $"\"{Environment.ProcessPath}\" --sor {action} \"%1\"");
            }

            return true;
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or System.Security.SecurityException or System.IO.IOException)
        {
            return false;
        }
    }

    /// <summary>"--sor ozetle C:\…\x.pdf" → (işlem, yol); değilse null.</summary>
    public static (string Action, string Path)? Request(IReadOnlyList<string> args)
    {
        var at = args.ToList().FindIndex(arg => arg.Equals("--sor", StringComparison.OrdinalIgnoreCase));
        return at >= 0 && at + 2 < args.Count ? (args[at + 1], args[at + 2]) : null;
    }

    /// <summary>Asistana söylenecek söz: özet, çeviri ya da açıklama (önündeki belge hızlı yolları).</summary>
    public static string Spoken(string action) => action switch
    {
        "cevir" => "bunu türkçeye çevir",
        "acikla" => "bu belge ne anlatıyor",
        _ => "bu belgeyi özetle"
    };
}
