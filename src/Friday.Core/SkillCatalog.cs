namespace Friday.Core;

/// <summary>
/// Yetenekler sayfasında bir kart: ne işe yaradığı ve denemek için bir cümle. Tool doluysa cümle modele gitmeden o araçla
/// cevaplanır ("Anında"); boşsa dil modeli düşünerek cevaplar. Online, cevabın internetten geldiğini söyler.
/// </summary>
public sealed record Skill(string Category, string Title, string Description, string Example, string Glyph, string? Tool, bool Online = false);

/// <summary>Tanıtım turunda bir adım: söylenecek cümle ve neyi gösterdiği.</summary>
public sealed record TourStep(string Say, string Shows, string? Tool);

/// <summary>
/// Friday'in yeteneklerinin vitrini ve sunum için hazır tanıtım turu. Örnek cümleler bilerek yalnızca okur ya da zararsız
/// bir şey başlatır (sayaç, odak); kayıt ekleyen cümleler turda durur. Her cümlenin gerçekten söylenen yoldan cevaplandığı
/// birim testiyle denetlenir: kartta "Anında" yazıyorsa o cümle modele gitmez.
/// </summary>
public static class SkillCatalog
{
    public const string All = "Hepsi";

    public static IReadOnlyList<string> Categories { get; } = [All, "Gün", "Hafıza", "Para", "Alışkanlık", "Bilgisayar", "Bilgi"];

    public static IReadOnlyList<Skill> Skills { get; } =
    [
        new("Gün", "Günün özeti", "Takvim, hatırlatmalar ve yapılacaklar tek cevapta.", "Bugün neler var?", "\uE787", "takvim"),
        new("Gün", "Hatırlatıcı", "\"Yarın 10'da …\" ya da \"eve gelince …\" de; saati cümleden anlar.", "Hatırlatıcılarım neler?", "\uEA8F", "hatirlatici"),
        new("Gün", "Zamanlayıcı", "Süre dolunca ekranda büyük bir sayaçla haber verir.", "5 dakikalık zamanlayıcı kur.", "\uE823", "zamanlayici"),
        new("Gün", "Kronometre", "Başlat, durdur, \"kaç dakika oldu\" diye sor.", "Kronometreyi başlat.", "\uE916", "kronometre"),
        new("Gün", "Günü planla", "Takvimi ve işleri saatlere yerleştirir.", "Günümü planla", "\uE7C1", "gun_plani"),
        new("Gün", "Hava durumu", "Bulunduğun şehrin bugünü ve yarını.", "Hava nasıl?", "\uE753", "hava_durumu", Online: true),

        new("Hafıza", "Seni tanır", "\"… aklında olsun\" dediğin her şeyi kendi cümlenle saklar.", "Benim hakkımda ne biliyorsun?", "\uE77B", null),
        new("Hafıza", "Notlar", "\"Not al: …\" de, söylediğini olduğu gibi kaydeder.", "Notlarımı oku.", "\uE70B", "not"),
        new("Hafıza", "Yapılacaklar", "Ekler, bitirdiğini işaretler, ödevleri ayrı tutar.", "Yapılacaklarım neler?", "\uE73A", "yapilacak"),
        new("Hafıza", "Listeler", "Market, okuma, izleme… istediğin kadar liste.", "Market listemde ne var?", "\uE8FD", "liste"),
        new("Hafıza", "Pano geçmişi", "Kopyaladıklarını hatırlar, birini geri getirir.", "Kopyaladıklarım", "\uE8C8", "pano_gecmisi"),

        new("Para", "Harcamalar", "\"Kahveye 80 lira harcadım\" de; kategorisine kendisi ayırır.", "Bu ay ne kadar harcadım?", "\uE8C7", "harcama"),
        new("Para", "Faturalar", "Sabit giderler, son ödeme günleri, ödenmeyenler.", "Ödenmemiş faturalarım var mı?", "\uE825", "sabit_gider"),
        new("Para", "Hesap", "Yüzde, KDV, bölüşme, taksit; modele gitmeden.", "1250 liranın yüzde 18'i kaç?", "\uE8EF", "hesap"),
        new("Para", "Döviz", "Güncel kurla çevirir.", "100 dolar kaç lira?", "\uE774", "doviz", Online: true),

        new("Alışkanlık", "Alışkanlıklar", "\"Kitap okudum\" demen yeter; seriyi tutar.", "Alışkanlıklarım nasıl gidiyor?", "\uE73E", "aliskanlik"),
        new("Alışkanlık", "Odak", "Pomodoro süresince bildirimleri susturur.", "25 dakika odaklan.", "\uE9D9", "ritim"),
        new("Alışkanlık", "Nefes", "Kısa, rehberli bir nefes molası.", "Nefes egzersizi yapalım", "\uE95E", "ritim"),
        new("Alışkanlık", "Ekran süresi", "Bugün hangi uygulamada ne kadar kaldığın.", "Ekran sürem", "\uE7F4", "ekran_suresi"),
        new("Alışkanlık", "Haftalık özet", "Odak, harcama ve alışkanlıklarla geçen hafta.", "Haftam nasıl geçti?", "\uE9D2", "haftalik_ozet"),

        new("Bilgisayar", "Uygulama aç", "Adını söylediğin uygulamayı bulur ve açar.", "Hesap makinesini aç.", "\uE8E5", "uygulama_ac"),
        new("Bilgisayar", "Klasörler", "Sık kullandığın klasörleri adıyla açar.", "İndirilenler klasörünü aç.", "\uE8B7", "klasor_ac"),
        new("Bilgisayar", "Disk", "Yer kaplayanları bulur, geçicileri temizler.", "Diskimde ne yer kaplıyor?", "\uEDA2", "disk_analizi"),
        new("Bilgisayar", "Bağlantı", "İnternet hızını ve gecikmesini ölçer.", "İnternetim nasıl?", "\uE701", "baglanti", Online: true),

        new("Bilgi", "Açıklama", "Kavramları kısaca, örnekle anlatır.", "KVKK'da açık rıza nedir, kısaca anlat.", "\uE82D", null),
        new("Bilgi", "Plan ve liste", "İstediğin konuda maddeleri doğrudan yazar.", "Sunum için bir kontrol listesi hazırla.", "\uE762", null),
        new("Bilgi", "Kod", "Programlama sorularına kısa ve net cevap.", "Python'da liste ile tuple farkı ne?", "\uE943", null),
        new("Bilgi", "Sohbet", "Fıkra, motivasyon, öneri; sıkıldığında.", "Bana bir fıkra anlat.", "\uE76E", null),
    ];

    /// <summary>Sunum için sırayla söylenecek cümleler: önce hızlı yol, sonra hafıza, en sonda dil modeli.</summary>
    public static IReadOnlyList<TourStep> Tour { get; } =
    [
        new("Bugün neler var?", "Günün özeti: takvim, hatırlatmalar ve yapılacaklar modele gitmeden, anında.", "takvim"),
        new("Yarın saat 10'da sprint planlamayı hatırlat.", "Doğal dille hatırlatma: gün ve saat cümleden anlaşılır.", "hatirlatici"),
        new("Laktoz toleransım düşük, aklında olsun.", "Kalıcı hafıza: söylediğini kendi cümlenle saklar.", "hatirla"),
        new("Benim hakkımda ne biliyorsun?", "Hafızadakileri dil modeli toparlayıp anlatır.", null),
        new("Bu ay ne kadar harcadım?", "Harcamalar kategorilere ayrılmış olarak.", "harcama"),
        new("Alışkanlıklarım nasıl gidiyor?", "Alışkanlık serileri ve bu haftaki ilerleme.", "aliskanlik"),
        new("KVKK'da açık rıza nedir, kısaca anlat.", "Genel bilgi: internete çıkmadan, bu bilgisayardaki modelle.", null),
        new("Sunum için bir kontrol listesi hazırla.", "Yazı işi: maddeleri doğrudan yazar.", null),
        new("Seni kim yaptı?", "Kapanış: Friday kendini tanıtır.", null),
    ];

    /// <summary>Kategorideki kartlar ("Hepsi" bütün kartlar).</summary>
    public static IEnumerable<Skill> In(string category) =>
        category == All ? Skills : Skills.Where(skill => skill.Category == category);
}
