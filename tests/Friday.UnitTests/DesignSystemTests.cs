using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Friday.UnitTests;

/// <summary>
/// Masaüstü arayüzünün tasarım kuralları, sayfa XAML'i okunarak denetlenir. Yazı boyu ve köşe yarıçapı yalnızca
/// Themes/Tokens.xaml'deki ölçülerden gelir; hiçbir kontrol klavye odağını gizlemez; yalnızca simgeden oluşan düğmenin ve
/// her giriş kutusunun ekran okuyucunun okuyacağı bir adı vardır. Yeni bir sayfa bu kuralları bozarsa test hangi dosyanın
/// hangi satırı olduğunu söyler.
/// </summary>
public sealed partial class DesignSystemTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace Local = "clr-namespace:Friday.Desktop";
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";

    /// <summary>Masaüstü arayüzü sayfaları (Themes klasörü ölçülerin kendisidir, denetlenmez).</summary>
    private static string[] Pages()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Friday.slnx")))
        {
            folder = folder.Parent;
        }

        Assert.NotNull(folder);
        return Directory.GetFiles(Path.Combine(folder.FullName, "src", "Friday.Desktop"), "*.xaml");
    }

    private static IEnumerable<(string File, int Line, string Text)> Lines() =>
        Pages().SelectMany(page => File.ReadAllLines(page).Select((text, index) => (Path.GetFileName(page), index + 1, text)));

    private static IEnumerable<(string File, XElement Element)> Elements() =>
        Pages().SelectMany(page => XDocument.Load(page, LoadOptions.SetLineInfo).Descendants().Select(element => (Path.GetFileName(page), element)));

    private static string Where(string file, XElement element) =>
        $"{file}:{((System.Xml.IXmlLineInfo)element).LineNumber} <{element.Name.LocalName}>";

    [Fact]
    public void PagesTakeFontSizesFromTheTypeScale()
    {
        var raw = Lines()
            .Where(line => RawFontSize().IsMatch(line.Text))
            .Select(line => $"{line.File}:{line.Line}: {line.Text.Trim()}")
            .ToList();
        Assert.True(raw.Count == 0, "Sayı olarak yazı boyu (Tokens.xaml'deki TextBody, IconS… kullanılmalı):\n" + string.Join('\n', raw));
    }

    /// <summary>
    /// Kutu ve kontrol köşeleri RadiusSmall / RadiusControl / RadiusContainer'dan gelir. Kendi geometrisi olanlar serbest:
    /// ince çubuk ve işaret uçları (3 pikseli geçmez) ve daireler (yarıçap, eşit eni ve boyunun yarısı). Masaüstünün
    /// üstündeki HUD kendi kapsül biçimini taşır.
    /// </summary>
    [Fact]
    public void ContainersTakeCornersFromTheScale()
    {
        var raw = new List<string>();
        foreach (var (file, element) in Elements().Where(item => item.File != "HudView.xaml"))
        {
            if (element.Attribute("CornerRadius")?.Value is not { } value || value.StartsWith('{'))
            {
                continue;
            }

            var radii = value.Split(',').Select(part => double.Parse(part, CultureInfo.InvariantCulture)).ToList();
            var width = element.Attribute("Width")?.Value;
            var circle = width is not null && width == element.Attribute("Height")?.Value
                && double.TryParse(width, NumberStyles.Float, CultureInfo.InvariantCulture, out var size) && radii.All(radius => radius * 2 == size);
            if (radii.Max() > 3 && !circle)
            {
                raw.Add($"{Where(file, element)} CornerRadius=\"{value}\"");
            }
        }

        Assert.True(raw.Count == 0, "Ölçü dışı köşe (Tokens.xaml'deki Radius… kullanılmalı):\n" + string.Join('\n', raw));
    }

    /// <summary>
    /// Vurgu rengi (AccentBrush) dolgu ve simge içindir; açık temada ve açık vurgularda küçük yazı onunla okunmuyordu.
    /// Yazı, okunurluğu hesaplanmış AccentTextBrush'la boyanır.
    /// </summary>
    [Fact]
    public void AccentColoredTextUsesTheReadableAccent()
    {
        const string accent = "{DynamicResource AccentBrush}";
        const string icon = "{StaticResource Icon}";
        var faint = new List<string>();
        foreach (var page in Pages())
        {
            var file = Path.GetFileName(page);
            var elements = XDocument.Load(page, LoadOptions.SetLineInfo).Descendants().ToList();
            var named = elements.Where(element => element.Attribute(Xaml + "Name") is not null)
                .GroupBy(element => element.Attribute(Xaml + "Name")!.Value)
                .ToDictionary(group => group.Key, group => group.ToList());
            bool IsText(XElement element) => element.Name == Presentation + "TextBlock" && element.Attribute("Style")?.Value != icon;

            foreach (var element in elements)
            {
                if (IsText(element) && element.Attribute("Foreground")?.Value == accent)
                {
                    faint.Add(Where(file, element));
                }

                if (element.Name == Presentation + "Setter" && element.Attribute("Property")?.Value == "Foreground" && element.Attribute("Value")?.Value == accent
                    && element.Attribute("TargetName")?.Value is { } target && named.TryGetValue(target, out var targets) && targets.Any(IsText))
                {
                    faint.Add(Where(file, element) + " → " + target);
                }
            }
        }

        Assert.True(faint.Count == 0, "Vurgu renginde yazı (AccentTextBrush kullanılmalı):\n" + string.Join('\n', faint));
    }

    [Fact]
    public void NothingHidesKeyboardFocus()
    {
        var hidden = Lines()
            .Where(line => line.Text.Contains("FocusVisualStyle", StringComparison.Ordinal) && line.Text.Contains("{x:Null}", StringComparison.Ordinal))
            .Select(line => $"{line.File}:{line.Line}: {line.Text.Trim()}")
            .ToList();
        Assert.True(hidden.Count == 0, "Klavye odağını gizleyen stil (FocusRing kullanılmalı):\n" + string.Join('\n', hidden));
    }

    /// <summary>
    /// Yalnızca simgeden oluşan düğme: IconButton stili ipucu yazısını ad olarak verir; başka stildeki simge düğmesinin
    /// kendi AutomationProperties.Name'i olmalı (WPF ipucunu ad saymaz).
    /// </summary>
    [Fact]
    public void IconOnlyButtonsHaveAName()
    {
        var nameless = new List<string>();
        foreach (var (file, button) in Elements().Where(item => item.Element.Name == Presentation + "Button"))
        {
            var content = button.Elements().Where(child => !child.Name.LocalName.Contains('.', StringComparison.Ordinal)).ToList();
            var iconOnly = content is [{ } only] && only.Name == Presentation + "TextBlock"
                && only.Attribute("Style")?.Value == "{StaticResource Icon}";
            var iconStyle = button.Attribute("Style")?.Value == "{StaticResource IconButton}"
                || button.Element(Presentation + "Button.Style")?.Elements().Any(style => style.Attribute("BasedOn")?.Value == "{StaticResource IconButton}") == true;
            var tooltip = button.Attribute("ToolTip") is not null || button.Element(Presentation + "Button.ToolTip") is not null;
            var named = button.Attribute("AutomationProperties.Name") is not null || (iconStyle && tooltip);
            if (iconOnly && !named)
            {
                nameless.Add(Where(file, button));
            }
        }

        Assert.True(nameless.Count == 0, "Adı olmayan simge düğmesi:\n" + string.Join('\n', nameless));
    }

    /// <summary>Simge ve yazıdan oluşan düğme (içeriği bir panel): WPF içteki yazıyı ad olarak okumaz.</summary>
    [Fact]
    public void ButtonsWithComposedContentHaveAName()
    {
        string[] panels = ["StackPanel", "Grid", "DockPanel", "WrapPanel"];
        var nameless = Elements()
            .Where(item => item.Element.Name == Presentation + "Button" && item.Element.Attribute("AutomationProperties.Name") is null)
            .Where(item => item.Element.Elements().Where(child => !child.Name.LocalName.Contains('.', StringComparison.Ordinal)).ToList()
                is [{ } only] && panels.Any(panel => only.Name == Presentation + panel))
            .Select(item => Where(item.File, item.Element))
            .ToList();
        Assert.True(nameless.Count == 0, "İçeriği simge ve yazı olan, adı olmayan düğme:\n" + string.Join('\n', nameless));
    }

    /// <summary>Giriş kutuları ve seçenek listeleri: yanlarındaki etiket ekran okuyucuya kendiliğinden bağlanmaz.</summary>
    [Fact]
    public void EveryInputHasAnAccessibleName()
    {
        string[] inputs = ["TextBox", "PasswordBox", "ListBox", "ComboBox"];
        var nameless = Elements()
            .Where(item => inputs.Any(input => item.Element.Name == Presentation + input))
            .Where(item => item.Element.Attribute("AutomationProperties.Name") is null
                && item.Element.Attribute(Local + "Field.Placeholder") is null
                && item.Element.Attribute("AutomationProperties.LabeledBy") is null)
            .Select(item => Where(item.File, item.Element))
            .ToList();
        Assert.True(nameless.Count == 0, "Ekran okuyucunun adını okuyamadığı giriş kutusu:\n" + string.Join('\n', nameless));
    }

    [GeneratedRegex("""(FontSize="[0-9.]+")|(Property="FontSize"\s+Value="[0-9.]+")""")]
    private static partial Regex RawFontSize();
}
