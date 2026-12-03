using System.Text.RegularExpressions;

namespace Friday.Core;

/// <summary>
/// Telefona gönder: "bunu telefonuma gönder", "bu sayfayı telefona at", "kopyaladığım linki telefona gönder",
/// "panodakini telefonuma yolla", "son indirdiğim dosyayı telefona gönder".
/// </summary>
public static partial class QuickIntents
{
    private static QuickCommand? PhoneSend(string sentence)
    {
        if (ToPhone().Match(sentence) is not { Success: true } match)
        {
            return null;
        }

        var what = match.Groups["x"].Value.Trim();
        var source = PhoneClipboard().IsMatch(what) ? "pano"
            : PhoneDownload().IsMatch(what) ? "indirilen"
            : what.Length == 0 || PhoneFront().IsMatch(what) ? "on"
            : null;
        return source is null ? null : Command("telefona_gonder", ("ne", source));
    }

    [GeneratedRegex(@"^(?<x>.*?) ?telefon(?:a|uma|umuza|uma bir)? (?:gönder|at|yolla|aktar|ilet|geçir|paylaş|ver)\w*$")]
    private static partial Regex ToPhone();

    [GeneratedRegex(@"\b(?:kopyala\w*|pano\w*)\b")]
    private static partial Regex PhoneClipboard();

    [GeneratedRegex(@"\bindir\w*\b")]
    private static partial Regex PhoneDownload();

    [GeneratedRegex(@"^(?:bunu|şunu|onu|bu|şu|açık|öndeki|önümdeki|ekrandaki)(?: (?:dosya|belge|sayfa|site|link|bağlantı|pdf|resim|fotoğraf|görsel|adres|video|sunum|tablo)\w*)?$|^(?:dosyayı|belgeyi|sayfayı|linki|bağlantıyı|adresi|siteyi)$")]
    private static partial Regex PhoneFront();
}
