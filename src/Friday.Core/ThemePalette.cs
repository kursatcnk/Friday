using System.Globalization;

namespace Friday.Core;

/// <summary>sRGB renk, alfa ile. Tema hesapları WPF'siz yapılsın ve test edilebilsin diye Core'dadır.</summary>
public readonly record struct ThemeColor(byte A, byte R, byte G, byte B)
{
    public static readonly ThemeColor Black = Rgb(0x000000);
    public static readonly ThemeColor White = Rgb(0xFFFFFF);

    public static ThemeColor Rgb(int value) => new(0xFF, (byte)(value >> 16), (byte)((value >> 8) & 0xFF), (byte)(value & 0xFF));

    public static ThemeColor Argb(byte alpha, int value) => Rgb(value) with { A = alpha };

    /// <summary>"#RRGGBB" ya da "RRGGBB"; başka biçimde null.</summary>
    public static ThemeColor? Parse(string? text)
    {
        var hex = text?.Trim().TrimStart('#') ?? "";
        return hex.Length == 6 && int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var value) ? Rgb(value) : null;
    }

    public ThemeColor WithAlpha(byte alpha) => this with { A = alpha };

    /// <summary>İki rengin karışımı (opak): 0 bu renk, 1 hedef renk.</summary>
    public ThemeColor Mix(ThemeColor to, double amount) => new(0xFF,
        (byte)(R + ((to.R - R) * amount)), (byte)(G + ((to.G - G) * amount)), (byte)(B + ((to.B - B) * amount)));

    /// <summary>Yarı saydam renk bir zeminin üstünde nasıl görünür (alfa harmanı).</summary>
    public ThemeColor Over(ThemeColor background)
    {
        var alpha = A / 255.0;
        byte Blend(byte top, byte bottom) => (byte)Math.Round((top * alpha) + (bottom * (1 - alpha)));
        return new ThemeColor(0xFF, Blend(R, background.R), Blend(G, background.G), Blend(B, background.B));
    }

    /// <summary>Basit parlaklık (0–1), gözün yeşile duyarlılığıyla ağırlıklı.</summary>
    public double Luma => ((0.2126 * R) + (0.7152 * G) + (0.0722 * B)) / 255;

    /// <summary>Rengin ne kadar "renkli" olduğu: 0 gri, 1 tam doygun.</summary>
    public double Chroma => (Math.Max(R, Math.Max(G, B)) - Math.Min(R, Math.Min(G, B))) / 255.0;

    /// <summary>WCAG göreli parlaklığı.</summary>
    public double RelativeLuminance
    {
        get
        {
            static double Linear(byte channel)
            {
                var value = channel / 255.0;
                return value <= 0.03928 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
            }

            return (0.2126 * Linear(R)) + (0.7152 * Linear(G)) + (0.0722 * Linear(B));
        }
    }

    /// <summary>WCAG karşıtlık oranı (1–21). Yarı saydam renkler önce birbirinin üstüne harmanlanmalıdır.</summary>
    public static double Contrast(ThemeColor first, ThemeColor second)
    {
        var (a, b) = (first.RelativeLuminance, second.RelativeLuminance);
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    public override string ToString() => A == 0xFF ? $"#{R:X2}{G:X2}{B:X2}" : $"#{A:X2}{R:X2}{G:X2}{B:X2}";
}

/// <summary>
/// Friday'in renkleri: sıcak nötr bir zemin ve tek bir vurgu rengi. Açık tema ılık kâğıt, koyu tema siyah yerine grafittir.
/// Bütün yazı renkleri her zeminde en az 4,5:1 (WCAG AA), vurgu rengi zeminde en az 3:1 (çizgi, halka, ilerleme), vurgunun
/// üstündeki yazı en az 4,5:1 okunur; seçilen vurgu bunu sağlamıyorsa tonu korunarak koyulaştırılır ya da açılır.
/// </summary>
public sealed class ThemePalette
{
    /// <summary>Koyu ve açık vurgu üstündeki "siyah" yazı: saf siyah değil, zeminle aynı sıcak ton.</summary>
    public static readonly ThemeColor Ink = ThemeColor.Rgb(0x1A1918);

    /// <summary>Windows'un vurgusu okunamazsa kullanılan sakin mavi.</summary>
    public static readonly ThemeColor FallbackAccent = ThemeColor.Rgb(0x2F6FD6);

    /// <summary>Okunabilir yazı için en düşük oran (WCAG AA, normal boy).</summary>
    public const double TextContrast = 4.5;

    /// <summary>Çizgi, halka, seçim işareti gibi arayüz parçaları için en düşük oran (WCAG 1.4.11).</summary>
    public const double GraphicContrast = 3.0;

    /// <summary>Yazının üstünde durabileceği zeminler: sayfa, kenar çubuğu, kart, yükseltilmiş yüzey, giriş kutusu.</summary>
    public static IReadOnlyList<string> Grounds { get; } = ["AppBackgroundBrush", "SidebarBrush", "SurfaceBrush", "SurfaceRaisedBrush", "ControlBrush"];

    /// <summary>Okunması gereken yazı renkleri.</summary>
    public static IReadOnlyList<string> TextColors { get; } = ["TextBrush", "MutedBrush", "FaintBrush", "WarningBrush", "CalmBrush", "DangerBrush"];

    // Koyu tema sıcak grafit: zemin siyah değil, kenar çubuğu zeminden bir ton koyu (geride durur), yüzeyler bir ton açık.
    // Çizgiler beyazın düşük opaklığı; böylece her zeminde aynı incelikte görünür.
    private static readonly (string Key, ThemeColor Color)[] Dark =
    [
        ("AppBackgroundBrush", ThemeColor.Rgb(0x1C1B1A)), ("SidebarBrush", ThemeColor.Rgb(0x171615)), ("SurfaceBrush", ThemeColor.Rgb(0x232221)),
        ("SurfaceRaisedBrush", ThemeColor.Rgb(0x292827)), ("SurfaceHoverBrush", ThemeColor.Rgb(0x31302E)), ("LineBrush", ThemeColor.Argb(0x17, 0xFFFFFF)),
        ("LineStrongBrush", ThemeColor.Argb(0x2B, 0xFFFFFF)), ("CardBorderBrush", ThemeColor.Argb(0x1C, 0xFFFFFF)), ("TextBrush", ThemeColor.Rgb(0xEDEBE7)),
        ("MutedBrush", ThemeColor.Rgb(0xA9A59E)), ("FaintBrush", ThemeColor.Rgb(0x939089)), ("UserBubbleBrush", ThemeColor.Rgb(0x2A2928)),
        ("DisabledBrush", ThemeColor.Rgb(0x2C2B29)), ("SelectedBrush", ThemeColor.Rgb(0x2C2B29)), ("TrackBrush", ThemeColor.Rgb(0x393836)),
        ("ScrollThumbBrush", ThemeColor.Rgb(0x474543)), ("OverlayBrush", ThemeColor.Argb(0x99, 0x000000)), ("HoverWashBrush", ThemeColor.Argb(0x0F, 0xFFFFFF)),
        ("ControlBrush", ThemeColor.Rgb(0x201F1E)), ("ControlBorderBrush", ThemeColor.Argb(0x26, 0xFFFFFF)),
        ("WarningBrush", ThemeColor.Rgb(0xE2A35E)), ("WarningSoftBrush", ThemeColor.Argb(0x1C, 0xE2A35E)), ("WarningLineBrush", ThemeColor.Argb(0x40, 0xE2A35E)),
        ("CalmBrush", ThemeColor.Rgb(0x78C29E)), ("CalmSoftBrush", ThemeColor.Argb(0x1C, 0x78C29E)),
        ("DangerBrush", ThemeColor.Rgb(0xE76C5D)), ("DangerSoftBrush", ThemeColor.Argb(0x1C, 0xE76C5D)),
        ("ThinkingBrush", ThemeColor.Rgb(0xA9A59E)), ("SpeakingBrush", ThemeColor.Rgb(0xEDEBE7)),
    ];

    // Açık tema ılık kâğıt: beyaz yüzeyler kâğıdın üstünde durur, yazı saf siyah değil koyu kahverengimsi gri.
    private static readonly (string Key, ThemeColor Color)[] Light =
    [
        ("AppBackgroundBrush", ThemeColor.Rgb(0xF7F6F3)), ("SidebarBrush", ThemeColor.Rgb(0xEFEDE9)), ("SurfaceBrush", ThemeColor.Rgb(0xFFFFFF)),
        ("SurfaceRaisedBrush", ThemeColor.Rgb(0xF1EFEB)), ("SurfaceHoverBrush", ThemeColor.Rgb(0xE9E6E1)), ("LineBrush", ThemeColor.Argb(0x17, 0x1C1B19)),
        ("LineStrongBrush", ThemeColor.Argb(0x2B, 0x1C1B19)), ("CardBorderBrush", ThemeColor.Argb(0x1C, 0x1C1B19)), ("TextBrush", ThemeColor.Rgb(0x1D1C1A)),
        ("MutedBrush", ThemeColor.Rgb(0x58544E)), ("FaintBrush", ThemeColor.Rgb(0x6C6863)), ("UserBubbleBrush", ThemeColor.Rgb(0xEEEBE6)),
        ("DisabledBrush", ThemeColor.Rgb(0xE4E1DC)), ("SelectedBrush", ThemeColor.Rgb(0xE6E3DE)), ("TrackBrush", ThemeColor.Rgb(0xDCD8D1)),
        ("ScrollThumbBrush", ThemeColor.Rgb(0xC9C5BD)), ("OverlayBrush", ThemeColor.Argb(0x59, 0x000000)), ("HoverWashBrush", ThemeColor.Argb(0x0B, 0x000000)),
        ("ControlBrush", ThemeColor.Rgb(0xFFFFFF)), ("ControlBorderBrush", ThemeColor.Argb(0x30, 0x1C1B19)),
        ("WarningBrush", ThemeColor.Rgb(0x9F560F)), ("WarningSoftBrush", ThemeColor.Argb(0x17, 0x9F560F)), ("WarningLineBrush", ThemeColor.Argb(0x40, 0x9F560F)),
        ("CalmBrush", ThemeColor.Rgb(0x1F7A52)), ("CalmSoftBrush", ThemeColor.Argb(0x17, 0x1F7A52)),
        ("DangerBrush", ThemeColor.Rgb(0xC23A2B)), ("DangerSoftBrush", ThemeColor.Argb(0x17, 0xC23A2B)),
        ("ThinkingBrush", ThemeColor.Rgb(0x58544E)), ("SpeakingBrush", ThemeColor.Rgb(0x1D1C1A)),
    ];

    private readonly Dictionary<string, ThemeColor> _colors;

    private ThemePalette(bool light, Dictionary<string, ThemeColor> colors)
    {
        IsLight = light;
        _colors = colors;
    }

    public bool IsLight { get; }

    /// <summary>Fırça adı → renk; sıra boyama sırasıdır.</summary>
    public IReadOnlyDictionary<string, ThemeColor> Colors => _colors;

    public ThemeColor this[string key] => _colors[key];

    /// <summary>Seçili öğe, ana düğme, ilerleme ve klavye odağı rengi.</summary>
    public ThemeColor Accent => _colors["AccentBrush"];

    /// <summary>Temayı kurar: zemin renkleri sabit, vurgu seçilen renkten okunur hâle getirilerek türetilir.</summary>
    public static ThemePalette Create(bool light, ThemeColor chosen)
    {
        var colors = (light ? Light : Dark).ToDictionary(item => item.Key, item => item.Color);
        var background = colors["AppBackgroundBrush"];
        var accent = chosen with { A = 0xFF };

        // Açık zeminde çok açık bir vurgu (altın, pembe) okunmaz: biraz koyultulur.
        if (light && accent.Luma > 0.55)
        {
            accent = accent.Mix(ThemeColor.Black, 0.28);
        }

        // Renksiz bir vurgu (Windows'ta grafit, gri) yarı yolda kalınca çamurlu görünüyordu: koyu zeminde gri düğme, üstünde
        // beyaz yazı. Böyle bir vurgu yazı rengine yaklaştırılır; açık temada koyu mürekkep, koyu temada açık kâğıt olur.
        if (accent.Chroma < 0.12)
        {
            accent = light ? accent.Mix(ThemeColor.Rgb(0x1D1C1A), Math.Clamp((accent.Luma - 0.22) / 0.6, 0, 1)) : ThemeColor.Rgb(0xDAD6CF);
        }

        // Vurgu üç şeyi sağlayana kadar tonu korunarak koyulaştırılır (açık tema) ya da açılır (koyu tema): zeminde ve kenar
        // çubuğunda çizgi olarak görünür (3:1), üstündeki düğme yazısı okunur (4,5:1). Koyu zeminde koyu bir vurgu (lacivert,
        // koyu mor) ritim halkasında ve ilerleme çubuklarında kayboluyordu.
        var toward = light ? ThemeColor.Black : ThemeColor.White;
        for (var step = 0; step < 16 && !Readable(accent, colors, light); step++)
        {
            accent = accent.Mix(toward, light ? 0.1 : 0.18);
        }

        colors["AccentBrush"] = accent;
        colors["AccentHoverBrush"] = accent.Mix(toward, 0.12);
        colors["AccentSoftBrush"] = accent.WithAlpha(light ? (byte)0x1A : (byte)0x24);
        colors["SelectedLineBrush"] = accent.WithAlpha(0x99);
        colors["AccentInkBrush"] = InkFor(accent);
        // Kalıcı silme düğmesinin yazısı: kırmızının üstünde hangisi okunursa.
        colors["DangerInkBrush"] = InkFor(colors["DangerBrush"]);
        colors["FocusBrush"] = accent;
        colors["ListeningBrush"] = accent;

        // Yumuşak vurgu zeminindeki ve sayfadaki vurgu renkli yazı: vurgunun kendisi, okunana kadar koyultulmuş ya da açılmış.
        var soft = colors["AccentSoftBrush"].Over(background);
        var text = light ? accent.Mix(ThemeColor.Black, 0.15) : accent;
        for (var step = 0; step < 16 && Math.Min(ThemeColor.Contrast(text, soft), ThemeColor.Contrast(text, background)) < TextContrast; step++)
        {
            text = text.Mix(toward, 0.1);
        }

        colors["AccentTextBrush"] = text;
        return new ThemePalette(light, colors);
    }

    /// <summary>Vurgunun üstündeki yazı: hangisi daha okunursa, sıcak siyah ya da beyaz.</summary>
    public static ThemeColor InkFor(ThemeColor accent) =>
        ThemeColor.Contrast(accent, Ink) >= ThemeColor.Contrast(accent, ThemeColor.White) ? Ink : ThemeColor.White;

    private static bool Readable(ThemeColor accent, Dictionary<string, ThemeColor> colors, bool light) =>
        (light || accent.Luma >= 0.40)
        && ThemeColor.Contrast(accent, colors["AppBackgroundBrush"]) >= GraphicContrast
        && ThemeColor.Contrast(accent, colors["SidebarBrush"]) >= GraphicContrast
        && ThemeColor.Contrast(accent, colors["SurfaceBrush"]) >= GraphicContrast
        && ThemeColor.Contrast(accent, InkFor(accent)) >= TextContrast;
}
