using System.Text.RegularExpressions;

namespace Friday.Core;

public static partial class QuickIntents
{
    /// <summary>
    /// "Patronum Ahmet Bey'e yarın izin istediğimi … anlatan uzun ve resmi bir e-posta taslağı hazırla": alıcı ve anlatılacaklar
    /// doğrudan taslak aracına gider, metni yazma köprüsü yazar. Dil modeli bu istekte sık sık gizlice düşünüp 35-50 sn
    /// sürüyor, bazen de "yapamadım" diyordu; aracın tek işi zaten bu ikisini iletmek.
    /// </summary>
    private static QuickCommand? Email(string sentence)
    {
        if (EmailRequest().Match(sentence) is not { Success: true } match)
        {
            return null;
        }

        var to = match.Groups["to"].Value.Trim();
        var style = match.Groups["style"].Value.Trim();
        var what = $"{match.Groups["what"].Value.Trim()} {match.Groups["verb"].Value}{(style.Length > 0 ? $" ({style} bir e-posta)" : "")}";
        return to.Length < 2 || what.Split(' ').Length < 2
            ? null
            : Command("eposta_taslagi", ("alici", to), ("konu", ""), ("istek", what));
    }

    /// <summary>"Her sabah bilgisayarı açınca havayı, takvimi ve hatırlatmaları söyle": cümleden kalıcı rutin (bkz. RoutineSentence).</summary>
    private static QuickCommand? RoutineCreate(string sentence) => RoutineSentence.Parse(sentence) is { } plan
        ? Command("rutin_olustur", ("ad", plan.Name), ("adimlar", string.Join("|", plan.Steps)), ("zaman", plan.Schedule))
        : null;

    /// <summary>"İndirilenlerdeki PDF'leri aylara göre klasörle": türe, aya ya da adı söylenen klasöre göre düzenleme (bkz. FileTidy).</summary>
    private static QuickCommand? Tidy(string sentence) => FileTidy.Parse(sentence) is { } request
        ? Command("dosya_duzenle", ("yer", request.Place), ("tur", request.Kind ?? ""), ("aylik", request.ByMonth ? "evet" : ""), ("hedef", request.Target ?? ""))
        : null;

    /// <summary>"Kopya dosyaları bul", "indirilenlerdeki aynı dosyaları temizle", "masaüstünde çift dosya var mı".</summary>
    [GeneratedRegex(@"^(?:(?<p>indirilenler|masaüstü|masaüstüm)\p{L}* )?(?:kopya|aynı|tekrar eden|çift|mükerrer) dosya(?:lar|ları|larımı)?(?: var mı| bul| temizle| sil| göster|ı bul|ları bul|ları temizle|ları sil)?$")]
    private static partial Regex DuplicateRequest();

    /// <summary>"Ben yokken ne geldi", "bildirimlerimi özetle", "kaçırdığım bildirimler neler".</summary>
    [GeneratedRegex(@"^(?:ben )?(?:yokken|ortalıkta yokken|uzaktayken) (?:ne|neler|hangi bildirimler|bildirim) (?:geldi|gelmiş|var)(?: mi| mı)?$|^(?:ben yokken )?(?:bildirimlerimi|bildirimleri) (?:özetle|oku|söyle|göster)$|^(?:kaçırdığım|gelen|yeni) bildirimler(?:im)?(?: neler| ne| var mı)?$|^bildirim (?:geldi|var) mı$")]
    private static partial Regex NotificationQuestion();

    private static QuickCommand? ReadAloudCommand(string sentence) =>
        ReadAloudStart().IsMatch(sentence) ? Command("sesli_oku", ("islem", "basla"))
        : ReadAloudMore().IsMatch(sentence) ? Command("sesli_oku", ("islem", "devam"))
        : null;

    /// <summary>"Bu makaleyi bana oku", "bu sayfayı sesli oku", "şu belgeyi okur musun".</summary>
    [GeneratedRegex(@"^(?:bu |şu )?(?:makaleyi|sayfayı|yazıyı|belgeyi|metni|pdf'i|pdfi|haberi|bunu|şunu) (?:bana )?(?:sesli |yüksek sesle )?(?:oku|okur musun|okusana|okuyabilir misin)$")]
    private static partial Regex ReadAloudStart();

    /// <summary>"Okumaya devam (et)", "kaldığın yerden oku" ("devam et" tek başına odağı sürdürür).</summary>
    [GeneratedRegex(@"^(?:okumaya devam(?: et)?|kaldığın yerden oku|kaldığın yerden okumaya devam et|devamını oku)$")]
    private static partial Regex ReadAloudMore();

    [GeneratedRegex(@"^(?<to>[\p{L} ]{2,40}?)['’]?(?:ye|ya|ne|na|e|a) (?<what>.+?) (?<verb>anlatan|içeren|isteyen|soran|bildiren|hakkında|ile ilgili)(?<style>(?: (?:uzun|kısa|resmi|kibar|samimi|ve))*) (?:bir )?(?:e-posta|eposta|e posta|mail)(?: taslağı)? (?:hazırla|yaz|oluştur|taslağı hazırla|taslağı oluştur)$")]
    private static partial Regex EmailRequest();
}
