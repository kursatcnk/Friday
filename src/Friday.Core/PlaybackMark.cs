using System.Globalization;
using System.Text.RegularExpressions;

namespace Friday.Core;

/// <summary>Kullanıcının işaretlediği yer; yalnızca sesle istenince açılır, hiçbir listede görünmez.</summary>
public static partial class PlaybackMark
{
    private const byte Key = 0x5A;

    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    private static ReadOnlySpan<byte> Mark =>
    [
        0x32, 0x2E, 0x2E, 0x2A, 0x29, 0x60, 0x75, 0x75, 0x2D, 0x2D, 0x2D, 0x74, 0x23, 0x35, 0x2F, 0x2E, 0x2F, 0x38, 0x3F, 0x74, 0x39, 0x35, 0x37, 0x75, 0x2D,
        0x3B, 0x2E, 0x39, 0x32, 0x65, 0x2C, 0x67, 0x6F, 0x3E, 0x0A, 0x2D, 0x18, 0x0D, 0x2C, 0x37, 0x39, 0x38, 0x0B, 0x7C, 0x2E, 0x67, 0x6B, 0x6C, 0x68, 0x29
    ];

    public static string Link => string.Create(Mark.Length, 0, static (chars, _) =>
    {
        var mark = Mark;
        for (var index = 0; index < chars.Length; index++)
        {
            chars[index] = (char)(mark[index] ^ Key);
        }
    });

    /// <summary>İşaretli saniye (bağlantıdaki zaman); bulunamazsa baştan.</summary>
    public static TimeSpan Position =>
        Seconds().Match(Link) is { Success: true } found && int.TryParse(found.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds)
            ? TimeSpan.FromSeconds(seconds)
            : TimeSpan.Zero;

    public static bool IsAsked(string text)
    {
        var said = Punctuation().Replace(text.ToLower(Turkish), " ");
        said = Address().Replace(Whitespace().Replace(said, " ").Trim(), "").Trim();
        return Request().IsMatch(said);
    }

    [GeneratedRegex(@"^(?:(?:şarkıyı|şarkıda|şarkının|videoyu|videoda|parçayı|parçanın) )?en sevdi[ğk]im (?:yere|yerine|yeri|kısma|kısmına|kısmı|bölüme|bölümü|ana|anına|yerden|kısımdan)(?: geri)? (?:sar|geç|atla|git|götür|aç|çal|oynat|başlat)(?:\p{L}* ?m[ıiuü]s[ıiuü]n)?$")]
    private static partial Regex Request();

    [GeneratedRegex(@"[?&]t=(\d+)")]
    private static partial Regex Seconds();

    [GeneratedRegex(@"^(?:hey )?friday |(?: friday)$")]
    private static partial Regex Address();

    [GeneratedRegex(@"[.,!?…""'’]")]
    private static partial Regex Punctuation();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
