using System.Text.RegularExpressions;

namespace Friday.Core;

/// <summary>
/// Steam kütüphanesi: "steamde güncellemem gereken oyunlar hangileri", "en çok yer kaplayan oyunlarım", "en son ne oynadım",
/// "uzun süredir oynamadığım oyunlar", "steamde hangi oyunlar yüklü". Cevap Steam'in kendi dosyalarından okunur.
/// </summary>
public static partial class QuickIntents
{
    /// <summary>"Beni duyuyor musun", "mikrofon testi", "sesim geliyor mu": hangi mikrofon, ne kadar yüksek.</summary>
    private static QuickCommand? VoiceTest(string sentence) =>
        VoiceTestRequest().IsMatch(sentence) ? Command("ses_testi") : null;

    [GeneratedRegex(@"^(?:beni (?:iyi |net )?duyuyor musun|beni duyabiliyor musun|(?:ses|mikrofon) test(?:i|i yap|ini yap)?|mikrofon(?:um)? (?:çalışıyor mu|duyuyor mu)|sesim (?:geliyor mu|duyuluyor mu|iyi mi))$")]
    private static partial Regex VoiceTestRequest();

    /// <summary>
    /// Kamera yalnızca açıkça istenince: "kameraya bak", "elimdekine bak", "elimdeki ne", "kameraya tuttuğum soruyu çöz",
    /// "bu kağıtta ne yazıyor kameradan bak". Ekran soruları ("ekrana bak") buraya girmez.
    /// </summary>
    private static QuickCommand? CameraLook(string sentence) =>
        CameraRequest().IsMatch(sentence) ? Command("kamera", ("soru", sentence)) : null;

    [GeneratedRegex(@"kamera(?:ya|dan|m(?:a|dan))\b|\belimde(?:ki)? (?:ne|neler|şey|kağıt|kağıda|kağıdı|soru|soruya|soruyu|kitap|kitaba|yazı)|\belimdekine bak|\belimde ne var|\belimdekini (?:oku|çöz|anlat|açıkla)|\bbeni görüyor musun")]
    private static partial Regex CameraRequest();

    /// <summary>"Dün gece kaçta yattım", "dün en son kaçta bilgisayar başındaydım", "bugün kaçta başladım".</summary>
    private static QuickCommand? DaySpanQuestion(string sentence) =>
        LastNight().IsMatch(sentence) ? Command("gun_araligi", ("gun", "dun"))
        : TodayStart().IsMatch(sentence) ? Command("gun_araligi", ("gun", "bugun"))
        : null;

    [GeneratedRegex(@"^dün (?:gece )?(?:kaçta (?:yattım|uyudum|bıraktım|kapattım)|en son kaçta (?:bilgisayar başındaydım|bilgisayardaydım|yattım)|kaça kadar (?:oturdum|bilgisayardaydım|bilgisayar başındaydım|oturmuşum))")]
    private static partial Regex LastNight();

    [GeneratedRegex(@"^bugün (?:bilgisayara )?(?:kaçta|saat kaçta) (?:başladım|oturdum|bilgisayar başına geçtim)")]
    private static partial Regex TodayStart();

    private static QuickCommand? Steam(string sentence)
    {
        if (!GameWord().IsMatch(sentence) || NotGameQuestion().IsMatch(sentence))
        {
            return null;
        }

        var action = sentence switch
        {
            _ when GameUpdate().IsMatch(sentence) => "guncelleme",
            _ when GameIdle().IsMatch(sentence) => "oynanmayan",
            _ when GameLast().IsMatch(sentence) => "son",
            _ when GameSize().IsMatch(sentence) => "buyuk",
            _ when GameInstalled().IsMatch(sentence) => "yuklu",
            _ => ""
        };
        return action.Length > 0 ? Command("steam", ("islem", action)) : null;
    }

    [GeneratedRegex(@"\bsteam|\boyun")]
    private static partial Regex GameWord();

    /// <summary>Masa düzeni ("oyun masası"), oyun önerisi ve oynama davetleri Steam sorusu değildir.</summary>
    [GeneratedRegex(@"oyun masa|oyun modu|oyun öner|oyun oynayalım|oyun oyna(?:sana|r mısın)|bir oyun|oyun düzeni")]
    private static partial Regex NotGameQuestion();

    [GeneratedRegex(@"güncelle|update")]
    private static partial Regex GameUpdate();

    [GeneratedRegex(@"(?:oynamadığım|açmadığım|oynamıyorum|unuttuğum|kullanmadığım) oyun")]
    private static partial Regex GameIdle();

    [GeneratedRegex(@"en son (?:hangi oyun\p{L}*|ne) (?:oynadım|açtım)|en son oynadığım oyun|son oynadığım oyun")]
    private static partial Regex GameLast();

    [GeneratedRegex(@"oyun\p{L}* (?:ne kadar|kaç gb|kaç giga)|(?:en büyük|en çok yer kaplayan|en fazla yer kaplayan|en ağır) oyun|oyun\p{L}* (?:çok )?yer kaplıyor|oyun\p{L}* boyut")]
    private static partial Regex GameSize();

    [GeneratedRegex(@"(?:yüklü|kurulu|bilgisayardaki|bilgisayarımdaki) oyun|hangi oyun\p{L}* (?:var|yüklü|kurulu)|kaç oyun\p{L}* (?:var|yüklü)|steam\p{L}*['’]?\p{L}* (?:ne var|neler var|hangi oyun|kütüphane|oyun\p{L}*(?: neler)?$)|oyunlarımı (?:listele|say|söyle)")]
    private static partial Regex GameInstalled();
}
