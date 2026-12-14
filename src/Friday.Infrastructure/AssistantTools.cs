using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using Friday.Core;

namespace Friday.Infrastructure;

/// <summary>
/// Dil modelinin bilgisayarda yapabileceği işler. Bilerek dar tutuldu: dosya silme, kapatma, komut çalıştırma
/// gibi geri alınamayan araçlar yoktur. Her araç gizlilik defterine ne yaptığını ve verinin bilgisayardan çıkıp
/// çıkmadığını yazar.
/// </summary>
public sealed partial class AssistantTools(
    HttpClient http,
    OllamaChatClient chat,
    MemoryStore memory,
    PrivacyLedger ledger,
    ChatStore history,
    ReminderStore reminders,
    NoteStore notes) : IDisposable
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>Araç çalışırken arayüzde gösterilen kısa açıklamalar.</summary>
    private static readonly Dictionary<string, string> Activities = new()
    {
        ["saat_ve_tarih"] = "Saate bakıyorum",
        ["uygulama_ac"] = "Uygulamayı açıyorum",
        ["web_sitesi_ac"] = "Siteyi açıyorum",
        ["web_ara"] = "Web'de arıyorum",
        ["medya"] = "Medyayı kontrol ediyorum",
        ["hava_durumu"] = "Hava durumuna bakıyorum",
        ["zamanlayici"] = "Zamanlayıcı kuruyorum",
        ["ekrana_bak"] = "Ekrana bakıyorum",
        ["goster"] = "Ekranda arıyorum",
        ["zaman_tuneli"] = "Kayıtlara bakıyorum",
        ["windows_ayar"] = "Windows'u ayarlıyorum",
        ["onumdeki"] = "Önündeki belgeyi okuyorum",
        ["okuduklarim"] = "Okuduklarına bakıyorum",
        ["yazi"] = "Yazıyorum",
        ["pano"] = "Panodaki metinle çalışıyorum",
        ["hatirla"] = "Hafızama yazıyorum",
        ["unut"] = "Hafızamdan siliyorum",
        ["dosya_bul"] = "Dosya radarı taranıyor",
        ["dosya_ac"] = "Dosyayı açıyorum",
        ["sistem_durumu"] = "Sistemi inceliyorum",
        ["rutin"] = "Rutini çalıştırıyorum",
        ["gunluk_ozet"] = "Günün özetini hazırlıyorum",
        ["gecmis"] = "Sohbet geçmişine bakıyorum",
        ["linguaflow"] = "LinguaFlow'a bağlanıyorum",
        ["canli_altyazi"] = "Altyazıyı ayarlıyorum",
        ["geri_sar"] = "Geri sarıp dinliyorum",
        ["masaustu"] = "Masaüstüne bakıyorum",
        ["masaustu_kontrol"] = "Masaüstünde işlem yapıyorum",
        ["internette_ara"] = "İnternette araştırıyorum",
        ["sayfayi_oku"] = "Sayfayı okuyorum",
        ["doviz"] = "Kurlara bakıyorum",
        ["video_ac"] = "Videoyu buluyorum",
        ["spotify_cal"] = "Spotify'ı açıyorum",
        ["ritim"] = "Ritmine bakıyorum",
        ["durum_raporu"] = "Durum raporu hazırlıyorum",
        ["bilgisayar"] = "Bilgisayarı ayarlıyorum",
        ["nobet"] = "Nöbet kuruyorum",
        ["sistem"] = "Bilgisayarı ayarlıyorum",
        ["sans"] = "Şansına bakıyorum",
        ["kronometre"] = "Kronometreye bakıyorum",
        ["ozel_komut"] = "Komutu öğreniyorum",
        ["tetik"] = "Komutunu çalıştırıyorum",
        ["secili"] = "Seçili metinle çalışıyorum",
        ["yaz"] = "Yazıyorum",
        ["pencere"] = "Pencereyi yerleştiriyorum",
        ["masa_duzeni"] = "Masayı hazırlıyorum",
        ["ekran_suresi"] = "Ekran süreni topluyorum",
        ["steam"] = "Steam kütüphanene bakıyorum",
        ["ses_testi"] = "Mikrofona bakıyorum",
        ["kamera"] = "Kameraya bakıyorum",
        ["rahatsiz_etme"] = "Sessize alıyorum",
        ["kosullu_hatirlatici"] = "Hatırlatmayı kuruyorum",
        ["otomasyon"] = "Otomasyonu hazırlıyorum",
        ["liste"] = "Listeye bakıyorum",
        ["haftalik_ozet"] = "Haftanı topluyorum",
        ["sonra_oku"] = "Okuma listene bakıyorum",
        ["sarki_kaydet"] = "Şarkıyı kaydediyorum",
        ["disk_analizi"] = "Diskini tarıyorum",
        ["gunluk"] = "Günlüğüne bakıyorum",
        ["odak_hedefi"] = "Odak hedefine bakıyorum",
        ["eposta_taslagi"] = "Taslağı hazırlıyorum",
        ["pomodoro"] = "Pomodoroyu ayarlıyorum",
        ["ruh_hali"] = "Not ediyorum",
        ["temizlik"] = "Diski kontrol ediyorum",
        ["kontrol_listesi"] = "Listeyi açıyorum",
        ["bilgi"] = "Vikipedi'ye bakıyorum",
        ["belgelerde_ara"] = "Belgelerine bakıyorum",
        ["belge_oku"] = "Belgeyi okuyorum",
        ["dosya_kaydet"] = "Dosyayı kaydediyorum",
        ["haber"] = "Haberlere bakıyorum",
        ["haberler"] = "Haberlere bakıyorum",
        ["rapor"] = "Araştırmayı başlatıyorum",
        ["arastirma_raporu"] = "Araştırmayı başlatıyorum",
        ["takvim"] = "Takvime bakıyorum",
        ["indirilenler"] = "İndirilenlere bakıyorum",
        ["gun_sonu"] = "Günü özetliyorum",
        ["onay"] = "Uyguluyorum",
        ["yapilacak"] = "Yapılacaklara bakıyorum",
        ["yapilacaklar"] = "Yapılacaklara bakıyorum",
        ["ortam"] = "Ortam sesini ayarlıyorum",
        ["pano_gecmisi"] = "Pano geçmişine bakıyorum",
        ["uygulama_kapat"] = "Uygulamayı kapatıyorum",
        ["hatirlatici"] = "Hatırlatıcıya bakıyorum",
        ["not"] = "Not defterine bakıyorum",
        ["hesap"] = "Hesaplıyorum",
        ["gun_sayaci"] = "Günleri sayıyorum",
        ["aliskanlik"] = "Alışkanlıklarına bakıyorum",
        ["harcama"] = "Harcamalarına bakıyorum",
        ["ozel_gunler"] = "Takvimdeki özel günlere bakıyorum",
        ["kisaltma"] = "Kısaltmaya bakıyorum",
        ["pano_gorseli"] = "Görsele bakıyorum",
        ["gun_plani"] = "Gününü planlıyorum",
        ["sabit_gider"] = "Sabit giderlerine bakıyorum",
        ["doviz_alarmi"] = "Kur alarmını kuruyorum",
        ["her_yerde_ara"] = "Kayıtlarında arıyorum",
        ["haftalik_rapor"] = "Haftalık raporu yazıyorum",
        ["ne_yapayim"] = "Önceliklere bakıyorum",
        ["geri_al"] = "Değişikliğe bakıyorum",
        ["o_gun"] = "O güne bakıyorum",
        ["durtme"] = "Ayarını değiştiriyorum",
        ["fis"] = "Fişi okuyorum",
        ["kacirdiklarim"] = "Son bildirimlere bakıyorum",
        ["kelime_cevir"] = "Kelimenin anlamına bakıyorum",
        ["ekran_metni"] = "Ekrandaki yazıyı okuyorum",
        ["pano_kaydet"] = "Panodakini kaydediyorum",
        ["uyku_saati"] = "Uyku saatini ayarlıyorum",
        ["sure_siniri"] = "Süre sınırını ayarlıyorum",
        ["isle_odak"] = "Odak başlatıyorum",
        ["baglanti"] = "Bağlantını ölçüyorum",
        ["uygulama_sesi"] = "Uygulama sesini ayarlıyorum",
    };

    /// <summary>Hatırlatma ya da zamanlayıcı dolunca söylenecek metin.</summary>
    public event EventHandler<string>? TimerElapsed;

    public FridaySettings Settings { get; set; } = new();

    public static string DescribeActivity(string tool) => Activities.GetValueOrDefault(tool, "Çalışıyorum");

    public JsonArray Definitions { get; } =
    [
        Tool("saat_ve_tarih", "Şu anki saati, tarihi ve günü verir.", []),
        Tool("uygulama_ac", "Bilgisayarda bir uygulamayı açar (ör. not defteri, hesap makinesi, Spotify, Chrome, Steam).",
            [("ad", "string", "Uygulamanın adı", true)]),
        Tool("web_sitesi_ac", "Varsayılan tarayıcıda bir web sitesini açar.",
            [("adres", "string", "Site adresi, ör. youtube.com", true)]),
        Tool("web_ara", "Tarayıcıda Google arama sayfasını açar. Yalnızca kullanıcı aramayı tarayıcıda görmek isterse kullan; bilgi gerekiyorsa internette_ara kullan.",
            [("sorgu", "string", "Aranacak metin", true)]),
        Tool("spotify_cal", "Spotify'da şarkı, sanatçı ya da çalma listesi açar; ad verilmezse Spotify'ı açıp kaldığı yerden çalar. Kullanıcı Spotify dediğinde video_ac değil bunu kullan.",
            [("arama", "string", "Şarkı, sanatçı ya da liste adı; boş olabilir", false)]),
        Tool("video_ac", "YouTube'da video arar ve ilk sonucu tarayıcıda açar; video adresi verilirse onu açar. 'X videosunu aç', 'YouTube'da Y aç', 'Z şarkısının klibini aç' için.",
            [("arama", "string", "Aranacak video ya da video adresi", true)]),
        Tool("doviz", "Güncel döviz kuru (dolar, euro, sterlin…) Merkez Bankası'nın resmî günlük kurlarından. 'Dolar kaç lira' gibi sorular için önce bunu kullan.",
            [("birim", "string", "dolar, euro, sterlin… ya da boş (hepsi)", false)]),
        Tool("internette_ara", "İnternette arar, sonuç sayfalarını kendisi okur ve bilgiyi getirir. Güncel bilgi, haber, fiyat, kur, maç sonucu, tarifler ve bilmediğin her şey için kullan.",
            [("soru", "string", "Aranacak soru ya da anahtar sözcükler", true)]),
        Tool("sayfayi_oku", "Bir web sayfasının metnini okur. Adres verilmezse tarayıcıda açık olan sekmeyi okur (ör. 'bu sayfayı özetle', 'bu makalede ne diyor').",
            [("adres", "string", "Sayfa adresi; açık sekme için boş bırak", false)]),
        Tool("masaustu", "Bilgisayarda açık olanları gerçek verilerle okur: hangi pencereler/programlar açık, tarayıcıda hangi sekmeler açık, öndeki pencere ne, bir penceredeki yazılar.",
            [("islem", "string", "pencereler, sekmeler, aktif ya da oku", true), ("uygulama", "string", "oku için uygulama adı, ör. Outlook", false)]),
        Tool("masaustu_kontrol", "Masaüstünde işlem yapar: sekmeye_gec, sekmeyi_kapat, one_getir (pencereyi öne al), tikla (hedef 'Uygulama > düğme adı'), yaz (hedef pencereye metin yazar). Araç onay isterse kullanıcıya sor.",
            [("islem", "string", "sekmeye_gec, sekmeyi_kapat, one_getir, tikla ya da yaz", true), ("hedef", "string", "Sekme adı, uygulama adı ya da 'Uygulama > düğme'", true),
             ("metin", "string", "yaz için metin", false)]),
        Tool("medya", "Müzik/videoyu ve sesi kontrol eder; ne_caliyor ile o an çalan şarkıyı/videoyu söyler; ses_ayarla ile ses yüzdesini ayarlar.",
            [("komut", "string", "oynat_duraklat, sonraki, onceki, ses_ac, ses_kis, sessiz, ses_ayarla, ses_seviyesi ya da ne_caliyor", true),
             ("deger", "number", "ses_ayarla için yüzde (0–100)", false)]),
        Tool("hava_durumu", "Bir şehrin şu anki hava durumu ve gün gün tahmini (en fazla 7 gün): sıcaklık, yağış ihtimali ve miktarı. Hava ve yağmur soruları için internette_ara yerine bunu kullan.",
            [("sehir", "string", "Şehir adı; söylenmediyse boş bırak", false),
             ("gun", "number", "Kaç günlük tahmin: bugün/yarın için 2, hafta için 7", false)]),
        Tool("kronometre", "Kronometre (geçen süreyi sayar): başlatır, durdurur, kaldığı yerden sürdürür, tur alır, sıfırlar ya da kaç gösterdiğini söyler. Bir süre söylenmişse (\"5 dakikalık kronometre\") bu geri sayımdır: zamanlayici aracını kullan.",
            [("islem", "string", "baslat, durdur, devam, tur, sifirla ya da durum", true)]),
        Tool("zamanlayici", "Belirtilen süre sonra kullanıcıya sesli hatırlatma yapar; çalışan zamanlayıcıları iptal eder.",
            [("dakika", "number", "Kaç dakika sonra (kurmak için)", false), ("not", "string", "Hatırlatılacak şey", false),
             ("islem", "string", "Kurmak için boş bırak; 'iptal' çalışan zamanlayıcıları kaldırır, 'kalan' kalan süreyi söyler", false)]),
        Tool("hatirlatici", "Belirli bir zamanda sesli hatırlatma kurar (Friday kapansa bile kaybolmaz), kurulu hatırlatmaları listeler ya da siler.",
            [("islem", "string", "ekle, listele, sil ya da tasi (kurulu bir hatırlatmayı yeni zamanına taşır; metin hangisi, zaman yeni zaman)", true),
             ("zaman", "string", "ekle için kullanıcının söylediği ya da yapıştırdığı metindeki zaman, ör. 'yarın 9'da', 'akşam 8'de', 'pazartesi 10:30'da'; tekrarlıysa olduğu gibi: 'her sabah 8'de', 'her pazartesi 10'da'", false),
             ("metin", "string", "Hatırlatılacak şey (ekle) ya da silinecek hatırlatmada geçen sözcük (sil)", false)]),
        Tool("not", "Kullanıcının sesli notlarını kaydeder, son notları okur ya da bir notu siler (D:\\Friday\\data\\notes.md).",
            [("islem", "string", "ekle, oku ya da sil", true), ("metin", "string", "ekle için not; sil için notta geçen söz (boşsa son not)", false)]),
        Tool("hesap", "Aritmetik, yüzde ve birim çevirme hesaplarını kesin olarak yapar. Hesap sorularında kendi hesaplama, bunu kullan.",
            [("soru", "string", "Ör. '345 çarpı 12', '200'ün yüzde 15'i kaç', '5 mil kaç kilometre'", true)]),
        Tool("gun_sayaci", "Bir güne kaç gün kaldığını söyler: yılbaşı, bayramlar, bir tarih ya da hafızadaki doğum günü gibi tarihler.",
            [("hedef", "string", "Ör. 'yılbaşı', '23 nisan', 'doğum günüm'", true)]),
        Tool("onumdeki", "Kullanıcının önünde açık olan belge, PDF ya da sayfa hakkında: Türkçe açıklar, Türkçeye çevirir, özetler ya da belgeye dair soruyu belgenin tamamına bakarak cevaplar (ör. bu ne, bunu çevir, bu sözleşmede depozito ne kadar, bu makalede yazar ne diyor).",
            [("islem", "string", "acikla, cevir, ozetle, devam (çevirinin devamı) ya da sor", true), ("soru", "string", "sor için kullanıcının belgeye dair sorusu", false)]),
        Tool("okuduklarim", "Kullanıcının bilgisayarında daha önce açıp okuduğu belgelerin hafızası: hangi belgelere baktığını listeler, okuduğu bir belgedeki bilgiyi bulur (ör. geçen hafta okuduğum sözleşmede depozito neydi), o belgeyi yeniden açar, bir belgenin önceki sürümünden farkını söyler ya da belgeyi hafızadan siler.",
            [("islem", "string", "liste, sor, ac, fark ya da unut", true), ("soru", "string", "sor için kullanıcının sorusu, olduğu gibi", false),
             ("ad", "string", "Belgenin adı ya da tarifi, ör. kira sözleşmesi", false), ("zaman", "string", "Ör. dün, bu hafta, geçen hafta, pazartesi", false)]),
        Tool("yazi", "Kullanıcının söylediğini gönderilecek bir metne çevirir ve panoya koyar: önünde açık e-postaya ya da mesaja kullanıcının söylediğiyle cevap yazar (mesajın dilinde) ya da Türkçe söyleneni başka dilde mesaj olarak yazar. Son taslağı istenen şekilde değiştirir (daha kibar, kısalt, şunu ekle).",
            [("islem", "string", "cevap (önündeki mesaja cevap), yaz (bağlamsız metin) ya da duzelt (son taslağı değiştir)", true),
             ("icerik", "string", "Kullanıcının söylemek istediği ya da duzelt için istenen değişiklik", true), ("dil", "string", "Hedef dil, ör. İngilizce; boşsa mesajın dili", false)]),
        Tool("ekrana_bak", "Kullanıcının ekranına bakar ve soruyu ekranda görünene göre cevaplar (ör. bu hata ne, ekranda ne var). Yavaştır (görme modeli yüklenir). Açık bir belge, PDF, evrak ya da sayfa içeriği için her zaman onumdeki aracını kullan; o dosyayı doğrudan okur.",
            [("soru", "string", "Ekranla ilgili soru", true), ("tum_ekran", "boolean", "Sadece aktif pencere yerine tüm ekran", false)]),
        Tool("zaman_tuneli", "Belirli bir gün ve saat aralığında bilgisayarda ne yapıldığı: hangi uygulamalarda ne kadar kalındı, hangi belgelere bakıldı, hangi işler bitti (ekran görüntüsü yok, yalnızca uygulama adları). 'Dün öğleden sonra ne yapıyordum', 'salı sabahı neye bakıyordum', 'bugün saat 3 civarında hangi programdaydım'.",
            [("zaman", "string", "Söylenen zaman, ör. 'dün öğleden sonra', 'salı sabahı', 'bugün saat 15 civarında'", true)]),
        Tool("goster", "Öndeki pencerede bir düğmeyi, menüyü, sekmeyi, kutuyu ya da yazıyı bulup ekranda çerçeveyle işaretler ve yerini söyler; hiçbir şeye tıklamaz. 'Kaydet düğmesi nerede', 'bana dosya menüsünü göster'.",
            [("hedef", "string", "Aranan öğenin ekranda yazan adı, ör. Kaydet, Ayarlar, Yeni sekme", true)]),
        Tool("windows_ayar", "Windows ayarları: Bluetooth ya da Wi-Fi aç/kapat, güç planı (performans, dengeli, tasarruf), ekranı çoğalt/genişlet (projeksiyon, Win+P), bir Windows ayar sayfasını aç (ses, ekran, bluetooth, gece ışığı, güncelleme, bildirim…).",
            [("islem", "string", "bluetooth, wifi, guc, ekran ya da sayfa", true),
             ("deger", "string", "bluetooth/wifi için ac ya da kapat; guc için performans, dengeli ya da tasarruf; ekran için cogalt, genislet, bu ya da ikinci; sayfa için sayfanın adı (ör. ses, gece ışığı)", true)]),
        Tool("pano", "Kullanıcının kopyaladığı (panodaki) metinle çalışır. oku dışındaki işlemlerin sonucu panoya geri konur.",
            [("islem", "string", "oku, ozetle, cevir, duzelt, resmilestir, maddele ya da acikla", true),
             ("dil", "string", "cevir için hedef dil, ör. İngilizce", false)]),
        Tool("hatirla", "Kullanıcının kalıcı olarak hatırlamanı istediği bir bilgiyi kaydeder.",
            [("bilgi", "string", "Kullanıcının kendi ağzından, birinci tekil şahısla, konuşur gibi kısa ve kendi içinde anlamlı tek cümle; 'Kullanıcının …' ya da '-dır' ile yazma. Ör. 'Laktoz toleransım düşük.', 'Arabamın muayenesi 20 Kasım'da.', 'Kızımın adı Ela.'", true)]),
        Tool("unut", "Hafızadaki bir bilgiyi siler.", [("konu", "string", "Silinecek bilgide geçen sözcük", true)]),
        Tool("dosya_bul", "Bilgisayarda dosya arar (Windows Arama dizini). Sonuçlar numaralıdır.",
            [("arama", "string", "Dosya adında ya da içinde geçen sözcükler; yoksa boş", false),
             ("tur", "string", "pdf, word, excel, sunum, resim, video, muzik, arsiv, kod, kurulum ya da boş", false),
             ("son_gun", "number", "Son kaç gün içinde değişmiş; dün için 1, bilinmiyorsa 0", false),
             ("klasor", "string", "indirilenler, belgeler, masaustu, resimler ya da boş", false),
             ("ac", "boolean", "En uygun sonucu hemen aç", false)]),
        Tool("dosya_ac", "dosya_bul sonuçlarından birini açar.",
            [("numara", "number", "Sonuç numarası", true), ("klasorde_goster", "boolean", "Dosyayı açmak yerine klasörünü göster", false)]),
        Tool("sistem_durumu", "Bilgisayarın durumu: işlemci, bellek, disk, ekran kartı sıcaklığı (derece), fan ve güç, en çok kaynak kullanan uygulamalar. 'Bilgisayar kaç derece', 'neden yavaş' için.", []),
        Tool("rutin", "Tanımlı bir rutini çalıştırır (ör. çalışma modu, mola).", [("ad", "string", "Rutinin adı", true)]),
        Tool("gunluk_ozet", "Günaydın brifingi: tarih, hava, zamanlayıcılar ve hatırlatmalar.", []),
        Tool("gecmis", "Geçmiş sohbetler: belirli bir günde neler konuşulduğunu verir ya da bütün sohbetlerde bir konuyu arar ('geçen hafta X hakkında ne konuşmuştuk').",
            [("gun", "string", "bugun, dun ya da yyyy-aa-gg", false), ("ara", "string", "Sohbetlerde aranacak sözcük", false)]),
        Tool("ritim", "Çalışma ritmi koçu: mola başlatır, odak oturumu açar/bitirir/duraklatır/uzatır, molayı erteler, sesli nefes egzersizi ya da esneme yaptırır, içilen suyu sayar, günün çalışma özetini ve moladan önce kalınan yeri söyler.",
            [("islem", "string", "mola, mola_bitir, odak, odak_bitir, odak_duraklat (süren odağı beklet), odak_devam (duraklatılan odağı sürdür), odak_uzat, mola_uzat, odaklar (hangi işe ne kadar odaklanıldı/vakit ayrıldı), ertele, nefes, esneme, su, durum (bugün), hafta ya da kaldigim_yer", true),
             ("dakika", "number", "odak, uzatma ya da erteleme süresi (dakika)", false),
             ("is", "string", "odaklar için iş adı (rapor, sunum…); boşsa işlere göre döküm", false),
             ("donem", "string", "odaklar için bugun, dun, hafta ya da ay", false)]),
        Tool("linguaflow", "LinguaFlow canlı çeviri uygulamasını açıp ekrandaki video/toplantı için çeviriyi başlatır ya da durdurur. Yalnızca kullanıcı LinguaFlow adını söylerse.",
            [("islem", "string", "baslat ya da durdur", true)]),
        Tool("geri_sar", "Bilgisayardan son 2 dakikada çıkan sesi (video, ders, toplantı) geri sarıp yazıya döker: 'videoda az önce ne dedi', 'son bir dakikayı özetle', 'kaçırdım, ne dedi', 'az önce söylediğini Türkçe söyle'. Sonra sorulana göre cevapla, özetle ya da çevir.",
            [("saniye", "integer", "Geri sarılacak süre, 5–120 (varsayılan 30)", false)]),
        Tool("canli_altyazi", "Friday'in kendi canlı altyazısı: bilgisayardan gelen sesi (video, ders, toplantı) ya da mikrofonu bu bilgisayarda yazıya döküp ekranın altında gösterir, istenirse Türkçeye ya da İngilizceye çevirir; kapatır ya da dökümü kaydeder.",
            [("islem", "string", "ac, kapat ya da kaydet", true),
             ("kaynak", "string", "sistem (bilgisayar sesi, varsayılan) ya da mikrofon", false),
             ("ceviri", "string", "turkce, ingilizce ya da yok; boşsa ayardaki", false)]),
        Tool("durum_raporu", "Kısa durum raporu: işlemci, bellek, ekran kartı sıcaklığı, disk, sıradaki hatırlatma, günün çalışma süresi, nöbetler. 'Durum raporu', 'her şey yolunda mı' için.", []),
        Tool("bilgisayar", "Bilgisayarı kilitler, uyku moduna alır, ekranı kapatır, masaüstünü gösterir, koyu ya da açık temaya geçer, ekran görüntüsü alır ya da en son alınanı açar, pil durumunu söyler, belirli dakika sonra kapatır ya da kapatmayı iptal eder. Yalnızca kullanıcı açıkça isterse kullan.",
            [("islem", "string", "kilitle, uyku, ekran_kapat, masaustu, tema_koyu, tema_acik, ekran_goruntusu (yenisini alır), son_ekran_goruntusu (en son alınanı açar; 'son ekran görüntüsünü göster'), pil, kapat ya da kapat_iptal", true),
             ("dakika", "number", "kapat için kaç dakika sonra (en az 1)", false)]),
        Tool("nobet", "Bir şey olunca haber vermek için bekler: indirme bitince, bilgisayar boşa çıkınca (render, derleme, kurulum bitti), internet gelince ya da ekran kartı sıcaklığı sınırı geçince. Bekleyenleri listeler ya da iptal eder.",
            [("islem", "string", "indirme, bosta, internet, gpu, liste ya da iptal", true), ("derece", "number", "gpu için sıcaklık sınırı", false)]),
        Tool("haberler", "Güncel haber başlıklarını getirir (gündem, spor, ekonomi, teknoloji, dünya). 'Bugün neler oldu', 'gündemde ne var' için.",
            [("kategori", "string", "gundem, spor, ekonomi, teknoloji ya da dunya", false)]),
        Tool("pencere", "Kullanıcının etkin penceresini yerleştirir: sola ya da sağa yaslar, tam ekran yapar, küçültür ya da son iki pencereyi yan yana koyar.",
            [("islem", "string", "sol, sag, buyut, kucult ya da bol", true)]),
        Tool("belgelerde_ara", "Kullanıcının bilgisayarındaki belgelerde (PDF, Word, Excel, PowerPoint, metin) arar ve en ilgili parçaları dosya adlarıyla verir. 'Sözleşmede iptal şartı neydi', 'raporda bütçe kaçtı', 'notlarımda X geçiyor muydu' gibi kullanıcının kendi belgeleriyle ilgili sorularda kullan; cevabı parçalara dayandır ve dosya adını söyle.",
            [("soru", "string", "Aranacak soru ya da anahtar sözcükler", true)]),
        Tool("belge_oku", "Adı (ya da yolu) verilen belgenin metnini okur; özetlemek, içinden bilgi çıkarmak ya da soru cevaplamak için.",
            [("ad", "string", "Belgenin adı ya da bir kısmı, ör. kira sözleşmesi, rapor.pdf", true)]),
        Tool("dosya_kaydet", "Bir metni (özet, plan, liste, taslak) Friday'in Kaydedilenler klasörüne Markdown dosyası olarak kaydeder; var olan dosyanın üstüne yazmaz.",
            [("ad", "string", "Dosya adı, uzantısız", true), ("icerik", "string", "Kaydedilecek metin", true)]),
        Tool("bilgi", "Vikipedi'den kısa, doğrulanmış özet: kişi, yer, kurum, olay ya da kavram hakkında uzunluk, nüfus, tarih, kim kimdir gibi ansiklopedik bilgiler. Hızlıdır; emin olmadığın her sayıda önce buna bak.",
            [("konu", "string", "Konunun adı, ör. Kızılırmak, Ağrı Dağı, Marie Curie", true),
             ("ayrinti", "string", "Belirli bir ayrıntı soruluyorsa o, ör. ilk kim tırmandı, ne zaman kuruldu", false)]),
        Tool("kosullu_hatirlatici", "Saate değil olaya bağlı hatırlatma: kullanıcı bilgisayara dönünce ya da belirli bir uygulamayı açınca söylenir. 'Dönünce X'i hatırlat', 'Chrome'u açınca X'i hatırlat'.",
            [("kosul", "string", "donus ya da uygulama:<uygulama adı>", true), ("metin", "string", "Hatırlatılacak şey", true)]),
        Tool("otomasyon", "Olunca-yap kuralı: bir olay olunca Friday'in kendiliğinden yapacağı iş ('Spotify açılınca sesi 30 yap', 'ekranda X görünce videoyu aç', 'her sabah 9'da günün özetini oku', 'pil azalınca haber ver', 'Baha deyince sesi kapat'). Kural kaydedilmeden önce kullanıcıya okunur ve onay beklenir. Kuralları listeler, siler, kapatır ya da açar. Hatırlatma için değil; yalnızca bir şey hatırlatılacaksa kosullu_hatirlatici kullan.",
            [("islem", "string", "ekle, listele, sil, kapat ya da ac", true),
             ("tetik", "string", "ekle için: saat, uygulama_acilinca, uygulama_kapaninca, pencere_basligi, ekran_yazisi, soz, pil, islemci, internet_gidince ya da internet_gelince", false),
             ("deger", "string", "saat için '09:00 hergun' (hergun, haftaici, haftasonu) ya da 'acilis'; uygulama adı; aranacak yazı ya da söz; pil ve işlemci için yüzde. sil/kapat/ac için kuralda geçen bir söz", false),
             ("eylem", "string", "Kural çalışınca yapılacak iş, Friday'e söylenecek komut gibi: 'sesi 30 yap', 'Discord'u kapat', ya da 'soyle:<söylenecek söz>'", false),
             ("sessiz", "string", "evet ise iş yapılır ama sesli cevap verilmez", false)]),
        Tool("sonra_oku", "Okuma listesi: tarayıcıda açık sayfayı sonra okumak için kaydeder (kaydet), listeyi söyler (listele) ya da sıradaki sayfayı açıp listeden çıkarır (ac).",
            [("islem", "string", "kaydet, listele ya da ac", true)]),
        Tool("eposta_taslagi", "E-posta taslağı: varsayılan e-posta uygulamasında alıcı, konu ve metinle yeni bir taslak açar ve metni panoya kopyalar. Asla kendin göndermez; gönderme kararı kullanıcının. Kısa bir e-postada metni sen yaz; uzun ya da resmi bir e-postada metni yazma, kullanıcının anlatmak istediklerini kısaca 'istek'e koy, metni Friday ayrıca yazar.",
            [("alici", "string", "Alıcının adı ya da e-posta adresi", false), ("konu", "string", "Konu", true),
             ("metin", "string", "Kısa bir e-postanın tam metni", false), ("istek", "string", "Uzun/resmi e-postada anlatılacaklar, kullanıcının sözleriyle kısaca", false)]),
        Tool("pomodoro", "Pomodoro serisi: 25 dk odak + 5 dk mola döngüleri; baslat (adet ile) ya da durdur.",
            [("islem", "string", "baslat ya da durdur", true), ("adet", "string", "Kaç pomodoro (varsayılan 4)", false)]),
        Tool("ruh_hali", "Kullanıcının ruh halini 1-10 arası günlüğe kaydeder; haftalık özette ortalaması söylenir.",
            [("puan", "string", "1-10", true), ("kelime", "string", "Kullanıcının kendi sözü (yorgun, iyi…)", false)]),
        Tool("temizlik", "Geçici dosyaların ve geri dönüşüm kutusunun boyutunu söyler, onay alınca temizler.", []),
        Tool("kontrol_listesi", "Adı verilen listeyi sesli kontrol listesi olarak adım adım okur; kullanıcı her öğe için tamam/yok der, sonunda eksikleri söyler.",
            [("ad", "string", "Liste adı, ör. seyahat", true)]),
        Tool("odak_hedefi", "Günlük odak hedefi: dakika verilirse hedefi ayarlar; verilmezse bugünkü ilerlemeyi ve kaç gündür üst üste tutturulduğunu söyler.",
            [("dakika", "string", "Yeni günlük hedef (dakika), ör. 180", false)]),
        Tool("sarki_kaydet", "O an çalan şarkıyı 'beğendiğim şarkılar' listesine ekler.", []),
        Tool("disk_analizi", "Diskte yer açmak için: sürücülerdeki boş yer, en çok yer kaplayan klasörler, en büyük dosyalar ve İndirilenler'de unutulmuş eski kurulum/arşiv dosyaları (hiçbir şey silmez). 'Diskte yer aç', 'en büyük dosyalarım neler', 'disk doldu'.", []),
        Tool("gunluk", "Sesli günlük: yazı ekler (yaz) ya da bugün, dün veya bu hafta yazılanları getirir (oku); kullanıcının günlüğünü özetlemek ya da içinde aramak için oku.",
            [("islem", "string", "yaz ya da oku", true), ("metin", "string", "Yazılacak şey", false), ("donem", "string", "bugun, dun ya da hafta", false)]),
        Tool("haftalik_ozet", "Son 7 günün özeti: bilgisayar başında geçen süre ve en çok kullanılan uygulamalar, tamamlanan ve bekleyen işler, sohbetler, yaklaşan hatırlatmalar. 'Bu hafta neler yaptım', 'haftamı özetle'.", []),
        Tool("liste", "Adlandırılmış listeler (market, alışveriş, okunacaklar…): öğe ekler, çıkarır, okur, temizler ya da listeleri sayar.",
            [("islem", "string", "ekle, cikar, oku, temizle ya da listeler", true), ("ad", "string", "Listenin adı, ör. market", false), ("oge", "string", "Öğe(ler); birden çoksa virgül ya da 've' ile. Miktarsız ad yaz ('1 adet soğan' değil 'soğan'); su gibi alınmayacak şeyleri ekleme", false)]),
        Tool("rahatsiz_etme", "Rahatsız etme modu: belirtilen süre boyunca Friday kendiliğinden konuşmaz (mola önerisi, alışkanlık önerisi, odak hatırlatması); kullanıcının kurduğu hatırlatmalar yine gelir. 'Bu akşam 9'dan sonra bildirim gelmesin' gibi ileri bir saat için baslangic ver. Windows bildirimlerini kapatmaz.",
            [("islem", "string", "ac ya da kapat", true), ("dakika", "string", "Kaç dakika (varsayılan 60; baslangic verilip boşsa sabaha kadar)", false),
             ("baslangic", "string", "Sessizliğin başlayacağı zaman, ör. 'bu akşam 21:00'; boşsa hemen", false)]),
        Tool("kamera", "Kameradan tek bir kare alıp bakar: kullanıcının elindeki kağıdı, kitabı ya da soruyu okur, tuttuğu şeyin ne olduğunu söyler. YALNIZCA kullanıcı açıkça kameraya bakmanı istediğinde kullan ('kameraya bak', 'elimdekine bak'); ekran soruları için ekrana_bak.",
            [("soru", "string", "Kullanıcının kamerayla ilgili sorusu", true)]),
        Tool("ses_testi", "Mikrofon ve ses testi: kullanıcıyı hangi mikrofondan, ne kadar yüksek duyduğunu ve 'Hey Friday' sözünün açık olup olmadığını söyler ('beni duyuyor musun', 'sesim geliyor mu').", []),
        Tool("steam", "Steam kütüphanesi, Steam'in kendi dosyalarından (ekrana bakmadan): güncelleme bekleyen oyunların adları (guncelleme), yüklü oyunlar (yuklu), en çok yer kaplayanlar (buyuk), en son oynanan (son), üç aydır açılmayanlar (oynanmayan).",
            [("islem", "string", "guncelleme, yuklu, buyuk, son ya da oynanmayan", true)]),
        Tool("ekran_suresi", "Ekran süresi: bugün ya da dün bilgisayar başında ne kadar kalındığını, en çok kullanılan uygulamaları ve sitelerin (YouTube, Netflix…) süresini söyler.",
            [("gun", "string", "bugun ya da dun", false), ("uygulama", "string", "Yalnızca bu uygulama ya da site, ör. YouTube", false)]),
        Tool("masa_duzeni", "Masa düzenleri: o an açık programları ve pencerelerin yerini bir adla kaydeder (kaydet), kaydedilen düzeni geri kurar; eksik programları açıp pencereleri yerine koyar (kur), kayıtlı düzenleri sayar (listele) ya da siler (sil).",
            [("islem", "string", "kaydet, kur, listele ya da sil", true), ("ad", "string", "Düzenin adı, ör. kodlama, oyun", false)]),
        Tool("rutin_zamanla", "Bir rutini belirli saatte kendiliğinden çalışacak şekilde zamanlar ya da zamanlamayı kaldırır. 'Çalışma modunu hafta içi her gün 9'da çalıştır', 'günaydın rutini Friday açılınca çalışsın'.",
            [("ad", "string", "Rutinin adı", true), ("zaman", "string", "SS:dd ve gün: '09:00 haftaici', '18:30 hergun', '10:00 haftasonu'; açılışta için 'acilis'; kaldırmak için 'kapat'", true)]),
        Tool("arastirma_raporu", "Bir konuyu arka planda internette araştırıp kaynaklı bir rapor dosyası hazırlar; bitince kullanıcıya haber verilir. 'X hakkında rapor hazırla', 'X'i detaylı araştır' için.",
            [("konu", "string", "Araştırılacak konu", true)]),
        Tool("takvim", "Bir günün ya da haftanın gündemi: takvim etkinlikleri (bağlıysa), hatırlatmalar, son günü gelen işler, özel günler, ödemeler ve haftalık tekrarlar. \"Yarın neler var\", \"bu hafta programım\" gibi sorular için.",
            [("gun", "string", "bugun, yarin, hafta ya da sonraki", false)]),
        Tool("yapilacaklar", "Kullanıcının yapılacaklar listesi: iş ekler, listeler, tamamlar, siler ya da başka güne erteler.",
            [("islem", "string", "ekle, listele, tamamla, sil (işi listeden kaldırır, tamamlamaz), ertele (son gününü değiştirir) ya da onemli (bir işi önemli olarak işaretler)", true),
             ("metin", "string", "İşin metni (ekle, tamamla, sil, ertele için)", false), ("zaman", "string", "ertele için yeni gün, ör. 'yarın', 'cuma'", false)]),
        Tool("pano_kaydet", "Panodaki (kopyalanmış) metni kaydeder: nota ekler, ilk satırını yapılacaklara ya da bir listeye ekler.",
            [("islem", "string", "not, is ya da liste", true), ("ad", "string", "Liste adı (islem liste ise)", false)]),
        Tool("kelime_cevir", "Seçili ya da söylenen İngilizce kelimenin Türkçe anlamını söyler ('şu kelimenin anlamı ne', 'serendipity ne demek').",
            [("islem", "string", "secili (ekranda seçili kelime) ya da ekle (söylenen kelime)", true), ("kelime", "string", "Kelime (islem ekle ise)", false)]),
        Tool("fis", "Panodaki ya da ekrandaki fiş fotoğrafını okuyup tutarı harcamalara ekler.", []),
        Tool("o_gun", "Kullanıcının geçmiş bir gününü Friday'in kayıtlarından anlatır: bilgisayar başındaki saatler, en çok kullanılan uygulamalar, biten işler, odak süresi, alışkanlıklar, harcamalar, günlük, notlar ve sohbetler. 'Dün ne yaptım', 'geçen salı nasıl geçti'.",
            [("gun", "string", "dün, önceki gün, 3 gün önce, geçen salı, salı ya da 18 kasım", true)]),
        Tool("geri_al", "Friday'in kayıtlarda (yapılacaklar, harcamalar, hatırlatıcılar, listeler, notlar, hafıza, alışkanlıklar, günlük) son isteğinde yaptığı değişikliği geri alır, geri alınanı geri getirir ya da son değişiklikleri sayar. Uygulama açma, ses, pencere gibi işler geri alınamaz.",
            [("islem", "string", "geri_al, geri_getir ya da liste", true)]),
        Tool("ne_yapayim", "Şimdi ne yapılmalı: geciken ve bugün teslim işleri, mola ihtiyacı, ödeme günü, alışkanlıklar ve gün planına bakıp tek bir öneri verir. 'Ne yapayım', 'nereden başlayayım'.", []),
        Tool("haftalik_rapor", "Son 7 günün raporunu (odak, ekran süresi, alışkanlıklar, harcamalar, işler, günlük) Kaydedilenler klasörüne Markdown dosyası olarak yazar.", []),
        Tool("her_yerde_ara", "Kullanıcının Friday'deki bütün kayıtlarında arar: notlar, günlük, yapılacaklar, listeler, hafıza, harcamalar, sabit giderler, alışkanlıklar, kısaltmalar ve sohbetler. 'X hakkında ne kaydetmiştim', 'kayıtlarımda X'.",
            [("sorgu", "string", "Aranacak sözcükler", true)]),
        Tool("kacirdiklarim", "Friday'in son 6 saatte kendiliğinden söylediği hatırlatma ve bildirimleri tekrar eder ('ben yokken ne dedin').", []),
        Tool("ekran_metni", "Etkin penceredeki yazıyı görme modeliyle aynen çıkarıp panoya koyar ('ekrandaki yazıyı kopyala').", []),
        Tool("doviz_alarmi", "Kur alarmı: dolar, euro ya da sterlin belirli bir TL değerinin üstüne çıkınca ya da altına inince haber verir (15 dk'da bir kontrol); alarmları listeler ya da siler.",
            [("islem", "string", "ekle, listele ya da sil", true), ("birim", "string", "dolar, euro, sterlin", false), ("deger", "number", "Eşik (TL)", false), ("yon", "string", "ust, alt ya da boş (şimdiki kura göre)", false)]),
        Tool("uyku_saati", "Uyku saati: ayarlar (saat SS:dd), kapatır ya da söyler; uyku saatinden yarım saat önce ekranları bırakmayı hatırlatır.",
            [("islem", "string", "ayarla, kapat ya da durum", true), ("saat", "string", "SS:dd, ör. 23:30", false)]),
        Tool("sabit_gider", "Her ay ödenen sabit giderler (kira, fatura, abonelik): ekler (ad, tutar TL, ayın günü), listeler, siler ya da bu ay ödendiğini işler (odendi; harcamalara eklenir). Ödeme günü sabah hatırlatılır.",
            [("islem", "string", "ekle, listele, sil ya da odendi", true), ("ad", "string", "Gider adı, ör. kira, Netflix", false),
             ("tutar", "number", "Aylık tutar (TL)", false), ("gun", "number", "Ayın kaçında ödendiği (1–31)", false)]),
        Tool("sure_siniri", "Uygulama ya da site için günlük süre sınırı (ör. YouTube'a günde 60 dk): ekler, kaldırır ya da sınırları ve bugünkü kullanımı söyler; sınır dolunca Friday nazikçe hatırlatır.",
            [("islem", "string", "ekle, sil ya da listele", true), ("ad", "string", "Uygulama ya da site adı", false), ("dakika", "number", "Günlük sınır (dakika)", false)]),
        Tool("gun_plani", "Günün kalanını planlar: takvim etkinlikleri ve saatli hatırlatmalar yerinde kalır, bekleyen işler odak bloklarına, yapılmamış alışkanlıklar akşama yerleşir; blokların başında hatırlatmayı önerir.", []),
        Tool("isle_odak", "Belirli bir iş için odak oturumu başlatır; bitince işi bitirip bitirmediğini sorar ve yapılacaklardan düşer.",
            [("is", "string", "Odaklanılacak iş", true), ("dakika", "number", "Süre (varsayılan 25)", false)]),
        Tool("baglanti", "İnternet bağlantısını ölçer (modem ve internet gecikmesi, paket kaybı, DNS) ve sorun nerede söyler. 'İnternet yavaş mı', 'bağlantımı kontrol et'.", []),
        Tool("pano_gorseli", "Panoya kopyalanan görsele (ekran alıntısı, resim) bakar: içindeki yazıyı aynen çıkarıp panoya koyar (oku) ya da görselle ilgili soruyu cevaplar (acikla).",
            [("islem", "string", "oku ya da acikla", true), ("soru", "string", "acikla için soru", false)]),
        Tool("uygulama_sesi", "Uygulama bazında ses (ses karıştırıcı): bir uygulamanın (Spotify, Chrome, Discord…) sesini kısar, açar, yüzdeye ayarlar, sessize alır ya da ses çıkaran uygulamaları listeler.",
            [("islem", "string", "kis, ac, ayarla, sessiz, sesli ya da listele", true), ("ad", "string", "Uygulama adı", false), ("deger", "number", "ayarla için yüzde (0–100)", false)]),
        Tool("kisaltma", "Metin kısaltmaları: sık yazılan bir metni (imza, adres, IBAN…) adıyla kaydeder (ekle), açık pencereye yazar (kullan), listeler ya da siler.",
            [("islem", "string", "ekle, kullan, listele ya da sil", true), ("ad", "string", "Kısaltmanın adı, ör. imza", false), ("metin", "string", "ekle için kaydedilecek metin", false)]),
        Tool("ozel_gunler", "Yaklaşan önemli günler: hafızadaki doğum günleri, yıldönümleri ve resmî günler (iki ay içinde).", []),
        Tool("aliskanlik", "Günlük alışkanlık takipçisi (kitap okumak, spor, meditasyon…): yeni alışkanlık ekler, bugün yapıldığını işaretler (yaptim), işareti kaldırır (geri_al), siler ya da serileri ve bu haftayı söyler (listele).",
            [("islem", "string", "ekle, yaptim, geri_al, sil ya da listele", true), ("ad", "string", "Alışkanlığın adı", false)]),
        Tool("harcama", "Harcama kaydı: harcama ekler (tutar TL ve ne için), bugün/hafta/ay harcamalarını kategori kategori özetler, son harcamayı (açıklama verilirse o türden son harcamayı) siler, aylık bütçe koyar ya da hepsini Excel'e (CSV) aktarır.",
            [("islem", "string", "ekle, ozet, sil_son, butce ya da disa_aktar", true), ("tutar", "number", "TL cinsinden tutar (ekle ve butce için)", false),
             ("aciklama", "string", "Ne için, ör. kahve, market", false), ("donem", "string", "bugun, dun, hafta (bu hafta), gecen_hafta, ay ya da gecen_ay", false),
             ("kategori", "string", "Özet için kategori ya da sözcük, ör. market", false)]),
    ];

    private readonly Dictionary<string, JsonArray> _toolSets = new(StringComparer.Ordinal);

    /// <summary>Soru için gönderilecek araç tanımları (bkz. <see cref="ToolRouter"/>); aynı küme tekrar kurulmaz.</summary>
    public JsonArray DefinitionsFor(string question, bool everything, IEnumerable<string>? recent = null)
    {
        if (ToolRouter.Select(question, everything, recent) is not { } names)
        {
            return Definitions;
        }

        var key = string.Join(',', names.Order(StringComparer.Ordinal));
        lock (_toolSets)
        {
            if (_toolSets.TryGetValue(key, out var cached))
            {
                return cached;
            }

            var subset = new JsonArray([.. Definitions.Where(node => node?["function"]?["name"]?.GetValue<string>() is { } name && names.Contains(name)).Select(node => node!.DeepClone())]);
            if (_toolSets.Count > 64)
            {
                _toolSets.Clear();
            }

            _toolSets[key] = subset;
            return subset;
        }
    }

    /// <summary>
    /// Prova: ölçüm düzeneklerinde bilgisayarda iz bırakan araçlar (uygulama açma, ses, pano…) gerçekten çalıştırılmaz.
    /// Dönen metin aracın sonucu sayılır; null ise araç normal çalışır. Uygulamada hep null'dır.
    /// </summary>
    public Func<string, IReadOnlyDictionary<string, string>, string?>? Rehearsal { get; set; }

    public async Task<string> ExecuteAsync(ToolCall call, CancellationToken cancellationToken)
    {
        call = call with { Arguments = Shielded(call.Name, call.Arguments) };
        if (Guard(call) is { } held)
        {
            return held;
        }

        return Untrusted(call.Name, await RunToolAsync(call, cancellationToken).ConfigureAwait(false));
    }

    /// <summary>Aracı denetimsiz çalıştırır (kalkan ve gizlilik temizliği <see cref="ExecuteAsync"/>'te).</summary>
    private async Task<string> RunToolAsync(ToolCall call, CancellationToken cancellationToken)
    {
        if (Rehearsal?.Invoke(call.Name, call.Arguments) is { } staged)
        {
            return staged;
        }

        try
        {
            return call.Name switch
            {
                "saat_ve_tarih" => DateTime.Now.ToString("d MMMM yyyy dddd, HH:mm", Turkish),
                "uygulama_ac" => OpenApp(Argument(call, "ad")),
                "web_sitesi_ac" => OpenWebsite(Argument(call, "adres")),
                "web_ara" => Search(Argument(call, "sorgu")),
                "medya" => await MediaAsync(Argument(call, "komut"), Argument(call, "deger")).ConfigureAwait(false),
                "hava_durumu" => await WeatherAsync(Argument(call, "sehir"), cancellationToken,
                    int.TryParse(Argument(call, "gun"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var days) ? days : 2).ConfigureAwait(false),
                "zamanlayici" => Simplify(Argument(call, "islem")) switch
                {
                    "iptal" => CancelTimers(DateTime.Now),
                    "kalan" => TimeLeft(DateTime.Now).Text,
                    _ => StartTimer(Argument(call, "dakika"), Argument(call, "not"))
                },
                "kronometre" => StopwatchCommand(Argument(call, "islem")).Text,
                "ekrana_bak" => await LookAtScreenAsync(Argument(call, "soru"), Flag(call, "tum_ekran"), cancellationToken).ConfigureAwait(false),
                "zaman_tuneli" => TimelineAnswer(Argument(call, "zaman")),
                "goster" => await ShowOnScreenAsync(Argument(call, "hedef"), cancellationToken).ConfigureAwait(false),
                "windows_ayar" => await WindowsSettingAsync(Argument(call, "islem"), Argument(call, "deger")).ConfigureAwait(false),
                "onumdeki" => await FrontAsync(Argument(call, "islem"), Argument(call, "soru"), cancellationToken).ConfigureAwait(false),
                "okuduklarim" => await ReadingAsync(Argument(call, "islem"), Argument(call, "soru"), Argument(call, "ad"), Argument(call, "zaman"), cancellationToken).ConfigureAwait(false),
                "yazi" => await WriteAsync(Argument(call, "islem"), Argument(call, "icerik"), Argument(call, "dil"), cancellationToken).ConfigureAwait(false),
                "pano" => await ClipboardAsync(Argument(call, "islem"), Argument(call, "dil"), cancellationToken).ConfigureAwait(false),
                "hatirla" => Remember(Argument(call, "bilgi")),
                "unut" => Forget(Argument(call, "konu")),
                "dosya_bul" => FindFiles(call),
                "dosya_ac" => OpenFound(Argument(call, "numara"), Flag(call, "klasorde_goster")),
                "sistem_durumu" => await SystemAsync(cancellationToken).ConfigureAwait(false),
                "rutin" => await RunRoutineAsync(Argument(call, "ad"), cancellationToken).ConfigureAwait(false),
                "gunluk_ozet" => await BriefingAsync(cancellationToken).ConfigureAwait(false),
                "gecmis" => History(Argument(call, "gun"), Argument(call, "ara")),
                "durum_raporu" => (await StatusReportAsync(cancellationToken).ConfigureAwait(false)).Text,
                "bilgisayar" => SystemCommand(Argument(call, "islem"), Argument(call, "dakika")).Text,
                "nobet" => (await WatchCommandAsync(Argument(call, "islem"), Argument(call, "derece"), cancellationToken).ConfigureAwait(false)).Text,
                "haberler" => (await NewsAsync(Argument(call, "kategori"), cancellationToken).ConfigureAwait(false)).Text,
                "arastirma_raporu" => ResearchCommand("hazirla", Argument(call, "konu")).Text,
                "takvim" => (await CalendarCommandAsync(Argument(call, "gun"), cancellationToken).ConfigureAwait(false)).Text,
                "yapilacaklar" => TodoCommand(Argument(call, "islem"), Argument(call, "metin"), Argument(call, "zaman"))?.Text ?? "Listede böyle bir iş yok.",
                "pencere" => WindowCommand(Argument(call, "islem")).Text,
                "belgelerde_ara" => await Task.Run(() => SearchDocuments(Argument(call, "soru")), cancellationToken).ConfigureAwait(false),
                "belge_oku" => await Task.Run(() => ReadDocument(Argument(call, "ad")), cancellationToken).ConfigureAwait(false),
                "dosya_kaydet" => SaveDocument(Argument(call, "ad"), Argument(call, "icerik")),
                "bilgi" => await EncyclopediaAsync(Argument(call, "konu"), Argument(call, "ayrinti"), cancellationToken).ConfigureAwait(false),
                "steam" => SteamAnswer(Argument(call, "islem")),
                "kamera" => await LookThroughCameraAsync(Argument(call, "soru"), cancellationToken).ConfigureAwait(false),
                "ses_testi" => VoiceCheckReport?.Invoke() ?? "Mikrofonun durumunu şu an okuyamıyorum.",
                "ekran_suresi" => ScreenTimeCommand(Argument(call, "gun"), Argument(call, "uygulama")).Text,
                "rahatsiz_etme" => QuietCommand(Argument(call, "islem"), Argument(call, "dakika"), Argument(call, "baslangic")),
                "kosullu_hatirlatici" => TriggeredReminder(Argument(call, "kosul"), Argument(call, "metin")),
                "otomasyon" => AutomationCommand(Argument(call, "islem"), Argument(call, "tetik"), Argument(call, "deger"), Argument(call, "eylem"), Argument(call, "sessiz")).Text,
                "haftalik_ozet" => WeeklyReview(),
                "sonra_oku" => ReadLater(Argument(call, "islem")),
                "sarki_kaydet" => await SaveSongAsync().ConfigureAwait(false),
                "odak_hedefi" => FocusGoal(Argument(call, "dakika")),
                "eposta_taslagi" => await EmailDraftAsync(Argument(call, "alici"), Argument(call, "konu"), Argument(call, "metin"), Argument(call, "istek"), cancellationToken).ConfigureAwait(false),
                "pomodoro" => PomodoroCommand(Argument(call, "islem"), Argument(call, "adet")),
                "ruh_hali" => MoodCommand(Argument(call, "puan"), Argument(call, "kelime")),
                "temizlik" => (await Task.Run(CleanupOffer, cancellationToken).ConfigureAwait(false)).Text,
                "kontrol_listesi" => StartChecklist(Argument(call, "ad")).Text,
                "disk_analizi" => await Task.Run(DiskReport, cancellationToken).ConfigureAwait(false),
                "gunluk" => JournalCommand(Argument(call, "islem"), Argument(call, "metin"), Argument(call, "donem")),
                "liste" => ListCommand(Argument(call, "islem"), Argument(call, "ad"), Argument(call, "oge")),
                "masa_duzeni" => (await WorkspaceCommandAsync(Argument(call, "islem"), Argument(call, "ad"), cancellationToken).ConfigureAwait(false)).Text,
                "rutin_zamanla" => ScheduleRoutine(Argument(call, "ad"), Argument(call, "zaman")),
                "rutin_olustur" => CreateRoutine(Argument(call, "ad"), Argument(call, "adimlar"), Argument(call, "zaman")),
                "linguaflow" => await LinguaFlowAsync(Argument(call, "islem"), cancellationToken).ConfigureAwait(false),
                "canli_altyazi" => CaptionsCommand(Argument(call, "islem"), Argument(call, "kaynak"), Argument(call, "ceviri")).Text,
                "video_ac" => await OpenVideoAsync(Argument(call, "arama"), cancellationToken).ConfigureAwait(false),
                "spotify_cal" => await PlaySpotifyAsync(Argument(call, "arama"), cancellationToken).ConfigureAwait(false),
                "doviz" => await ExchangeRatesAsync(Argument(call, "birim"), cancellationToken).ConfigureAwait(false),
                "ritim" => RhythmCommand(Argument(call, "islem"), Argument(call, "dakika"), Argument(call, "is"), Argument(call, "donem")).Text,
                "hatirlatici" => ReminderCommand(Argument(call, "islem"), Argument(call, "zaman"), Argument(call, "metin")),
                "not" => NoteCommand(Argument(call, "islem"), Argument(call, "metin")),
                "hesap" => SpokenMath.Answer(Argument(call, "soru")) ?? "Bu hesabı çözemedim; sayıları ve işlemi açıkça söyle.",
                "gun_sayaci" => CountdownAnswer(Argument(call, "hedef")),
                "ozel_gunler" => SpecialDaysCommand().Text,
                "geri_sar" => await RewindAsync(Argument(call, "saniye"), cancellationToken).ConfigureAwait(false),
                "her_yerde_ara" => SearchEverywhere(Argument(call, "sorgu")).Text,
                "haftalik_rapor" => WeeklyReportFile().Text,
                "ne_yapayim" => NextAction().Text,
                "geri_al" => UndoCommand(Argument(call, "islem")).Text,
                "pano_kaydet" => SaveClipboard(Argument(call, "islem"), Argument(call, "ad"))?.Text ?? "Panoya bakamadım.",
                "kelime_cevir" => (await WordMeaningAsync(Argument(call, "islem"), Argument(call, "kelime"), cancellationToken).ConfigureAwait(false))?.Text ?? "Kelimeyi bulamadım.",
                "fis" => (await ReceiptAsync(cancellationToken).ConfigureAwait(false)).Text,
                "o_gun" => DayRecall(Argument(call, "gun"))?.Text ?? "Hangi günü kastettiğini anlayamadım; 'dün', 'geçen salı', '3 gün önce' ya da '18 Kasım' gibi söyle.",
                "kacirdiklarim" => MissedAnnouncements().Text,
                "ekran_metni" => (await ScreenTextAsync(cancellationToken).ConfigureAwait(false)).Text,
                "doviz_alarmi" => (await RateAlertCommandAsync(Argument(call, "islem"), Argument(call, "birim"), Argument(call, "deger"), Argument(call, "yon")).ConfigureAwait(false)).Text,
                "uyku_saati" => BedTimeCommand(Argument(call, "islem"), Argument(call, "saat")).Text,
                "sabit_gider" => BillCommand(Argument(call, "islem"), Argument(call, "ad"), Argument(call, "tutar"), Argument(call, "gun"))?.Text ?? "Böyle bir sabit gider ya da iş yok.",
                "sure_siniri" => LimitCommand(Argument(call, "islem"), Argument(call, "ad"), Argument(call, "dakika")).Text,
                "gun_plani" => (await DayPlanAsync(cancellationToken).ConfigureAwait(false)).Text,
                "isle_odak" => FocusOnTask(Argument(call, "is"), Argument(call, "dakika")).Text,
                "baglanti" => (await NetworkCommandAsync(cancellationToken).ConfigureAwait(false)).Text,
                "pano_gorseli" => (await ClipboardImageAsync(Argument(call, "islem"), Argument(call, "soru"), cancellationToken).ConfigureAwait(false)).Text,
                "uygulama_sesi" => await Task.Run(() => AppVolumeCommand(Argument(call, "islem"), Argument(call, "ad"), Argument(call, "deger")).Text, cancellationToken).ConfigureAwait(false),
                "kisaltma" => SnippetCommand(Argument(call, "islem"), Argument(call, "ad"), Argument(call, "metin"))?.Text ?? "Böyle bir kısaltma yok.",
                "aliskanlik" => HabitCommand(Argument(call, "islem"), Argument(call, "ad"))?.Text ?? "Böyle bir alışkanlık takip edilmiyor; eklemek için islem=ekle kullan.",
                "harcama" => ExpenseCommand(Argument(call, "islem"), Argument(call, "tutar"), Argument(call, "aciklama"), Argument(call, "donem"), Argument(call, "kategori")).Text,
                "internette_ara" => await SearchWebAsync(Argument(call, "soru"), cancellationToken).ConfigureAwait(false),
                "sayfayi_oku" => await ReadPageAsync(Argument(call, "adres"), cancellationToken).ConfigureAwait(false),
                // UI Automation çağrıları zaman alabilir; asistanın akışını bekletmesin diye arka planda çalışır.
                "masaustu" => await Task.Run(() => DesktopInfo(Argument(call, "islem"), Argument(call, "uygulama")), cancellationToken).ConfigureAwait(false),
                "masaustu_kontrol" => await Task.Run(() => DesktopControl(Argument(call, "islem"), Argument(call, "hedef"), Argument(call, "metin")), cancellationToken).ConfigureAwait(false),
                _ => $"Böyle bir araç yok: {call.Name}"
            };
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // Aracın kendi zaman aşımı: kullanıcı iptal etmedi, kaynak yanıt vermedi. Model bunu söyleyebilsin.
            return "Hata: kaynak zamanında yanıt vermedi. Kullanıcıya bunu söyle, uydurma.";
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return $"Hata: {exception.Message}";
        }
    }

    private string OpenApp(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return "Uygulama adı söylenmedi.";
        }

        return FindApp(name) is { } app ? Open(app) : $"'{name}' adında bir uygulama bulunamadı.";
    }

    private string OpenWebsite(string address)
    {
        var text = address.Trim();
        if (!text.Contains("://", StringComparison.Ordinal))
        {
            text = "https://" + text;
        }

        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
        {
            return "Geçerli bir web adresi değil.";
        }

        Launch(uri.AbsoluteUri);
        ledger.Record(DataFlow.Outbound, "Tarayıcı", $"{uri.Host} açıldı");
        return $"{uri.Host} açıldı.";
    }

    private string Search(string query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return "Aranacak bir şey söylenmedi.";
        }

        Launch("https://www.google.com/search?q=" + Uri.EscapeDataString(query));
        ledger.Record(DataFlow.Outbound, "Google araması", $"\"{query}\" tarayıcıda arandı");
        return $"'{query}' için arama sonuçları tarayıcıda açıldı.";
    }

    private async Task<string> MediaAsync(string command, string value = "")
    {
        if (Simplify(command) is "sesayarla" or "sesseviyesi")
        {
            return SystemVolume.Apply(Simplify(command) == "sesayarla"
                ? int.TryParse(value.Split('.')[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var level) ? level : -1
                : -1);
        }

        if (Simplify(command) is "necaliyor" or "calan")
        {
            ledger.Record(DataFlow.Local, "Medya", "Çalan şarkının bilgisi Windows'tan okundu");
            return await NowPlaying.DescribeAsync().ConfigureAwait(false);
        }

        var (key, repeat) = Simplify(command) switch
        {
            "oynatduraklat" or "oynat" or "duraklat" or "durdur" => (VirtualKey.PlayPause, 1),
            "sonraki" => (VirtualKey.Next, 1),
            "onceki" => (VirtualKey.Previous, 1),
            "sesac" or "sesiac" => (VirtualKey.VolumeUp, 5),
            "seskis" or "sesikis" => (VirtualKey.VolumeDown, 5),
            "sessiz" => (VirtualKey.Mute, 1),
            _ => ((VirtualKey)0, 0)
        };
        if (repeat == 0)
        {
            return $"Bilinmeyen medya komutu: {command}";
        }

        for (var index = 0; index < repeat; index++)
        {
            NativeMethods.keybd_event((byte)key, 0, 0, 0);
            NativeMethods.keybd_event((byte)key, 0, 2, 0);
        }

        return "Tamam.";
    }

    /// <param name="days">Tahmin günü sayısı (2–7); haftalık sorular için 7.</param>
    private async Task<string> WeatherAsync(string city, CancellationToken cancellationToken, int days = 2)
    {
        var forecast = await FetchForecastAsync(city, days, cancellationToken).ConfigureAwait(false);
        if (forecast is null)
        {
            return $"'{(string.IsNullOrWhiteSpace(city) ? Settings.City : city)}' bulunamadı.";
        }

        static string Degrees(double value) => Math.Round(value).ToString(CultureInfo.InvariantCulture);
        string Day(ForecastDay day, int index)
        {
            var label = index switch { 0 => "Bugün", 1 => "Yarın", _ => day.Date.ToString("dddd d MMMM", Turkish) };
            return $"{label}: {WeatherCodes.Describe(day.Code)}, {Degrees(day.Min)}–{Degrees(day.Max)} derece, " +
                   $"yağış ihtimali yüzde {Degrees(day.RainChance)}" + (day.Rain >= 0.1 ? $", {day.Rain.ToString("0.#", Turkish)} mm yağış" : "");
        }

        return $"{forecast.Place}: şu an {Degrees(forecast.Temperature)} derece (hissedilen {Degrees(forecast.Feels)}), " +
               $"{WeatherCodes.Describe(forecast.Code)}, rüzgâr {Degrees(forecast.Wind)} km/sa.\n" +
               string.Join('\n', forecast.Days.Select(Day));
    }

    /// <summary>Panelden zamanlayıcı ("5 dk"); sesli "5 dakika sonra haber ver" ile aynı yol.</summary>
    public string StartPanelTimer(double minutes, string note = "") => TimerSpeech(minutes.ToString(CultureInfo.InvariantCulture), note.Trim());

    private string StartTimer(string minutesText, string note)
    {
        if (!double.TryParse(minutesText, NumberStyles.Float, CultureInfo.InvariantCulture, out var minutes) || minutes <= 0 || minutes > 24 * 60)
        {
            return "Geçerli bir süre söylenmedi.";
        }

        // Hatırlatma kalıcıdır: Friday kapanıp açılsa da kaybolmaz. Notsuzsa "10 dakika doldu." diye söylenir.
        var now = DateTime.Now;
        reminders.Add(now.AddMinutes(minutes), note.Trim(), now, timer: true);
        EnsureReminderClock();
        AimReminderClock();
        ledger.Record(DataFlow.Local, "Hatırlatma", $"{TurkishGrammar.Duration(minutes)} sonrasına kuruldu");
        return $"{minutes.ToString("0.#", Turkish)} dakikalık zamanlayıcı kuruldu.";
    }

    private async Task<string> SystemAsync(CancellationToken cancellationToken)
    {
        ledger.Record(DataFlow.Local, "Sistem", "İşlemci, bellek ve disk kullanımı okundu");
        return await SystemStatus.DescribeAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<string> LinguaFlowAsync(string action, CancellationToken cancellationToken)
    {
        var start = Simplify(action) is not ("durdur" or "kapat" or "bitir");
        ledger.Record(DataFlow.Local, "LinguaFlow", start ? "Canlı çeviri başlatıldı" : "Canlı çeviri durduruldu");
        return await LinguaFlowLauncher.ToggleAsync(Settings.LinguaFlowPath, start, cancellationToken).ConfigureAwait(false);
    }

    private async Task<JsonNode?> GetJsonAsync(string url, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(8));
        var text = await http.GetStringAsync(new Uri(url), timeout.Token).ConfigureAwait(false);
        return JsonNode.Parse(text);
    }

    private static string Round(JsonNode? value) =>
        Math.Round(value?.GetValue<double>() ?? 0).ToString(CultureInfo.InvariantCulture);

    private static void Launch(string target) =>
        Process.Start(new ProcessStartInfo(target) { UseShellExecute = true })?.Dispose();

    private static IEnumerable<string> StartMenuShortcuts()
    {
        foreach (var folder in new[] { Environment.SpecialFolder.CommonStartMenu, Environment.SpecialFolder.StartMenu })
        {
            var root = Environment.GetFolderPath(folder);
            if (!Directory.Exists(root))
            {
                continue;
            }

            foreach (var file in Directory.EnumerateFiles(root, "*.lnk", SearchOption.AllDirectories))
            {
                var name = Path.GetFileNameWithoutExtension(file);
                // Kaldırma kısayolları asla açılmaz.
                if (!name.Contains("uninstall", StringComparison.OrdinalIgnoreCase)
                    && !name.Contains("kaldır", StringComparison.OrdinalIgnoreCase))
                {
                    yield return file;
                }
            }
        }
    }

    /// <summary>"Visual Studio Code" ile "visual studio kod" gibi söylenişleri karşılaştırılabilir yapar.</summary>
    internal static string Simplify(string text) =>
        new(text.ToLower(Turkish)
            .Replace('ı', 'i').Replace('ğ', 'g').Replace('ü', 'u').Replace('ş', 's').Replace('ö', 'o').Replace('ç', 'c')
            .Where(char.IsLetterOrDigit)
            .ToArray());

    private static string Argument(ToolCall call, string name) =>
        call.Arguments.TryGetValue(name, out var value) ? value : "";

    private static bool Flag(ToolCall call, string name) =>
        Simplify(Argument(call, name)) is "true" or "evet" or "1";

    private static JsonObject Tool(string name, string description, (string Name, string Type, string Description, bool Required)[] parameters)
    {
        var properties = new JsonObject();
        var required = new JsonArray();
        foreach (var parameter in parameters)
        {
            properties[parameter.Name] = new JsonObject { ["type"] = parameter.Type, ["description"] = parameter.Description };
            if (parameter.Required)
            {
                required.Add(parameter.Name);
            }
        }

        return new JsonObject
        {
            ["type"] = "function",
            ["function"] = new JsonObject
            {
                ["name"] = name,
                ["description"] = description,
                ["parameters"] = new JsonObject { ["type"] = "object", ["properties"] = properties, ["required"] = required }
            }
        };
    }

    private enum VirtualKey : byte
    {
        Mute = 0xAD,
        VolumeDown = 0xAE,
        VolumeUp = 0xAF,
        Next = 0xB0,
        Previous = 0xB1,
        PlayPause = 0xB3
    }

    private static partial class NativeMethods
    {
        [LibraryImport("user32.dll")]
        internal static partial void keybd_event(byte bVk, byte bScan, uint dwFlags, nuint dwExtraInfo);
    }
}
