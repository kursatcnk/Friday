using System.Windows;
using System.Windows.Media;
using Friday.Core;
using Microsoft.Win32;

namespace Friday.Desktop;

/// <summary>
/// Görünüm: Windows'un açık/koyu uygulama ayarını ve vurgu rengini izleyen sakin bir tema. Eskiden Friday her zaman
/// neredeyse siyah bir zemin, parlayan bir küre ve turuncu vurguyla açılıyordu; bu, "yapay zekâ uygulaması" kalıbının
/// ta kendisiydi. Açık tema ılık kâğıt tonunda, koyu tema siyah yerine grafittir; vurgu yalnızca seçili öğe ve ana
/// düğmededir. Renklerin kendisi ve okunabilirlik kuralları <see cref="ThemePalette"/>'tedir; burada yalnızca fırçalar
/// boyanır, böylece açık pencereler de hemen güncellenir.
/// </summary>
internal static class Theme
{
    public static void Apply(ResourceDictionary resources, FridaySettings settings)
    {
        var palette = Palette(settings);
        foreach (var (key, color) in palette.Colors)
        {
            Paint(resources, key, color);
        }

        resources["AccentColor"] = ToColor(palette.Accent);
        resources["ListeningColor"] = ToColor(palette.Accent);
        IsLight = palette.IsLight;
    }

    /// <summary>Ayarlardaki tema ve vurgu rengine göre palet (Windows'unkiler okunamazsa sabit mavi).</summary>
    public static ThemePalette Palette(FridaySettings settings)
    {
        var light = settings.Theme switch { "acik" => true, "koyu" => false, _ => SystemUsesLight() };
        var accent = settings.AccentColor == "sistem" || settings.AccentColor.Length == 0
            ? SystemAccent() ?? ThemePalette.FallbackAccent
            : ThemeColor.Parse(settings.AccentColor) ?? NamedColor(settings.AccentColor) ?? ThemePalette.FallbackAccent;
        return ThemePalette.Create(light, accent);
    }

    /// <summary>Son uygulanan tema açık mı (çizimler buna göre renk seçer).</summary>
    public static bool IsLight { get; private set; }

    /// <summary>Windows "uygulama modu" açık mı (Ayarlar › Kişiselleştirme › Renkler).</summary>
    public static bool SystemUsesLight()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is not int value || value != 0;
        }
        catch (Exception exception) when (exception is System.Security.SecurityException or UnauthorizedAccessException)
        {
            return true;
        }
    }

    /// <summary>Windows'un vurgu rengi; okunamazsa null.</summary>
    public static ThemeColor? SystemAccent()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\DWM");
            if (key?.GetValue("AccentColor") is int abgr)
            {
                // DWORD sırası: A B G R.
                return new ThemeColor(0xFF, (byte)(abgr & 0xFF), (byte)((abgr >> 8) & 0xFF), (byte)((abgr >> 16) & 0xFF));
            }
        }
        catch (Exception exception) when (exception is System.Security.SecurityException or UnauthorizedAccessException)
        {
            // Sabit mavi kullanılır.
        }

        return null;
    }

    /// <summary>Elle yazılmış renk adı ("Teal" gibi); WPF tanımıyorsa null.</summary>
    private static ThemeColor? NamedColor(string name)
    {
        try
        {
            return ColorConverter.ConvertFromString(name) is Color color ? new ThemeColor(0xFF, color.R, color.G, color.B) : null;
        }
        catch (FormatException)
        {
            return null;
        }
    }

    /// <summary>
    /// Fırça yenisiyle değiştirilir: arayüz fırçalara dinamik başvurduğu için açık pencereler de hemen boyanır. Yerinde
    /// boyamak işe yaramıyordu; stillerde kullanılan fırçaları WPF dondurur.
    /// </summary>
    private static void Paint(ResourceDictionary resources, string key, ThemeColor color)
    {
        var brush = new SolidColorBrush(ToColor(color));
        brush.Freeze();
        resources[key] = brush;
    }

    private static Color ToColor(ThemeColor color) => Color.FromArgb(color.A, color.R, color.G, color.B);
}
