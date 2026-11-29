using System.Text.RegularExpressions;

namespace Friday.Core;

/// <summary>"Geri al", "geri getir", "son değişikliklerin neler" (bkz. <see cref="UndoLog"/>).</summary>
public static partial class QuickIntents
{
    private static QuickCommand? Undo(string sentence) =>
        UndoRequest().IsMatch(sentence) ? Command("geri_al", ("islem", "geri_al"))
        // "10 dakika sonra haber ver" → "onu iptal et": az önce yapılan değişiklik geri alınır (yalnızca son birkaç dakikadaysa).
        : JustNowCancel().IsMatch(sentence) ? Command("geri_al", ("islem", "yeni"))
        // "Onu sil" neyin silineceğini söylemez: son konuşulan şey bilinmiyorsa Friday sorar (bkz. FollowUp.PronounDelete).
        // Eskiden model tahmin ediyordu ve bir keresinde alakasız bir işi sildi.
        : FollowUp.IsPronounDelete(sentence) ? Command("belirsiz_sil")
        // "Yarın 9'da dişçiyi hatırlat" → "hayır 10'da": az önce kurulan hatırlatmanın saati düzeltilir.
        : TimeCorrection().Match(sentence) is { Success: true } fix ? Command("hatirlatici", ("islem", "duzelt"), ("zaman", fix.Groups["when"].Value.Trim()))
        : RedoRequest().IsMatch(sentence) ? Command("geri_al", ("islem", "geri_getir"))
        : ChangesQuestion().IsMatch(sentence) ? Command("geri_al", ("islem", "liste"))
        : CorrectionsReset().IsMatch(sentence) ? Command("duzeltme", ("islem", "sifirla"))
        : CorrectionsList().IsMatch(sentence) ? Command("duzeltme", ("islem", "listele"))
        : DayShapeQuestion().IsMatch(sentence) ? Command("aktif_saatler")
        : null;

    [GeneratedRegex(@"^(?:ben )?genelde (?:saat )?(?:kaçta|ne zaman) (?:başlıyorum|bırakıyorum|bilgisayar başındayım|bilgisayarı bırakıyorum|çalışmayı bırakıyorum|günü bitiriyorum|yatıyorum)$|^günüm genelde (?:ne zaman|kaçta) (?:bitiyor|başlıyor)$|^(?:günlük ritmim|aktif saatlerim|bilgisayar başında olduğum saatler|çalışma saatlerim) (?:ne|neler|nasıl|ne öğrendin)$|^hangi saatlerde bilgisayar başındayım$")]
    private static partial Regex DayShapeQuestion();

    [GeneratedRegex(@"^(?:(?:onu|bunu|şunu) (?:iptal et|geri al)|iptal et|vazgeçtim|boş ver(?: onu)?|boşver(?: onu)?|onu istemiyorum|(?:hayır )?(?:onu|o) değil|yanlış (?:oldu|iş|olan)|yanlışını (?:yaptın|kapattın|sildin))$")]
    private static partial Regex JustNowCancel();

    [GeneratedRegex(@"^(?:hayır|yok|pardon|yanlış(?: oldu)?|düzeltiyorum)[,]? (?:saat )?(?<when>(?:(?:yarın|bugün|akşam|sabah|öğlen|gece) )?(?:\d{1,2}(?::\d{2})?|bir|iki|üç|dört|beş|altı|yedi|sekiz|dokuz|on|on bir|on iki)(?:\.\d{2})?['’]?(?:da|de|ta|te|ya|ye|a|e))(?: olsun| olacak| olmalı| kur)?$")]
    private static partial Regex TimeCorrection();

    [GeneratedRegex(@"^(?:öğrendiğin |bütün )?düzeltmeleri (?:unut|sıfırla|sil|temizle)$")]
    private static partial Regex CorrectionsReset();

    [GeneratedRegex(@"^(?:öğrendiğin )?düzeltmeler(?:in)? (?:neler|ne)$|^(?:öğrendiğin )?düzeltmeleri (?:say|söyle|göster)$|^hangi sözleri komut sanmıyorsun$")]
    private static partial Regex CorrectionsList();

    [GeneratedRegex(@"^(?:(?:hayır|yanlış oldu|yanlışlıkla oldu|vazgeçtim|dur),? )?(?:(?:son |az önce |demin |az önceki |deminki )?(?:yaptığını|yaptığın şeyi|yaptığın değişikliği|son işlemi|son değişikliği|eklediğini|kaydettiğini|değiştirdiğini|sildiğini|onu|bunu|şunu|hepsini) )?geri (?:al|alır mısın|alsana|alabilir misin)$")]
    private static partial Regex UndoRequest();

    [GeneratedRegex(@"^(?:geri aldığını|onu|bunu)? ?(?:geri getir|geri getirir misin|yeniden yap|tekrar uygula)$|^geri almayı geri al$|^geri aldığını geri al$")]
    private static partial Regex RedoRequest();

    [GeneratedRegex(@"^(?:son )?(?:yaptığın )?(?:değişiklikler(?:in)?|değişiklikleri) (?:neler|ne|say|söyle|göster)$|^(?:son olarak |bugün |az önce )?(?:kayıtlarımda )?neleri değiştirdin$|^son yaptıkların(?:ı)? (?:neler|say|söyle)$|^ne(?:leri)? (?:değiştirdin|kaydettin)$")]
    private static partial Regex ChangesQuestion();
}
