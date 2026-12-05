using System.Windows;
using System.Windows.Media;
using Friday.Core;
using Microsoft.Win32;

namespace Friday.Desktop;

/// <summary>
/// Görünüm: Windows'un açık/koyu uygulama ayarını ve vurgu rengini izleyen sakin bir tema. Eskiden Friday her zaman
/// neredeyse siyah bir zemin, parlayan bir küre ve turuncu vurguyla açılıyordu; bu, "yapay zekâ uygulaması" kalıbının
/// ta kendisiydi. Açık tema ılık kâğıt tonunda, koyu tema siyah yerine grafittir; vurgu yalnızca seçili öğe ve ana
/// düğmededir. Fırçalar yerinde boyanır, böylece açık pencereler de hemen güncellenir.
/// </summary>
internal static class Theme
{
    /// <summary>Windows'un vurgusu okunamazsa (eski sürüm, kurumsal kilit) kullanılan sakin mavi.</summary>
    private static readonly Color FallbackAccent = Color.FromRgb(0x2F, 0x6F, 0xD6);

    public static void Apply(ResourceDictionary resources, FridaySettings settings)
    {
        var light = settings.Theme switch { "acik" => true, "koyu" => false, _ => SystemUsesLight() };
        var accent = settings.AccentColor == "sistem" || settings.AccentColor.Length == 0
            ? SystemAccent() ?? FallbackAccent
            : ColorConverter.ConvertFromString(settings.AccentColor) is Color chosen ? chosen : FallbackAccent;
        // Açık zeminde çok açık bir vurgu (altın, pembe) okunmaz: biraz koyultulur.
        if (light && Luminance(accent) > 0.55)
        {
            accent = Mix(accent, Colors.Black, 0.28);
        }

        // Renksiz bir vurgu (Windows'ta grafit, gri) yarı yolda kalınca çamurlu görünüyordu: koyu zeminde gri düğme, üstünde
        // beyaz yazı. Böyle bir vurgu yazı rengine yaklaştırılır; açık temada koyu mürekkep, koyu temada açık kâğıt olur.
        if (Chroma(accent) < 0.12)
        {
            accent = light ? Mix(accent, Rgb(0x1D1C1A), Math.Clamp((Luminance(accent) - 0.22) / 0.6, 0, 1)) : Rgb(0xDAD6CF);
        }

        // Koyu zeminde koyu bir vurgu (lacivert, koyu mor) okunmaz: ritim halkası, ilerleme çubukları ve "Odak" değeri
        // kayboluyordu. Okunur olana kadar açılır; rengin tonu korunur.
        for (var step = 0; !light && step < 6 && Luminance(accent) < 0.40; step++)
        {
            accent = Mix(accent, Colors.White, 0.18);
        }

        var palette = light ? Light : Dark;
        foreach (var (key, color) in palette)
        {
            Paint(resources, key, color);
        }

        // Vurgunun üstündeki yazı, hangisi daha okunurssa: siyaha yakın ya da beyaz (eskiden sabit bir eşikti; orta
        // tonlarda beyaz yazı silik kalıyordu).
        var ink = Contrast(accent, Rgb(0x1A1918)) >= Contrast(accent, Colors.White) ? Rgb(0x1A1918) : Colors.White;
        Paint(resources, "AccentBrush", accent);
        Paint(resources, "AccentHoverBrush", Mix(accent, light ? Colors.Black : Colors.White, 0.12));
        Paint(resources, "AccentSoftBrush", WithAlpha(accent, light ? (byte)0x1A : (byte)0x24));
        Paint(resources, "SelectedLineBrush", WithAlpha(accent, 0x99));
        Paint(resources, "AccentInkBrush", ink);
        // Yumuşak vurgu zeminindeki yazı: vurgunun kendisi, açık temada biraz koyultulmuş.
        Paint(resources, "AccentTextBrush", light ? Mix(accent, Colors.Black, 0.15) : accent);
        Paint(resources, "ListeningBrush", accent);
        resources["AccentColor"] = accent;
        resources["ListeningColor"] = accent;
        IsLight = light;
    }

    /// <summary>Son uygulanan tema açık mı (çizimler buna göre renk seçer).</summary>
    public static bool IsLight { get; private set; }

    // Koyu tema sıcak grafit: zemin siyah değil, kenar çubuğu zeminden bir ton koyu (geride durur), yüzeyler bir ton açık.
    // Çizgiler beyazın düşük opaklığı; böylece her zeminde aynı incelikte görünür.
    private static readonly (string Key, Color Color)[] Dark =
    [
        ("AppBackgroundBrush", Rgb(0x1C1B1A)), ("SidebarBrush", Rgb(0x171615)), ("SurfaceBrush", Rgb(0x232221)),
        ("SurfaceRaisedBrush", Rgb(0x292827)), ("SurfaceHoverBrush", Rgb(0x31302E)), ("LineBrush", Argb(0x17, 0xFFFFFF)),
        ("LineStrongBrush", Argb(0x2B, 0xFFFFFF)), ("CardBorderBrush", Argb(0x1C, 0xFFFFFF)), ("TextBrush", Rgb(0xEDEBE7)),
        ("MutedBrush", Rgb(0xA9A59E)), ("FaintBrush", Rgb(0x8A867F)), ("UserBubbleBrush", Rgb(0x2A2928)),
        ("DisabledBrush", Rgb(0x2C2B29)), ("SelectedBrush", Rgb(0x2C2B29)), ("TrackBrush", Rgb(0x393836)),
        ("ScrollThumbBrush", Rgb(0x474543)), ("OverlayBrush", Argb(0x99, 0x000000)), ("HoverWashBrush", Argb(0x0F, 0xFFFFFF)),
        ("ControlBrush", Rgb(0x201F1E)), ("ControlBorderBrush", Argb(0x26, 0xFFFFFF)),
        ("WarningBrush", Rgb(0xE2A35E)), ("WarningSoftBrush", Argb(0x1C, 0xE2A35E)), ("WarningLineBrush", Argb(0x40, 0xE2A35E)),
        ("CalmBrush", Rgb(0x78C29E)), ("DangerBrush", Rgb(0xE5604F)), ("ThinkingBrush", Rgb(0xA9A59E)), ("SpeakingBrush", Rgb(0xEDEBE7)),
    ];

    // Açık tema ılık kâğıt: beyaz yüzeyler kâğıdın üstünde durur, yazı saf siyah değil koyu kahverengimsi gri.
    private static readonly (string Key, Color Color)[] Light =
    [
        ("AppBackgroundBrush", Rgb(0xF7F6F3)), ("SidebarBrush", Rgb(0xEFEDE9)), ("SurfaceBrush", Rgb(0xFFFFFF)),
        ("SurfaceRaisedBrush", Rgb(0xF1EFEB)), ("SurfaceHoverBrush", Rgb(0xE9E6E1)), ("LineBrush", Argb(0x17, 0x1C1B19)),
        ("LineStrongBrush", Argb(0x2B, 0x1C1B19)), ("CardBorderBrush", Argb(0x1C, 0x1C1B19)), ("TextBrush", Rgb(0x1D1C1A)),
        ("MutedBrush", Rgb(0x58544E)), ("FaintBrush", Rgb(0x7A766F)), ("UserBubbleBrush", Rgb(0xEEEBE6)),
        ("DisabledBrush", Rgb(0xE4E1DC)), ("SelectedBrush", Rgb(0xE6E3DE)), ("TrackBrush", Rgb(0xDCD8D1)),
        ("ScrollThumbBrush", Rgb(0xC9C5BD)), ("OverlayBrush", Argb(0x59, 0x000000)), ("HoverWashBrush", Argb(0x0B, 0x000000)),
        ("ControlBrush", Rgb(0xFFFFFF)), ("ControlBorderBrush", Argb(0x30, 0x1C1B19)),
        ("WarningBrush", Rgb(0xA65A10)), ("WarningSoftBrush", Argb(0x17, 0xA65A10)), ("WarningLineBrush", Argb(0x40, 0xA65A10)),
        ("CalmBrush", Rgb(0x1F7A52)), ("DangerBrush", Rgb(0xC23A2B)), ("ThinkingBrush", Rgb(0x58544E)), ("SpeakingBrush", Rgb(0x1D1C1A)),
    ];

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
    public static Color? SystemAccent()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\DWM");
            if (key?.GetValue("AccentColor") is int abgr)
            {
                // DWORD sırası: A B G R.
                return Color.FromRgb((byte)(abgr & 0xFF), (byte)((abgr >> 8) & 0xFF), (byte)((abgr >> 16) & 0xFF));
            }
        }
        catch (Exception exception) when (exception is System.Security.SecurityException or UnauthorizedAccessException)
        {
            // Sabit mavi kullanılır.
        }

        return null;
    }

    /// <summary>
    /// Fırça yenisiyle değiştirilir: arayüz fırçalara dinamik başvurduğu için açık pencereler de hemen boyanır. Yerinde
    /// boyamak işe yaramıyordu; stillerde kullanılan fırçaları WPF dondurur.
    /// </summary>
    private static void Paint(ResourceDictionary resources, string key, Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        resources[key] = brush;
    }

    private static double Luminance(Color color) => ((0.2126 * color.R) + (0.7152 * color.G) + (0.0722 * color.B)) / 255;

    /// <summary>Rengin ne kadar "renkli" olduğu: 0 gri, 1 tam doygun.</summary>
    private static double Chroma(Color color) => (Math.Max(color.R, Math.Max(color.G, color.B)) - Math.Min(color.R, Math.Min(color.G, color.B))) / 255.0;

    /// <summary>WCAG karşıtlık oranı (1–21).</summary>
    private static double Contrast(Color first, Color second)
    {
        static double Linear(byte channel)
        {
            var value = channel / 255.0;
            return value <= 0.03928 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
        }

        static double Relative(Color color) => (0.2126 * Linear(color.R)) + (0.7152 * Linear(color.G)) + (0.0722 * Linear(color.B));

        var (a, b) = (Relative(first), Relative(second));
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    private static Color Mix(Color from, Color to, double amount) => Color.FromRgb(
        (byte)(from.R + ((to.R - from.R) * amount)), (byte)(from.G + ((to.G - from.G) * amount)), (byte)(from.B + ((to.B - from.B) * amount)));

    private static Color WithAlpha(Color color, byte alpha) => Color.FromArgb(alpha, color.R, color.G, color.B);

    private static Color Rgb(int value) => Color.FromRgb((byte)(value >> 16), (byte)((value >> 8) & 0xFF), (byte)(value & 0xFF));

    private static Color Argb(byte alpha, int value) => Color.FromArgb(alpha, (byte)(value >> 16), (byte)((value >> 8) & 0xFF), (byte)(value & 0xFF));
}
