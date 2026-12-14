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
        return Mentions(said);
    }

    /// <summary>
    /// Sözcük sırasına bakılmaz: "en sevdiğim", bir yer sözü (yere, yerini, kısmına…) ve bir eylem (sar, aç, çal…) olmalı;
    /// geri kalan sözcükler yalnızca "bu şarkıyı", "Friday", "mısın" gibi dolgu olabilir. Eskiden "Bu şarkıyı en sevdiğim
    /// yere sarar mısın?" baştaki "bu" yüzünden tanınmıyordu.
    /// </summary>
    private static bool Mentions(string said)
    {
        var words = said.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        bool favorite = false, place = false, action = false;
        for (var index = 0; index < words.Length; index++)
        {
            var word = words[index];
            if (word == "en" && index + 1 < words.Length && Beloved().IsMatch(words[index + 1]))
            {
                favorite = true;
                index++;
            }
            else if (Place().IsMatch(word))
            {
                place = true;
            }
            else if (Action().IsMatch(word))
            {
                action = true;
            }
            else if (!MarkFiller().IsMatch(word))
            {
                return false;
            }
        }

        return favorite && place && action;
    }

    [GeneratedRegex(@"^sevdi[ğk]im$")]
    private static partial Regex Beloved();

    [GeneratedRegex(@"^(?:yer\p{L}*|kısım\p{L}*|kısm\p{L}*|bölüm\p{L}*|an|anı|ana|anına|anından)$")]
    private static partial Regex Place();

    [GeneratedRegex(@"^(?:sar|geç|atla|git|götür|aç|çal|oynat|başlat|gel)\p{L}*$")]
    private static partial Regex Action();

    [GeneratedRegex(@"^(?:bu|şu|o|şarkı\p{L}*|video\p{L}*|parça\p{L}*|müzi\p{L}*|klib\p{L}*|lütfen|bana|mısın|misin|musun|müsün|mi|mı|geri|direkt|direk|hemen|şimdi|doğru|kadar|de|da|bir)$")]
    private static partial Regex MarkFiller();

    [GeneratedRegex(@"[?&]t=(\d+)")]
    private static partial Regex Seconds();

    [GeneratedRegex(@"^(?:hey )?friday |(?: friday)$")]
    private static partial Regex Address();

    [GeneratedRegex(@"[.,!?…""'’]")]
    private static partial Regex Punctuation();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
