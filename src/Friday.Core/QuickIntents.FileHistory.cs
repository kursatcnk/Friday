using System.Text.RegularExpressions;

namespace Friday.Core;

/// <summary>
/// Dosya zaman makinesi: "raporun dünkü halini getir", "bunun önceki halini geri yükle", "ödevin 2 saat önceki sürümü",
/// "raporun sürümlerini listele", "dosya geçmişi durumu".
/// </summary>
public static partial class QuickIntents
{
    private static QuickCommand? FileHistoryRequest(string sentence)
    {
        if (OlderVersion().Match(sentence) is { Success: true } older && older.Groups["f"].Value.Trim() is { Length: > 1 } file
            && !NotAFile().IsMatch(file))
        {
            return Command("dosya_gecmisi", ("islem", "getir"), ("dosya", file), ("zaman", older.Groups["w"].Value.Trim()));
        }

        if (VersionList().Match(sentence) is { Success: true } list && list.Groups["f"].Value.Trim() is { Length: > 1 } listed
            && !NotAFile().IsMatch(listed))
        {
            return Command("dosya_gecmisi", ("islem", "listele"), ("dosya", listed));
        }

        return FileHistoryStatus().IsMatch(sentence) ? Command("dosya_gecmisi", ("islem", "durum")) : null;
    }

    /// <summary>
    /// "X'in (dünkü|bu sabahki|2 saat önceki|önceki|eski|geçen haftaki|pazartesiki) halini/sürümünü (getir|geri yükle|aç|bul)".
    /// </summary>
    [GeneratedRegex(@"^(?<f>.+?) (?<w>(?:(?:dün|bu|geçen|evvelsi|\d+|bir|iki|üç|dört|beş|altı|yedi|sekiz|dokuz|on|yarım) )?(?:(?:saat|dakika|gün|hafta) )?[a-zçğıöşü]*(?:ki|kü)) (?:hal|sürüm|versiyon|kopya)\w*(?: (?:geri )?(?:getir|yükle|aç|bul|çıkar|ver|kurtar|göster|lazım|istiyorum|döndür)\w*)?$")]
    private static partial Regex OlderVersion();

    [GeneratedRegex(@"^(?<f>.+?) (?:eski )?(?:sürümleri|versiyonları|kopyaları|dosya geçmişi)\w* (?:listele|göster|neler|say|aç|ne|var mı)\w*$")]
    private static partial Regex VersionList();

    [GeneratedRegex(@"^(?:dosya geçmişi|zaman makinesi|dosya zaman makinesi)(?:nin|ni)? ?(?:durumu?|ne durumda|açık mı|çalışıyor mu|nasıl)?$")]
    private static partial Regex FileHistoryStatus();

    /// <summary>Hatırlatmada başta gelen gösterme sözü: "buna", "bunu", "bu sayfayı", "şu dosyaya".</summary>
    [GeneratedRegex(@"^(?<d>buna|bunu|şuna|şunu|bunlara|bunları|buraya|(?:bu|şu) (?:dosya|belge|sayfa|site|makale|video|mail|e-posta|pencere|yazı|sunum|tablo|pdf|ödev|rapor|link|bağlantı)\p{L}*) (?<r>.+)$")]
    private static partial Regex PointingLead();

    /// <summary>"benim eski halim", "dünyanın eski hali" gibi dosya olmayan sözler.</summary>
    [GeneratedRegex(@"^(?:benim|senin|onun|bizim|dünyanın|türkiye'nin|şehrin|hayatımın|ilişkimizin)$|\b(?:ben|sen|biz|siz)\b")]
    private static partial Regex NotAFile();
}
