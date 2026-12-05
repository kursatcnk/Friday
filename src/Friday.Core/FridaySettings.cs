namespace Friday.Core;

/// <summary>data\settings.json içeriği. Dosya yoksa varsayılanlarla oluşturulur.</summary>
public sealed class FridaySettings
{
    /// <summary>En güncel ayar sürümü. Eski dosyalar açılışta bu sürüme taşınır (yeni rutinler, yeni varsayılanlar).</summary>
    public const int CurrentVersion = 5;

    /// <summary>Dosyanın ayar sürümü; sürümsüz eski dosyalar 0 sayılır.</summary>
    public int SettingsVersion { get; set; }

    public string AssistantName { get; set; } = "Friday";

    /// <summary>Asistanın sana nasıl hitap edeceği; boşsa isimsiz konuşur.</summary>
    public string UserName { get; set; } = "";

    /// <summary>Pano geçmişi: kopyalanan son 30 metin yalnızca bellekte tutulur ("2. kopyaladığımı yapıştır"). Varsayılan kapalı.</summary>
    public bool ClipboardHistory { get; set; }

    /// <summary>Alışkanlık önerileri: hep aynı saatlerde açtığın rutini ya da uygulamayı o saat gelince önerir.</summary>
    public bool HabitSuggestions { get; set; } = true;

    /// <summary>Başka bir uygulama mikrofonu kullanınca (görüşme) rahatsız etme açılır, uyandırma kelimesi duraklar.</summary>
    public bool MeetingQuiet { get; set; } = true;

    /// <summary>Takip edilen alışkanlığın serisi (ya da haftalık hedefi) tehlikedeyse akşam bir kez hatırlatılır.</summary>
    public bool HabitReminders { get; set; } = true;

    /// <summary>Akşam 21.30–23.00 arası bir kez "Günün nasıl geçti?" diye sorulur, cevap günlüğe yazılır.</summary>
    public bool JournalPrompt { get; set; } = true;

    /// <summary>İndirilen belgelerden hatırlatma önerisi: İndirdiğin bir fatura, bilet ya da ödev belgesinde son ödeme, kalkış ya da teslim tarihi bulursa hatırlatma kurmayı önerir. Belge yalnızca bu bilgisayarda okunur.</summary>
    public bool DownloadOffers { get; set; } = true;

    /// <summary>Alışkanlıktan rutin önerisi: Birkaç gündür sabah ilk iş hep aynı uygulamaları açıyorsan bunları bilgisayar açılınca kendiliğinden açan bir rutin kurmayı önerir (günde en fazla bir kez).</summary>
    public bool RoutineIdeas { get; set; } = true;

    /// <summary>Sistem sağlığı uyarıları: Bellek uzun süre doluysa en çok kullanan uygulamayı kapatmayı, sistem sürücüsü dolmak üzereyse disk analizini önerir. Aynı uyarı en fazla 6 saatte bir gelir.</summary>
    public bool HealthAlerts { get; set; } = true;

    /// <summary>Odak bitince bildirim özeti: Odak ya da pomodoro bitince, o sırada gelen Windows bildirimlerini uygulamaya göre tek cümlede özetler. Mesajların içeriği okunmaz.</summary>
    public bool FocusNotifications { get; set; } = true;

    /// <summary>Kapatmadan önce kontrol: "Bilgisayarı kapat" dediğinde önce kaydedilmemiş belge, süren indirme ve yarının ilk etkinliğine bakar; bir şey varsa kapatmadan önce sorar.</summary>
    public bool ShutdownCheck { get; set; } = true;

    /// <summary>Uzaklaşınca kilitle: Bilgisayardan 3 dakikadan uzun süre uzaklaştığını anlayınca ekranı kilitler. Sunum ya da film sırasında, tam ekrandayken kilitlemez.</summary>
    public bool LockWhenAway { get; set; }

    /// <summary>Yarına hazırlık: Akşam bir kez yarının ilk etkinliklerini, son günü yarın olan işleri ve havayı tek cümlede söyler.</summary>
    public bool TomorrowPrep { get; set; } = true;

    /// <summary>Canlı altyazı: "Canlı altyazı aç" deyince bilgisayardan gelen sesi (video, ders, toplantı) ya da mikrofonu bu bilgisayarda yazıya döküp ekranın altında gösterir. Ses kaydedilmez, hiçbir yere gönderilmez.</summary>
    public bool LiveCaptions { get; set; } = true;

    /// <summary>Altyazıyı çevir: Türkçe olmayan konuşmayı yerel dil modeliyle Türkçeye çevirip altyazının altında gösterir.</summary>
    public bool CaptionTranslate { get; set; } = true;

    /// <summary>Tercüman modu: "tercüman modunu aç" deyince mikrofondaki konuşma iki yönlü çevrilip sesli söylenir.</summary>
    public bool Interpreter { get; set; } = true;

    /// <summary>Tercümanda karşı tarafın dili (Whisper kodu: en, de, ru, ar…); sesle başka dil söylenirse o kullanılır.</summary>
    public string InterpreterLanguage { get; set; } = "en";

    /// <summary>"Ekrana bak" kartı: Friday'in baktığı görüntüyü ve cevabını kendi penceresinde kısa süre gösterir.</summary>
    public bool ScreenLookCard { get; set; } = true;

    /// <summary>Dosya zaman makinesi: seçilen klasörlerdeki dosyalar değiştikçe bir kopyası D: sürücüsündeki veri klasörüne sürüm olarak konur; "raporun dünkü halini getir" eski hâli asılın yanına koyar.</summary>
    public bool FileHistory { get; set; }

    /// <summary>Zaman makinesinin izlediği klasörler; boşsa Belgeler ve Masaüstü.</summary>
    public List<string> FileHistoryFolders { get; set; } = [];

    /// <summary>Zaman makinesinin toplam yer sınırı (GB): 5, 10 ya da 25.</summary>
    public int FileHistoryMaxTotalGb { get; set; } = 10;

    /// <summary>Sürümlerin saklanma süresi (gün): 30, 90 ya da 180.</summary>
    public int FileHistoryKeepDays { get; set; } = 180;

    /// <summary>Sürümü alınacak en büyük dosya (MB): 50, 200 ya da 500.</summary>
    public int FileHistoryMaxFileMb { get; set; } = 200;

    /// <summary>Saklanmayacak uzantılar, virgülle (".psd, .zip"); boş olabilir.</summary>
    public string FileHistoryExcluded { get; set; } = "";

    /// <summary>Telefona gönder: dosya, bağlantı ya da metin için aynı Wi-Fi'daki telefonun okutacağı tek kullanımlık, 10 dakikalık bir QR bağlantısı.</summary>
    public bool PhoneSend { get; set; } = true;

    /// <summary>Telefon bağlantısının geçerlilik süresi (dakika): 5, 10 ya da 30.</summary>
    public int PhoneLinkMinutes { get; set; } = 10;

    /// <summary>Telefondan gelenlerin klasörü; boşsa İndirilenler › Telefondan.</summary>
    public string PhoneInboxFolder { get; set; } = "";

    /// <summary>Telefondan dosya gelince: "sor" (klasörü açayım mı), "ac" (klasörü aç) ya da "sessiz".</summary>
    public string PhoneArrival { get; set; } = "sor";

    /// <summary>Telefondan gelecek tek dosyanın üst sınırı (GB): 1, 4 ya da 10.</summary>
    public int PhoneMaxFileGb { get; set; } = 4;

    /// <summary>Bağlamlı hatırlatma: "buna yarın tekrar bakmamı hatırlat" denince öndeki dosya, sayfa ya da pencere de saklanır; vakti gelince "Açayım mı?" diye sorulur.</summary>
    public bool ContextReminders { get; set; } = true;

    /// <summary>Metin kısaltmaları: ad → metin ("imza" → "Saygılarımla, …"); "imzamı yaz" deyince açık pencereye yazılır.</summary>
    public Dictionary<string, string> Snippets { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Kullanıcının "X adını öğren" diyerek öğrettiği adlar; Whisper bunları doğru duysun diye ipucuna yazılır.</summary>
    public List<string> HearingWords { get; set; } = [];

    /// <summary>Yazarken kısaltmayı genişleten kısayol: kısaltmanın adını yaz, bu tuşlara bas.</summary>
    public string SnippetHotkey { get; set; } = "Ctrl+Alt+K";

    /// <summary>Günlük uygulama süresi sınırları: ekran süresindeki ad → dakika ("YouTube" → 60).</summary>
    public Dictionary<string, int> AppLimits { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>15 dakikadan uzun bir görüşme bitince "not almak ister misin?" diye sorulur.</summary>
    public bool MeetingNotes { get; set; } = true;

    /// <summary>Kur alarmları: "dolar 45 lirayı geçince haber ver".</summary>
    public List<RateAlert> RateAlerts { get; set; } = [];

    /// <summary>Uyku saati ("23:30"); boşsa hatırlatma yok.</summary>
    public string BedTime { get; set; } = "";

    /// <summary>Ortam seslerinin (yağmur, beyaz gürültü…) ses düzeyi, 0–1.</summary>
    public double AmbientVolume { get; set; } = 0.25;

    /// <summary>Hitap sözü ("patron", "Kürşat Bey"); boşsa adınla ya da hitapsız konuşur. Her cümlede değil, ara sıra.</summary>
    public string AddressAs { get; set; } = "";

    public string Hotkey { get; set; } = "Ctrl+Alt+F";

    /// <summary>Hızlı komut kutusu: her yerden açılan küçük bir yazı kutusu (Raycast/Spotlight gibi). Boşsa kapalıdır.</summary>
    public string QuickAskHotkey { get; set; } = "Ctrl+Alt+Space";

    /// <summary>Windows açılınca Friday tepside sessizce başlar (yalnızca kullanıcının kayıt defterindeki Run girdisi).</summary>
    public bool StartWithWindows { get; set; }

    /// <summary>Dosya Gezgini'nde belgelere sağ tık: "Friday ile özetle / Türkçeye çevir / ne anlatıyor".</summary>
    public bool ExplorerMenu { get; set; }

    /// <summary>
    /// Uyandırma kelimesi: "hey_friday" ("Hey Friday") deyince kısayola basılmış gibi dinlemeye başlar. Boş bırakılırsa kapalıdır ve
    /// mikrofon yalnızca kısayolla açılır. Açıkken mikrofon sürekli açıktır ama ses 80 ms'lik parçalar halinde yalnızca
    /// bellekte işlenip atılır; kaydedilmez, hiçbir yere gönderilmez.
    /// </summary>
    public string WakeWord { get; set; } = "hey_friday";

    /// <summary>Uyandırma kelimesinin eşik puanı (0–1). Yanlışlıkla uyanıyorsa artır, duymuyorsa azalt.</summary>
    public double WakeWordThreshold { get; set; } = 0.5;

    /// <summary>
    /// Ritim koçu: aralıksız çalışmayı ölçer, doğal bir duraksamada mola önerir, moladan dönünce kaldığın yeri söyler.
    /// Yalnızca son klavye/fare kullanım zamanı okunur.
    /// </summary>
    public bool Rhythm { get; set; } = true;

    /// <summary>Bu kadar dakika aralıksız çalışınca mola önerilir.</summary>
    public int BreakEveryMinutes { get; set; } = 50;

    /// <summary>"Mola ver" denince mola kaç dakika sürer.</summary>
    public int BreakMinutes { get; set; } = 5;

    /// <summary>Günün ilk oturuşunda (sabah) hava ve yaklaşan tarihlerle kısa bir karşılama.</summary>
    public bool MorningGreeting { get; set; } = true;

    /// <summary>Whisper konuşma dili ("tr", "en" ya da "auto").</summary>
    public string Language { get; set; } = "tr";

    /// <summary>Boşsa D:\LinguaFlowModels ya da D:\Friday\models\whisper içindeki Large v3 Turbo kullanılır.</summary>
    public string WhisperModelPath { get; set; } = "";

    /// <summary>
    /// Sohbet modeli: gemma4:e4b'nin görme modülü olmayan varyantı (~1,2 GB daha az VRAM). Yoksa açılışta
    /// VisionModel'den otomatik oluşturulur.
    /// </summary>
    public string OllamaModel { get; set; } = "friday-text";

    /// <summary>"Ekrana bak" için görme yetenekli model; yalnızca o an yüklenir, sonra boşaltılır.</summary>
    public string VisionModel { get; set; } = "gemma4:e4b";

    /// <summary>
    /// "Akıllı" mod için büyük model (Gemma 4 12B, 7,5 GB). Ayarlarda "Akıl: Akıllı" seçilince sohbet modeli bundan
    /// üretilen görmesiz "friday-smart" olur; "Hızlı" seçilince küçük "friday-text"e dönülür.
    /// </summary>
    public string SmartModel { get; set; } = "gemma4:12b";

    /// <summary>Akıllı modun sohbet modeli adı.</summary>
    public const string SmartTextModel = "friday-smart";

    /// <summary>Hızlı modun sohbet modeli adı.</summary>
    public const string FastTextModel = "friday-text";

    /// <summary>Sohbet modelinin üretildiği asıl model: akıllı modda büyük model, hızlıda görme modeli.</summary>
    public string TextModelSource() => OllamaModel == SmartTextModel ? SmartModel : VisionModel;

    /// <summary>
    /// Bu kadar dakika kullanılmazsa dil modeli, Whisper ve Piper kapanır: VRAM 0'a iner, dil modelinin ~3 GB'lık RAM
    /// payı da boşalır. Modeller dönen bir diskteyse yeniden yükleme 20-30 sn sürebiliyor (gerçek kullanımda 26 sn ölçüldü);
    /// bu yüzden varsayılan 15 dakika. Oyun ya da tam ekran uygulama açıkken modeller zaten 20 sn sonra boşaltılır.
    /// </summary>
    public int GpuIdleMinutes { get; set; } = 15;

    /// <summary>
    /// Oyun, tam ekran video ya da sunum açıkken modeller cevaptan ~20 sn sonra ekran kartından çıkar: Friday yine
    /// tam güçle cevap verir ama oyunun belleğini ve işlemcisini tutmaz.
    /// </summary>
    public bool YieldToFullScreen { get; set; } = true;

    /// <summary>Ekran süresi: öndeki uygulamanın adı 15 sn'de bir sayılır (başlık ve içerik saklanmaz).</summary>
    public bool ScreenTime { get; set; } = true;

    /// <summary>Odak oturumunda YouTube, Netflix, Instagram gibi bir sitede kalınca Friday nazikçe hatırlatır.</summary>
    public bool FocusGuard { get; set; } = true;

    /// <summary>Günlük odak hedefi (dakika); Ritim ekranında ilerleme ve seri olarak görünür.</summary>
    public int FocusGoalMinutes { get; set; } = 120;

    /// <summary>Akşam 20.00 civarı, yarın yağmur ya da aşırı sıcak/soğuk bekleniyorsa haber ver.</summary>
    public bool WeatherAlerts { get; set; } = true;

    /// <summary>20-20-20 göz molası: 20 dakika aralıksız ekran başında kalınca "20 saniye uzağa bak".</summary>
    public bool EyeBreaks { get; set; }

    /// <summary>Haftada bir verilerin yedeği (D:\\Friday-yedekler, son 4 yedek kalır).</summary>
    public bool AutoBackup { get; set; } = true;

    /// <summary>Odak oturumunda çalan ortam sesi (yagmur, beyaz, kahverengi, dalga); boşsa sessiz.</summary>
    public string FocusSound { get; set; } = "";

    /// <summary>Belge hafızası: seçilen klasörlerdeki belgeler yerelde dizinlenir, sorulara kaynak gösterilerek cevap verilir.</summary>
    public bool DocumentMemory { get; set; } = true;

    /// <summary>Okuduklarım: yarım dakikadan uzun bakılan belgelerin metni yerelde saklanır ("geçen hafta okuduğum sözleşme").</summary>
    public bool ReadingMemory { get; set; } = true;

    /// <summary>Bugün ekranındaki kartların sırası (anahtarlar); listede olmayan yeni kartlar sona eklenir.</summary>
    public List<string> HomeOrder { get; set; } = [];

    /// <summary>Bugün ekranında gizlenen kartlar.</summary>
    public List<string> HomeHidden { get; set; } = [];

    /// <summary>Arayüzün vurgu rengi (#RRGGBB) ya da "sistem" (Windows'un vurgusu).</summary>
    public string AccentColor { get; set; } = "sistem";

    /// <summary>"sistem" (Windows'un açık/koyu ayarı), "acik" ya da "koyu".</summary>
    public string Theme { get; set; } = "sistem";

    /// <summary>Arayüz boyutu (0.9 küçük, 1 normal, 1.1 büyük, 1.25 çok büyük).</summary>
    public double UiScale { get; set; } = 1.0;

    /// <summary>Belge hafızasının taradığı klasörler; boşsa Belgeler ve Masaüstü.</summary>
    public List<string> DocumentFolders { get; set; } = [];

    /// <summary>Telefondan erişim: ev ağında küçük bir web sayfası (varsayılan kapalı, gizli anahtarla).</summary>
    public bool RemoteAccess { get; set; }

    public int RemotePort { get; set; } = 8765;

    /// <summary>Telefon bağlantısının gizli anahtarı; ilk açılışta üretilir, Ayarlar'dan yenilenir.</summary>
    public string RemoteKey { get; set; } = "";

    /// <summary>
    /// Arayüzü ekran kartıyla çiz. Kapalıyken (varsayılan) pencereler işlemciyle çizilir: Friday'in arayüzü ekran
    /// kartında hiç bellek tutmaz, oyunla ve dil modeliyle yarışmaz, sürücü takıldığında beyaz pencere sorunu yaşanmaz.
    /// Yeniden başlatınca geçerli olur.
    /// </summary>
    public bool GpuRendering { get; set; }

    /// <summary>
    /// "auto": XTTS kuruluysa XTTS (doğal, yerel), değilse Azure anahtarı varsa Azure, o da yoksa Piper.
    /// "xtts", "azure" ya da "piper" ile sabitlenebilir. Seçilen motor hata verirse o cümle Piper ile okunur.
    /// </summary>
    public string SpeechEngine { get; set; } = "piper";

    /// <summary>Piper'ın ses tonu değişkenliği; yükseldikçe daha canlı, düştükçe daha düz.</summary>
    public double PiperNoiseScale { get; set; } = 0.667;

    /// <summary>Piper'ın hece süresi değişkenliği; yükseldikçe ritim daha insansı, düştükçe daha mekanik.</summary>
    public double PiperNoiseW { get; set; } = 0.9;

    /// <summary>Hafif oda yankısı ve sıcaklık; sentetik sesin "kuru" duyulmasını azaltır. 0 kapatır.</summary>
    public double VoiceRoom { get; set; } = 0.07;

    /// <summary>XTTS'in hazır seslerinden biri (setup sonrası /speakers listesinde).</summary>
    public string XttsSpeaker { get; set; } = "Ana Florence";

    /// <summary>
    /// İsteğe bağlı: 6–15 saniyelik temiz bir .wav kaydı. Verilirse Friday bu sesle konuşur (ses klonlama).
    /// Örnek dosya yalnızca bilgisayarda işlenir.
    /// </summary>
    public string XttsVoiceSample { get; set; } = "";

    /// <summary>Azure Speech anahtarı (ücretsiz F0 katmanı: ayda 500 bin karakter nöral ses).</summary>
    public string AzureSpeechKey { get; set; } = "";

    public string AzureSpeechRegion { get; set; } = "westeurope";

    /// <summary>tr-TR-EmelNeural (kadın) ya da tr-TR-AhmetNeural (erkek).</summary>
    public string AzureVoice { get; set; } = "tr-TR-EmelNeural";

    /// <summary>Friday kendi Ollama sunucusunu bu portta açar; sistemde başka bir Ollama varsa çakışmaz.</summary>
    public int OllamaPort { get; set; } = 11435;

    /// <summary>Boşsa D:\Friday\models\piper\tr_TR-dfki-medium.onnx.</summary>
    public string VoiceModelPath { get; set; } = "";

    /// <summary>1 normal hız; 1,2 daha hızlı, 0,9 daha yavaş.</summary>
    public double SpeechSpeed { get; set; } = 1.0;

    /// <summary>Hava durumu sorulurken şehir söylenmezse kullanılır.</summary>
    public string City { get; set; } = "İstanbul";

    /// <summary>
    /// Takvimin gizli iCal adresi (Google Takvim › Ayarlar › Takvimi entegre et › "iCal biçiminde gizli adres"; Outlook ›
    /// Takvimi yayımla › ICS). Boşsa takvim kapalıdır. Adres yalnızca bu dosyada durur.
    /// </summary>
    public string CalendarUrl { get; set; } = "";

    /// <summary>
    /// Kullanılacak mikrofonun adında geçen sözcük (ör. "Headset"). Boşsa Windows varsayılanı denenir; ondan hiç ses
    /// gelmiyorsa (sanal cihazlar) Friday çalışan mikrofonu kendisi bulur.
    /// </summary>
    public string MicrophoneDevice { get; set; } = "";

    /// <summary>Konuşma bittikten sonra bu kadar sessizlik olursa kayıt durur.</summary>
    public int SilenceMilliseconds { get; set; } = 1200;

    public int MaxRecordSeconds { get; set; } = 20;

    /// <summary>
    /// Bu kadar dakika konuşulmazsa sohbet biter: sonraki soru yeni bir sohbet olarak başlar ve eski konuşma modele
    /// taşınmaz. Eski sohbetler panelde durur, açılıp kaldığı yerden sürdürülebilir.
    /// </summary>
    public int ConversationMemoryMinutes { get; set; } = 30;

    /// <summary>"esprili" (varsayılan), "sade" ya da "resmi".</summary>
    public string Personality { get; set; } = "esprili";

    /// <summary>Cevap bittikten sonra mikrofon bu kadar saniye açık kalır; tuşa basmadan devam sorusu sorulur. 0 kapatır.</summary>
    public int FollowUpSeconds { get; set; } = 4;

    /// <summary>Sohbetler D:\Friday\data\chats altında tutulur (sohbet listesi, arama, "Bugün ne konuştuk?").</summary>
    public bool KeepHistory { get; set; } = true;

    /// <summary>
    /// Geri sar: bilgisayar sesinin son 2 dakikası yalnızca bellekte tutulur; "videoda az önce ne dedi?" diye sorulabilir.
    /// Ses diske yazılmaz, gönderilmez. Kapatılınca tampon silinir.
    /// </summary>
    public bool RewindEnabled { get; set; } = true;

    /// <summary>"Bu videoyu çevir" komutunun açacağı LinguaFlow.</summary>
    public string LinguaFlowPath { get; set; } = @"E:\Github\LinguaFlow\artifacts\publish\win-x64\LinguaFlow.Desktop.exe";

    /// <summary>
    /// Sesli rutinler. Her adım "tür:değer" biçimindedir: uygulama, site, ara, medya, ses, soyle, ozet, ritim, hatirlat,
    /// bekle, linguaflow. Paneldeki Rutinler sayfasından da eklenip düzenlenebilir.
    /// </summary>
    /// <summary>Rutinlerin kendiliğinden çalışma zamanı: ad → "09:00 haftaici", "18:30 hergun" ya da "acilis".</summary>
    public Dictionary<string, string> RoutineSchedules { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Rutinlerin genel kısayolları: ad → "Ctrl+Alt+1". Friday arkadayken de çalışır.</summary>
    public Dictionary<string, string> RoutineHotkeys { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, List<string>> Routines { get; set; } = new(StringComparer.OrdinalIgnoreCase)
    {
        ["çalışma modu"] = ["uygulama:Visual Studio", "site:github.com", "soyle:Çalışma modu hazır. Kolay gelsin."],
        ["günaydın"] = ["ozet"],
        ["mola"] = ["ritim:mola"],
        ["toplantı modu"] = ["ritim:odak 45", "soyle:Toplantıda başarılar."],
        ["iyi geceler"] = ["ritim:durum", "soyle:İyi geceler, yarın görüşürüz."],
    };

    /// <summary>
    /// Özel komutlar: cümlenin herhangi bir yerinde bu ifade geçince adımlar çalışır. "Baha dediğimde 'x' de" diye sesle
    /// ya da Rutinler sayfasından eklenir. Adımlar rutinlerle aynı biçimdedir.
    /// </summary>
    public Dictionary<string, List<string>> Triggers { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Yabancı adların okunuşu (ör. "Claude": "Klod"). Yerleşik sözlüğe ek olarak kullanılır; aynı kelime
    /// yazılırsa yerleşik okunuşu ezer.
    /// </summary>
    public Dictionary<string, string> Pronunciations { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>"uygulama aç" aracı için sesli ad → komut eşlemesi. Burada olmayanlar Başlat menüsünde aranır.</summary>
    public Dictionary<string, string> Apps { get; set; } = new(StringComparer.OrdinalIgnoreCase)
    {
        ["not defteri"] = "notepad.exe",
        ["hesap makinesi"] = "calc.exe",
        ["paint"] = "mspaint.exe",
        ["dosya gezgini"] = "explorer.exe",
        ["görev yöneticisi"] = "taskmgr.exe",
        ["ayarlar"] = "ms-settings:",
    };
}
