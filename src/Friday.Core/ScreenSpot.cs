using System.Text.RegularExpressions;

namespace Friday.Core;

/// <summary>"Bana göster": ekranda çerçeveyle işaretlenecek alan (fiziksel piksel) ve üstüne yazılacak ad.</summary>
public sealed record ScreenSpot(double X, double Y, double Width, double Height, string Label)
{
    /// <summary>Öğenin pencere içindeki yeri: "pencerenin sağ üstünde", "pencerenin ortasında", "pencerenin alt ortasında".</summary>
    public string Where(double windowX, double windowY, double windowWidth, double windowHeight)
    {
        if (windowWidth <= 0 || windowHeight <= 0)
        {
            return "";
        }

        var across = (X + Width / 2 - windowX) / windowWidth;
        var down = (Y + Height / 2 - windowY) / windowHeight;
        var side = across < 0.34 ? "sol" : across > 0.66 ? "sağ" : "";
        var level = down < 0.34 ? "üst" : down > 0.66 ? "alt" : "";
        return (side, level) switch
        {
            ("", "") => "pencerenin ortasında",
            ("", "üst") => "pencerenin üst ortasında",
            ("", _) => "pencerenin alt ortasında",
            (_, "") => $"pencerenin {side} tarafında",
            (_, "üst") => $"pencerenin {side} üstünde",
            _ => $"pencerenin {side} altında"
        };
    }
}

/// <summary>
/// Öndeki pencerenin erişilebilirlik ağacından okunan yazı soruyu cevaplamaya yeter mi? Yeterse görme modeli (yüklenip
/// okuması ~1 dakika) hiç yüklenmez; pencere yazısı bir saniyenin altında okunur.
/// </summary>
public static partial class ScreenText
{
    /// <summary>En az birkaç cümlelik gerçek yazı: yalnızca düğme adlarından oluşan kısa listeler sayılmaz.</summary>
    public static bool IsUseful(string text) =>
        text.Length >= 120 && Word().Count(text) >= 15;

    /// <summary>Soru görüntünün kendisini mi soruyor (resim, renk, grafik)? O zaman yazı yetmez, görme modeli gerekir.</summary>
    public static bool NeedsPicture(string question) => Picture().IsMatch(question.ToLower(System.Globalization.CultureInfo.GetCultureInfo("tr-TR")));

    [GeneratedRegex(@"\p{L}{3,}")]
    private static partial Regex Word();

    [GeneratedRegex(@"resim|fotoğraf|foto\b|görsel|görüntü|renk|grafik|çizim|logo|simge|ikon|yüz|kişi|nasıl görünüyor|tasarım|düzen")]
    private static partial Regex Picture();
}
