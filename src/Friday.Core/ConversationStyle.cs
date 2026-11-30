using System.Globalization;
using System.Text.RegularExpressions;

namespace Friday.Core;

/// <summary>Sorunun türüne göre küçük kararlar: düşünme adımı gerekir mi?</summary>
public static partial class ConversationStyle
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>
    /// Araç gerektirmeyen konuşma: selamlaşma, teşekkür, hal hatır, espri ve fıkra, Friday'in kendisi ya da kullanıcı
    /// hakkında bildikleri. Model bunlarda doğrudan cevap verir; düşünme adımı 1–6 sn boşa gidiyordu. Bir istek ya da
    /// bilgi sorusu içeren her şey (ör. "merhaba, hava nasıl") sohbet sayılmaz.
    /// </summary>
    public static bool IsSmallTalk(string text)
    {
        var sentence = Spaces().Replace(Punctuation().Replace(text.ToLower(Turkish), " "), " ").Trim();
        if (sentence.Length is 0 or > 90)
        {
            return false;
        }

        return Greeting().IsMatch(sentence)
               || ((Playful().IsMatch(sentence) || AboutUser().IsMatch(sentence)) && !NeedsTool().IsMatch(sentence));
    }

    /// <summary>
    /// İstek bir işin yanında ayrıca bir şey soruyor mu ("hatırlatıcıya ekle ve ne kadar para götürmem lazım söyle",
    /// "kahveye 80 lira harcadım, bu ay toplam ne kadar oldu")? O zaman kayıt aracının onay cümlesi okunup tur bitirilmez;
    /// model sorunun cevabını da söyler. Ölçümde para sorusu hiç cevaplanmıyordu. Birden çok kayıt isteyen sözler ("her ders
    /// için hatırlatma kur", "hepsini ekle", "ikisini de") de sayılır: model ilk turda tek çağrı yapınca onay okunup tur
    /// bitiyor, öteki dersler kurulmuyordu.
    /// </summary>
    public static bool AsksAlso(string request)
    {
        var text = request.ToLower(Turkish);
        // "İlaç saatlerimi kur: sabah 9, öğlen 1, akşam 9": birden çok saat birden çok kayıttır.
        return Question().IsMatch(text) || Several().IsMatch(text) || Clock().Count(text) >= 2;
    }

    [GeneratedRegex(@"\b(?:ne kadar|kaç|kaçta|ne zaman|nerede|neden|niye|nasıl|hangi|kim|kimin)\b")]
    private static partial Regex Question();

    [GeneratedRegex(@"\b(?:(?:sabah|öğlen|öğle|akşam|gece|saat) \d{1,2}\b|\d{1,2}[:.]\d{2}\b)")]
    private static partial Regex Clock();

    [GeneratedRegex(@"\b(?:her (?:biri|birini|birine|ders|gün|madde|iş|toplantı)|hepsi|hepsini|hepsine|tümünü|tamamını|ikisini|üçünü|dördünü)")]
    private static partial Regex Several();

    /// <summary>
    /// Kısa, bir önceki cevaba dönük soru mu? ("ilki nerede", "ikincisi ne kadar", "orası uzak mı", "bunlardan hangisi
    /// ucuz"). Bu sorulara günün durumu ve kişisel kayıtlar eklenmez: model "ilki"ni son cevabındaki liste yerine durum
    /// satırındaki işlere bağlayıp "Kirayı ödemen gerekiyor" diyebiliyordu.
    /// </summary>
    public static bool RefersToLastAnswer(string text)
    {
        var sentence = Spaces().Replace(Punctuation().Replace(text.ToLower(Turkish), " "), " ").Trim();
        return sentence.Length > 0 && sentence.Split(' ').Length <= 6 && (BackReference().IsMatch(sentence) || SubjectlessPast().IsMatch(sentence) || TextWork().IsMatch(sentence));
    }

    /// <summary>
    /// Yapay zekâ kalıbı kapanış cümlesi mi? ("Başka bir şeye ihtiyacın var mı?", "Size nasıl yardımcı olabilirim?",
    /// "Yardımcı olmak için buradayım.") Talimata rağmen model ara sıra ekliyor; okunmadan ayıklanır.
    /// </summary>
    public static bool IsFiller(string sentence) => Filler().IsMatch(sentence.Trim().ToLower(Turkish));

    /// <summary>Metinden kalıp cümleleri çıkarır; hepsi kalıpsa metni olduğu gibi bırakır.</summary>
    public static string RemoveFiller(string text)
    {
        var sentences = SentenceEnd().Split(text.Trim()).Where(sentence => sentence.Length > 0).ToList();
        var kept = sentences.Where(sentence => !IsFiller(sentence)).ToList();
        return kept.Count == 0 || kept.Count == sentences.Count ? text.Trim() : string.Join(" ", kept);
    }

    [GeneratedRegex(@"(?<=[.!?])\s+")]
    private static partial Regex SentenceEnd();

    [GeneratedRegex(@"^(?:peki,? |o zaman,? |şimdi,? |bugün )?(?:(?:sana|size) (?:başka )?(?:nasıl|ne konuda|hangi konuda) yardımcı olabilirim|başka (?:bir )?(?:şey(?:e|ler)?|konu(?:da|ya)?|sorun)(?: için)? (?:ihtiyacın|ihtiyacınız|yardımcı|var mı|sormak)|(?:başka )?bir şeye ihtiyacın(?:ız)? (?:var mı|olursa)|(?:sana |size )?yardımcı olmak için (?:her zaman )?buradayım|(?:her zaman )?emrindeyim|başka bir isteğin var mı|ben (?:sadece )?bir yapay zek[aâ]|(?:bir yapay zek[aâ] olarak )?(?:benim )?duygularım yok)[^.!?]*[.!?]?$")]
    private static partial Regex Filler();

    [GeneratedRegex(@"[.,!?;:'’""]+")]
    private static partial Regex Punctuation();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"^(?:(?:hey |selam |merhaba )?friday ?)?(?:merhaba|selam|selamlar|hey|günaydın|iyi akşamlar|iyi geceler|iyi günler|tünaydın|naber|ne haber|nasılsın|iyi misin|nasıl gidiyor|keyfin nasıl|teşekkürler|teşekkür ederim|çok teşekkürler|sağ ol|sağol|sağ olasın|eyvallah|eline sağlık|harikasın|süpersin|aferin|çok iyi|güzel|tamam|anladım|görüşürüz|hoşça kal|kendine iyi bak|kimsin|sen kimsin|adın ne|ne yapabilirsin|neler yapabilirsin|seni seviyorum|canım sıkıldı|sıkıldım|yoruldum|mutluyum|üzgünüm)(?: (?:friday|dostum|kanka|ya|bakalım|o zaman))*(?: (?:sen nasılsın|nasılsın|naber))?$")]
    private static partial Regex Greeting();

    [GeneratedRegex(@"\b(?:espri|fıkra|şaka|bilmece|tekerleme|kafiye|şiir|hikaye|masal|beni güldür|motive et|moral ver)")]
    private static partial Regex Playful();

    [GeneratedRegex(@"\b(?:benim hakkımda|hakkımda ne|beni ne kadar tanıyorsun|beni tanıyor musun|neleri hatırlıyorsun|ne hatırlıyorsun|bana kendini tanıt|kendini tanıt)")]
    private static partial Regex AboutUser();

    /// <summary>Espri isteğinde bile bir iş varsa (ör. "espri yap ve not defterini aç") düşünme açık kalır.</summary>
    [GeneratedRegex(@"\b(?:aç|kapat|ara|bul|oku|yaz|kaydet|hatırla|unut|hava|saat|ekran|pano|dosya|internet|haber|kur|çevir|özetle)\b")]
    private static partial Regex NeedsTool();

    [GeneratedRegex(@"(?:^| )(?:ilki|ilkini|ilkinin|ilkine|birincisi|birincisini|ikincisi|ikincisini|ikincisinin|üçüncüsü|üçüncüsünü|üçüncüsünün|sonuncusu|sonuncusunu|sonuncusunun|ortadaki|orası|oranın|oraya|orada|oradan|bunlardan|onlardan|hangisi|hangisini)(?: |$)")]
    private static partial Regex BackReference();

    /// <summary>
    /// Az önceki metne dönük metin işi ("bunu türkçe özetle", "şunu kısalt"): gündem ve kişisel kayıtlar eklenince model
    /// İngilizce bir toplantı notunu özetlemek yerine kirayı ve Mert'i aramayı sayıyordu.
    /// </summary>
    [GeneratedRegex(@"(?:^| )(?:bunu|şunu|onu|bunları|onları|yukarıdakini|metni|yazıyı)(?: [a-zçğıöşü]+)? (?:özetle|özetler|özetlesene|çevir|çevirir|çevirsene|kısalt|açıkla|tercüme)")]
    private static partial Regex TextWork();

    // Öznesiz geçmiş zaman sorusu son cevaptaki şeyi sorar: "saat kaçtaydı", "peki ne zamandı". Durum satırındaki şu anki
    // saat eklenince model "Saat 21:42'ydi" diyordu.
    [GeneratedRegex(@"^(?:peki |o |ve )?(?:saat )?(?:kaçtaydı|kaçtaymış|kaçtaydı ki|ne zamandı|ne zamanmış|hangi gündü|hangi gündeymiş|hangi gündeydi|neredeydi|neredeymiş)$")]
    private static partial Regex SubjectlessPast();
}
