using Friday.Core;

namespace Friday.UnitTests;

/// <summary>Renk paleti: her temada ve her vurgu renginde yazılar okunur, vurgu zeminde seçilir.</summary>
public sealed class ThemePaletteTests
{
    /// <summary>Ayarlardaki hazır vurgular ve Windows'tan gelebilecek zor renkler (mavi, grafit, lacivert, sarı, beyaz, siyah).</summary>
    public static TheoryData<bool, string> Accents()
    {
        var data = new TheoryData<bool, string>();
        foreach (var light in new[] { true, false })
        {
            foreach (var hex in new[] { "#FF8A5B", "#F2CC8F", "#7FD4B0", "#6FB7FF", "#B9A8FF", "#FF7EB6", "#0078D4", "#6B6B6B", "#1F2A44", "#FFD700", "#FFFFFF", "#000000", "#2F6FD6" })
            {
                data.Add(light, hex);
            }
        }

        return data;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EveryTextColorIsReadableOnEveryGround(bool light)
    {
        var palette = ThemePalette.Create(light, ThemePalette.FallbackAccent);
        foreach (var text in ThemePalette.TextColors)
        {
            foreach (var ground in ThemePalette.Grounds)
            {
                var ratio = ThemeColor.Contrast(palette[text], palette[ground]);
                Assert.True(ratio >= ThemePalette.TextContrast, $"{(light ? "açık" : "koyu")}: {text} {ground} üstünde {ratio:0.00}:1");
            }
        }
    }

    [Theory]
    [MemberData(nameof(Accents))]
    public void AccentStandsOutAndItsLabelReads(bool light, string hex)
    {
        var palette = ThemePalette.Create(light, ThemeColor.Parse(hex)!.Value);
        foreach (var ground in new[] { "AppBackgroundBrush", "SidebarBrush", "SurfaceBrush" })
        {
            var ratio = ThemeColor.Contrast(palette.Accent, palette[ground]);
            Assert.True(ratio >= ThemePalette.GraphicContrast, $"{hex} vurgusu {ground} üstünde {ratio:0.00}:1");
        }

        var label = ThemeColor.Contrast(palette["AccentInkBrush"], palette.Accent);
        Assert.True(label >= ThemePalette.TextContrast, $"{hex} vurgusundaki düğme yazısı {label:0.00}:1");
        Assert.Equal(palette.Accent, palette["FocusBrush"]);
    }

    [Theory]
    [MemberData(nameof(Accents))]
    public void AccentTextReadsOnPageAndOnSoftAccent(bool light, string hex)
    {
        var palette = ThemePalette.Create(light, ThemeColor.Parse(hex)!.Value);
        var background = palette["AppBackgroundBrush"];
        var soft = palette["AccentSoftBrush"].Over(background);
        Assert.True(ThemeColor.Contrast(palette["AccentTextBrush"], background) >= ThemePalette.TextContrast);
        Assert.True(ThemeColor.Contrast(palette["AccentTextBrush"], soft) >= ThemePalette.TextContrast);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DangerButtonLabelReads(bool light)
    {
        var palette = ThemePalette.Create(light, ThemePalette.FallbackAccent);
        Assert.True(ThemeColor.Contrast(palette["DangerInkBrush"], palette["DangerBrush"]) >= ThemePalette.TextContrast);
    }

    [Fact]
    public void GraphiteAccentBecomesInkOrPaper()
    {
        // Renksiz Windows vurgusu açık temada mürekkebe doğru koyulaşır, koyu temada açık kâğıt olur (çamurlu gri düğme olmaz).
        var light = ThemePalette.Create(true, ThemeColor.Rgb(0x6B6B6B)).Accent;
        Assert.True(light.Luma < 0.35, light.ToString());
        Assert.True(ThemeColor.Contrast(light, ThemeColor.White) >= 7, light.ToString());
        Assert.Equal(ThemeColor.Rgb(0xDAD6CF), ThemePalette.Create(false, ThemeColor.Rgb(0x6B6B6B)).Accent);
    }

    [Fact]
    public void ReadableAccentKeepsItsColor()
    {
        // Zaten okunan bir vurgu (Windows mavisi, açık tema) değiştirilmez.
        Assert.Equal(ThemeColor.Rgb(0x0078D4), ThemePalette.Create(true, ThemeColor.Rgb(0x0078D4)).Accent);
    }

    [Fact]
    public void ParsesHexAndRejectsOthers()
    {
        Assert.Equal(ThemeColor.Rgb(0xFF8A5B), ThemeColor.Parse("#FF8A5B"));
        Assert.Equal(ThemeColor.Rgb(0xFF8A5B), ThemeColor.Parse("ff8a5b"));
        Assert.Null(ThemeColor.Parse("sistem"));
        Assert.Null(ThemeColor.Parse("#FFF"));
        Assert.Equal("#FF8A5B", ThemeColor.Rgb(0xFF8A5B).ToString());
    }

    [Fact]
    public void TranslucentColorIsBlendedOverItsGround()
    {
        var half = ThemeColor.Argb(0x80, 0xFFFFFF).Over(ThemeColor.Black);
        Assert.InRange(half.R, 127, 129);
        Assert.Equal(21, ThemeColor.Contrast(ThemeColor.White, ThemeColor.Black), 3);
    }
}
