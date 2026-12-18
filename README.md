# Friday

Friday, Windows için Türkçe konuşan kişisel bir sesli asistan. **"Hey Friday"** deyince ya da kısayola basınca dinlemeye başlar, sen susunca durur. Uyandırma kelimesi, konuşma tanıma, anlama, düşünme ve konuşma tamamen bilgisayarında çalışır; API anahtarı, abonelik ya da internet gerekmez. Boşta beklerken toplam ~60 MB RAM ve tek çekirdeğin ~%2'sini kullanır.

![Friday konuşurken](docs/images/hud-speaking.png)

## Onu farklı kılan şeyler

| | |
|---|---|
| **"Hey Friday"** | Elin klavyede değilken seslenmen yeterli. Model Friday için bu bilgisayarda eğitildi ve işlemcide çalışır; ses kaydedilmez. Türkçe aksanla ("Hey Fraydey") da tanır. Ayarlardan kapatılır. |
| **Sohbetler** | Her konuşma ayrı bir sohbet olarak saklanır; başlığı ilk sorudan kendiliğinden çıkar. Sol listede Bugün, Dün, Bu hafta diye gruplanır; sabitle, yeniden adlandır, Markdown olarak kaydet ya da sil. Bütün sohbetlerde arama yapılır ("istanbul" yazınca "İstanbul" geçenler de bulunur). Eski bir sohbeti açıp kaldığı yerden sürdürebilirsin; Friday o sohbetin bağlamıyla devam eder. "Yeni sohbet", "konuyu değiştirelim" ya da "sohbeti temizle" demen de yeter. Bir süre konuşmazsan (varsayılan 30 dk) sonraki soru kendiliğinden yeni bir sohbet olur. |
| **Hızlı komut kutusu** | **Ctrl+Alt+Space** ile her yerden küçük bir kutu açılır (Raycast ya da Spotlight gibi): yaz, Enter'a bas, kutu kapanır, cevap köşede görünür ve okunur. Yazdıkça rutinlerin, son sorduğun şeyler ve hazır komutlar süzülür; ok tuşlarıyla seç, Tab ile tamamla. |
| **Yapılacaklar** | "Yapılacaklara ekle: faturayı öde", "yapılacaklarım neler", "faturayı ödedim" (listede eşleşeni bulup tamamlar). Bugün ekranında işaretlenebilir bir liste ve yeni iş kutusu var. "Sunum işini önemli olarak işaretle" bir işi yıldızlar; liste okunurken önemli işler söylenir. Bir işin yanındaki oynat düğmesi ona 25 dakikalık odak başlatır. |
| **Tekrarlayan hatırlatmalar** | "Her gün 9'da ilacımı hatırlat", "hafta içi her gün 18'de spora gitmeyi hatırlat", "her pazartesi 10'da toplantıyı hatırlat". Sabah/akşam denmezse "9'da" sabah dokuzdur. "Her sabah sekizde su içmemi hatırlatır mısın" gibi söyleyişler de tekrarlı kurulur. "Bu akşamki Mert hatırlatmasına gerek kalmadı" yalnızca en yakın eşleşeni siler. |
| **Gezgin, zaman tüneli ve bağlam** | Ayarlardan açılınca belgelere sağ tıklayınca "Friday ile özetle / Türkçeye çevir / ne anlatıyor"; arkasından belgeye dair soru sorulabilir. "Dün öğleden sonra ne yapıyordum", "salı sabahı neye bakıyordum": o saatlerdeki uygulamalar, bakılan belgeler ve biten işler (ekran görüntüsü yok, yalnızca uygulama adları). "Onu sil", "bugün yaptım", "hayır onu değil" az önce konuşulan şeye uygulanır; ne olduğu belli değilse Friday sorar. "Her ayın 1'inde", "hafta sonu", "yarından sonra" hatırlatmaları. |
| **Haftalık program ve Steam** | "Salı 10.25'e okul yaz, çarşamba 10.22'ye deneme yaz, cumartesiye deneme yaz": bütün hafta tek cümlede ajandaya girer. "Steam'de güncellemem gereken oyunlar", "en çok yer kaplayan oyunlarım", "en son ne oynadım", "3 aydır açmadığım oyunlar": Steam'in kendi dosyalarından, ekrana bakmadan. Hatırlatma onayları doğal Türkçe ("yarın 15:00'te süt almaya gitmeni hatırlatırım"), sohbette kalın yazı ve maddeler düzgün görünür. |
| **Windows ve ekran** | "Bluetooth'u kapat", "performans modunu aç", "ekranı çoğalt" (projeksiyon), "ses ayarlarını aç". "Kaydet düğmesi nerede" öğeyi ekranda çerçeveyle işaretler, hiçbir şeye tıklamaz. Ekranla ilgili sorular önce pencerenin yazısından cevaplanır (1 sn); görme modeli yalnızca gerektiğinde yüklenir. |
| **Sesle düzenleme** | "Kira işini sil", "sunum işini yarına ertele", "son notumu sil", "market harcamamı sil", "son hatırlatmayı sil", "zamanlayıcıyı iptal et", "ajandama cuma 3'te dişçi ekle". Silinen her şey "geri al" ya da Ctrl+Z ile döner. Listede olmayan bir iş istenirse başka bir iş kapatılmaz, "bulamadım" denir. Saat söylenmeyen hatırlatmada "Ne zaman?" diye sorar; "hayır 10'da", "yanlış, 60 liraydı", "onu iptal et" az önceki işi düzeltir. "Pilim ne durumda" ve "parlaklığı azalt" da hızlı yoldan cevaplanır. |
| **Önceden hatırlatma ve "ne zamandı"** | "Yarın sabah 9'da dişçi var, bir saat önce hatırlat" 08:00'e kurulur ("15 dakika önceden", "iki gün önce" da olur). "Dişçiye ne zaman gidiyordum", "toplantı ne zamandı" kayıtlı hatırlatmalardan cevaplanır. |
| **Ortam sesleri** | "Yağmur sesi aç", "30 dakika beyaz gürültü aç", "dalga / şömine / rüzgâr sesi aç". Sesler dosya değil, o an bilgisayarda üretilir; Friday dinlerken ve konuşurken kısılır, süre dolunca yavaşça kapanır. "Odak modu" şablonu yağmurla başlar. |
| **Alışkanlıklar** | Birkaç gündür aynı saatlerde açtığın bir rutini ya da uygulamayı o saat gelince önerir ("Genelde bu saatlerde çalışma modu rutinini çalıştırıyorsun. Çalıştırayım mı?") ve cevabını dinler. Ayarlardan kapatılır. |
| **Zamanlanmış rutinler** | Bir rutin her gün, hafta içi ya da hafta sonu belirli saatte, ya da "Friday açılınca" kendiliğinden çalışır; Ctrl+Alt+1…9 kısayoluyla Friday arkadayken bile tek tuşla başlar. Sesle de olur: "çalışma modunu hafta içi her gün 9'da çalıştır". Yeni adımlar: uygulama kapat, dosya/klasör aç, pencereyi yerleştir, masa düzenini kur. |
| **Masa düzenleri** | Pencereleri yerleştir, "kodlama masasını kaydet" de. Sonra "kodlama masasını kur" deyince kapalı programlar açılır ve her pencere kaydedildiği ekrana, yere ve boyuta geri konur. "Masalarım", "oyun masasını sil". Yalnızca program yolu ve pencere yeri saklanır. |
| **Ekran süresi** | "Bugün ne kadar bilgisayardaydım", "dün en çok ne kullandım", "bugün ne kadar YouTube izledim". Bugün ekranında en çok kullanılan 5 uygulama çubuklarla görünür. Öndeki uygulamanın adı 15 sn'de bir sayılır; başlıklar saklanmaz, 2 dakika dokunulmazsa sayılmaz. |
| **Odak bekçisi** | Odak oturumundayken YouTube, Netflix, Instagram gibi bir sitede kalırsan bir kez, nazikçe hatırlatır ve kaç dakika kaldığını söyler. |
| **Vikipedi'den doğrulama** | Kişi, yer, uzunluk, nüfus, tarih gibi ansiklopedik sorularda model emin değilse Vikipedi özetine bakar; sayı uydurmak yerine kaynağa gider. |
| **Belge hafızası** | "Kira sözleşmesinde iptal şartı neydi?", "raporda bütçe kaçtı?", "sunumu özetle". Belgeler ve Masaüstü (ya da seçtiğin klasörler) bu bilgisayarda dizinlenir: PDF, Word, Excel, PowerPoint, metin, Markdown, HTML, RTF. Friday cevabı hangi dosyadan aldığını söyler. Hiçbir şey indirilmez ya da dışarı gitmez: PDF ve Office okuyucusu Friday'in içinde, arama Türkçe eklere uygun yerel bir dizinle (BM25) yapılır. Tarama düşük öncelikle, açılıştan 2 dakika sonra ve saatte bir; yalnızca değişen dosyalar yeniden okunur. |
| **Ajan modu** | "Dün indirdiğim PDF'i bul, özetle ve notlarıma ekle", "raporu oku, üç maddede özetle ve kaydet". Çok adımlı istekleri tanır, önce planı tek cümleyle söyler, araçları sırayla çalıştırır (bir adımın sonucunu sonrakinde kullanır), geri alınamaz işlerden önce sorar ve sonunda ne yaptığını özetler. Özetler `D:\Friday\Kaydedilenler` klasörüne kaydedilir. |
| **Telefondan erişim** | İsteğe bağlı: evdeki Wi-Fi'da telefonun tarayıcısından Friday'e yaz, rutin başlat, müziği ve sesi yönet, bilgisayarı kilitle. Cevap telefonda görünür; istersen bilgisayarda da sesli söylenir. Yalnızca ev ağından ve gizli anahtarlı bağlantıyla çalışır; varsayılan kapalıdır. |
| **Özelleştirilebilir ana ekran** | Bugün ekranında "Ana ekranı düzenle": kartları aç, kapat, oklarla sırala; değişiklik hemen uygulanır. Yeni kartlar: **Rutinler** (tek tıkla çalıştır) ve **Sistem** (işlemci, bellek, ekran kartı, disk; yalnızca görünürken ölçülür). |
| **Olaya bağlı hatırlatmalar ve rutinler** | "Bilgisayara dönünce çamaşırları hatırlat", "Chrome'u açınca faturayı hatırlat". Rutinler de "Bilgisayara dönünce" ya da "Spotify açılınca" çalışabilir (aynı rutin en fazla 30 dk'da bir). Saati gelen hatırlatmadan sonra "10 dakika ertele". |
| **Listeler** | "Market listesine süt ve ekmek ekle", "market listemde ne var", "market listesinden sütü çıkar", "listelerim". |
| **Aralıklı hatırlatmalar** | "Her 30 dakikada bir su içmeyi hatırlat", "her saat başı esnemeyi hatırlat", "her 2 saatte bir gözlerimi dinlendirmeyi hatırlat". Gece 22.00–08.00 arası susar. |
| **Haftalık özet** | "Bu hafta neler yaptım": son 7 günün ekran süresi ve en çok kullanılanlar, tamamlanan ve bekleyen işler, sohbetler, yaklaşan hatırlatmalar. |
| **Okuma listesi** | Tarayıcıda bir sayfadayken "bunu sonra okuyacağım": başlığı ve adresi kaydedilir. "Okuma listem", "sıradakini aç" (açar ve listeden çıkarır). |
| **Bu şarkıyı kaydet** | Çalan şarkıyı "beğendiğim şarkılar" listesine ekler; "beğendiğim şarkılar listem" ile okunur. |
| **Disk analizi** | "Diskimde ne yer kaplıyor", "yer açmama yardım et": kullanıcı klasörlerinde en büyük klasörler ve dosyalar (en fazla 20 sn, düşük öncelik). Hiçbir şey silinmez. |
| **Sesli günlük** | "Günlüğe yaz: sunum çok iyi geçti", "günlüğümü oku", "bu hafta günlüğüme ne yazmışım". Ay ay Markdown dosyalarında (`data\journal`), Not Defteri'yle de açılır. |
| **Odak özeti** | Odak oturumu bitince o sürede en çok hangi uygulamaların açık olduğu söylenir; dikkat dağıtan sitelerin payı büyükse nazikçe belirtilir (ekran süresi açıkken). |
| **Günlük odak hedefi ve seri** | Ritim ekranında günlük odak hedefi (1–5 saat) ilerleme çubuğuyla görünür; kaç gündür üst üste tutturduğun sayılır, hedefe ulaşınca Friday kutlar. Sesle: "odak hedefim 3 saat", "hedefime ne kadar kaldı". |
| **Odakta ses ve canlı odak paneli** | Odak başlayınca seçtiğin ortam sesi (yağmur, beyaz/kahverengi gürültü, dalga) açılır, bitince kapanır. Odak sürerken Ritim ekranı o odakta hangi uygulamada ne kadar kaldığını gösterir. İstediğin süreyle odak: "40 dk odak". |
| **Pomodoro serisi** | "4 pomodoro yap": 25 dk odak + 5 dk mola turları ritim koçunun kendi saatiyle ilerler; molayı geçince sıradaki tur hemen başlar, masadan kalktıysan yeni tur sen dönünce başlar. Tur duraklatılabilir, "Seriyi bitir" ya da "pomodoroyu durdur" deyince seri gerçekten durur. |
| **Ritmi istediğin an yönet** | Odak duraklatılır ve kaldığı yerden sürer ("odağı duraklat", "odağa devam"), uzatılır ("odağı 10 dakika uzat"), her an bitirilir; mola da uzatılır ("molayı 5 dakika uzat"). Mola önerileri bir saatliğine ya da bugünlük susturulup yeniden açılır. Düğmeler sohbete yazmadan doğrudan çalışır; aynı denetimler Ana ekran kartında ve tepsi simgesinin Ritim menüsünde de var. Friday yeniden başlarsa süren odak, seri ve susturma yerinde kalır. |
| **Odak hangi işe gitti** | Odağı başlatırken işi yazarsan ya da söylersen ("rapora 50 dakika odaklan", yapılacaklardaki bir işin yanındaki oynat düğmesi) oturum o işe sayılır. "Bu hafta rapora ne kadar çalıştım", "bugün neye odaklandım", "bu ay en çok neye çalıştım"; Ritim sayfasında günün oturumları, haftalık raporda işlere göre döküm. |
| **Rahatsız edilmeyen odak** | Odak sürerken Friday kendiliğinden öneri ve dürtme yapmaz (seri, son gün, akşam önerileri odak bitince gelir); hatırlatmalar ve senin kurduğun uyarılar yine söylenir. Ritim sayfasındaki haftalık grafik her günün odak payını da gösterir. |
| **Kronometre ve zamanlayıcı** | Bugün ekranında bir kart: kronometre başlar, duraklar, kaldığı yerden sürer, tur alır, sıfırlanır; Friday kapanıp açılsa da saymaya devam eder. 5/10/25 dakikalık zamanlayıcı tek tıkla, istersen bir adla ("çay") kurulur, çalışan zamanlayıcılar ("10 dakika sonra haber ver" dahil) kalan süreyle görünür ve iptal edilebilir. Sesle: "kronometreyi başlat", "tur", "kronometreye devam et", "kronometreyi sıfırla", "ne kadar kaldı". Tepsi simgesinde de var. |
| **Dünya saati** | "Tokyo'da saat kaç", "Londra'da şu an saat kaç": 90 kadar şehir ve ülke, Windows'un saat dilimleriyle; internet gerekmez, yaz saati ve gün farkı hesaba katılır. |
| **Kayıt komutlarında anında onay** | Harcama, liste, yapılacak, hatırlatma, not ve ritim komutlarında aracın onay cümlesi doğrudan söylenir; dil modeline ikinci kez sorulmaz. Ölçümde bu komutların ortalama süresi 3,4–5,9 sn'den 0,6 sn'ye indi ve araya alakasız cümleler girmez oldu. |
| **20-20-20 göz molası** | Ritim ekranından açılır: 20 dakika aralıksız ekrandaysan (odakta değilken) 20 saniye uzağa bakmanı hatırlatır. |
| **E-posta taslağı** | "Ahmet'e toplantıyı ertelediğimizi kibarca yazan bir e-posta hazırla": metni Friday yazar, varsayılan e-posta uygulamasında taslak olarak açar ve panoya kopyalar. Göndermek senin elinde. Uzun ve resmi e-postalarda model yalnızca anlatılacakları verir, metni Friday ayrı yazar; "kısalt", "daha kibar yap" e-postada da çalışır. |
| **Alışkanlık takipçisi** | "Alışkanlık ekle: kitap okumak", sonra "kitap okudum", "spora gittim": gün işaretlenir, seri sayılır, 7, 21, 30… günde kutlanır. "Alışkanlıklarım nasıl gidiyor". Bugün ekranındaki kartta son 7 gün noktalarla görünür, tek tıkla işaretlenir. Sabah karşılaması serini, gün sonu özeti kalanları söyler. |
| **Harcama kaydı** | "Kahveye 80 lira harcadım", "80 liralık kahve aldım", "bu ay ne kadar harcadım", "bu hafta kahveye ne kadar harcadım", "son harcamayı sil". Kategori söylenenden tahmin edilir (market, ulaşım, faturalar…). "Aylık bütçem 15 bin lira" dersen yüzde 80'de ve aşınca uyarır, güne düşen tutarı söyler. "Harcamaları Excel'e aktar" CSV kaydeder. Bugün ekranında ay toplamı, bütçe çubuğu ve kategoriler görünür. Özet en büyük tek harcamayı da söyler ("en pahalı alışverişim neydi"). "Markete 230 lira bıraktım" da harcama sayılır. |
| **Görüşmede sessiz** | Teams, Zoom, Meet gibi bir uygulama mikrofonu kullanınca Friday kendiliğinden konuşmaz ve "Hey Friday"ı dinlemeyi bırakır; görüşmede gelen hatırlatmaları görüşme bitince okur. Ses dinlenmez, yalnızca Windows'un "mikrofonu kim kullanıyor" kaydına bakılır. |
| **Özel günler** | Hafızadaki doğum günleri ve yıldönümleri günü gelince sabah kutlanır ("İyi ki doğdun!", "Bugün annenin doğum günü; akşam 7'de hatırlatayım mı?"), bir gün önce akşam sorulur. Resmî günler de kutlanır. "Yaklaşan özel günler". |
| **Metin kısaltmaları** | "İmza kısaltması: Saygılarımla, …" ya da bir metni kopyalayıp "panodakini adres olarak kaydet"; sonra "imzamı yaz", "adresimi yapıştır" deyince açık pencereye yazılır. Ayarlardan da düzenlenir. |
| **Gün sonu sorusu** | Akşam 21.30–23.00 arası bir kez "Günün nasıl geçti?" diye sorar; cevabı günlüğe yazar, söz ettiğin alışkanlıkları işaretler. "Şimdi değil" demen yeter; "günümü yazalım" ile istediğin an. |
| **Ayarlarda arama** | Ayarlar sayfasının üstündeki kutuya "ses", "görüşme", "yedek" yaz; yalnızca eşleşen kartlar kalır. |
| **Sakin, yerli görünüm** | Windows'un açık/koyu temasını ve vurgu rengini izler (Ayarlar › Görünüm › Tema). Parlayan küre yerine durumu gösteren ince ses çubukları, Windows Ayarlar gibi etiketli menü, tek sütunlu Bugün ekranı, anında kaydedilen ayarlar; kartlar, renkli etiketler ve açıklama paragrafları yok. |
| **Ajanda sayfası** | Önümüzdeki 7 gün, gün gün kartlarda: hatırlatmalar, takvim, son günlü ve gecikmiş işler, doğum günleri, ödemeler ve haftalık düzenin (sesle sorulan "bu hafta neler var" ile aynı kaynak). Üstteki kutuya "yarın 9'da dişçi" yazmak hatırlatma, "cuma sunumu bitir" son günlü iş ekler; hatırlatma silinir, iş tek tıkla tamamlanır. |
| **Öğrendikleri sayfası** | Friday'in konuştukça kendi kendine öğrendikleri tek yerde: kısayollar, söz kalıpları, "yanlış anladın" düzeltmeleri, duyduğu adlar, okunuşlar, cevap ve yazı üslubu, susturulan hatırlatmalar ve okuduğu belgeler. Yanlış öğrenilen her biri tek tıkla unutulur. |
| **Dış içerik kalkanı** | Okunan bir web sayfası, e-posta, belge ya da pano metni Friday'e talimat veremez: içerik okunduktan sonra dışarı veri gönderebilen (site açma, arama, e-posta), hafızaya yazan ya da bilgisayarda iş yapan araçlar ancak senin sözün onları istiyorsa çalışır, istemiyorsa Friday sorar. Model ev ağındaki adresleri sen yazmadıkça okumaz. Pano geçmişine parola yöneticilerinin kopyaladıkları ve parola/anahtar gibi görünen metinler alınmaz; ayarlardaki sırlar (telefon anahtarı, takvim adresi) Windows şifrelemesiyle saklanır; telefon paneli yanlış anahtar denemelerinde kilitlenir. |
| **Gündem** | "Yarın neler var", "bu hafta neler var": takvim bağlı olmasa da hatırlatmalar (tekrarlananlar dahil), son günü gelen ve gecikmiş işler, doğum günleri ve özel günler, ödeme günü gelen sabit giderler ve hafızadaki haftalık düzen ("pazartesi ve çarşamba akşamları yüzme") tek cevapta söylenir; takvim bağlıysa toplantılar da girer. "Yarın dişçim var mı", "cuma boş muyum" gibi sorularda o günün gündemi modele kayıtlardan hesaplanarak verilir; "bugün yüzmeye gidiyor muyum" sorusu haftanın gününe göre doğru cevaplanır. |
| **Yazarken ısınma** | Hızlı soru kutusu açılınca ya da sohbet kutusuna ilk harf yazılınca dil modeli arka planda yüklenir ve talimat önbelleği tazelenir: boşta kaldıktan sonraki ilk yazılı soru 3,5 sn yerine ~0,2 sn'de cevaplanmaya başlar. Friday'le konuşmaya devam ettiğin sürece (bilgisayar başındayken) model GPU'dan atılmaz; uzaklaşınca ya da oyun açılınca boşaltılır. |
| **Kesintisiz cevap** | Dil modeli düşünme kapalıyken de ara sıra gizlice düşünüp bağlam dolana kadar (~60 sn) susabiliyordu; ölçümde soruların ~%6'sında oluyordu. Soruya eklenen bilgilerin sırası ve kısa bir yönergeyle bu önlendi, olursa ~6 sn'de kesilip yeniden denenir. Model aracı çağırmak yerine çağrıyı düz yazı olarak yazarsa okunmaz, gerçek çağrıya çevrilir; çok uzun bir cevap yarım cümlede kalmaz. 63 gerçekçi soruluk uçtan uca ölçümde ortalama cevap 0,7 sn, doğruluk 62-63/63. |
| **Okuduklarım** | Yarım dakikadan uzun baktığın PDF, Word ve metin belgeleri hatırlanır; metinleri bu bilgisayarda saklanır, ekran görüntüsü alınmaz. Friday boştayken her birine Türkçe bir özet ve iki dilli anahtar sözcükler yazar, böylece İngilizce bir "lease agreement" "kira sözleşmesi" diye sorulunca bulunur. "Geçen hafta okuduğum sözleşmede depozito ne kadardı" sorusunu belgenin kendisinden, kaynağı ve tarihi söyleyerek cevaplar. "Bu hafta neler okudum", "dün baktığım raporu aç" de. "Okuduğum" demesen de soru okuduğun bir belgeye dairse ("Mavi Yazılım'ın teklifi ne kadardı") o belgeye bakar. "Okuduklarımı unut" hepsini siler. |
| **Sürüm farkı** | "Bunun öncekinden farkı ne": aynı dosyanın değişmeden önceki hâliyle ya da başka adla kaydedilmiş önceki sürümüyle ("teklif_v1.pdf", "rapor (1).docx") karşılaştırır. Farkları cümle cümle kod bulur, dil modeli yalnızca anlatır: "Toplam bedel 85.000'den 92.000 TL'ye çıkmış, teslim 45 günden 30 güne inmiş, ücretsiz bakım çıkarılmış." Bir belgeyi "bu ne" diye sorduğunda önceki sürümünü okuduysan bunu da söyler. |
| **Yazma köprüsü** | Önünde İngilizce bir e-posta açıkken "buna cevap yaz: perşembe olur ama üçten sonra, bütçeyi de getiririm" de: Friday mesajı okur, cevabı mesajın dilinde, gönderenin adıyla ve senin imzanla yazar, panoya koyar ve Türkçesini kısaca söyler. "Şunu İngilizce yaz: …" bağlamsız yazar. "Daha kibar yap", "kısalt", "daha resmi yap", "şunu da ekle: …" son taslağı değiştirir. Aynı düzeltmeyi iki kez istersen üslubun öğrenilir ve sonraki taslaklar baştan öyle yazılır. |
| **Önündekini anlayan danışman** | Ekranda İngilizce bir PDF, sözleşme ya da makale açıkken "bu ne", "bunu açıkla", "bunu Türkçeye çevir", "bu belgeyi özetle" ya da "bu sözleşmede depozito ne kadar" demek yeter. Friday pencere başlığından dosyayı bulup tamamını okur (dosya yoksa ekrandaki yazıyı okur) ve hangi dilde olursa olsun Türkçe açıklar, çevirir ya da belgeye dayanarak cevaplar; belgede olmayanı uydurmaz. Uzun belgeler "devamını çevir" ile parça parça çevrilir. Her şey bilgisayarda kalır. |
| **Kendi kalıplarını öğrenen hızlı yol** | Dil modeli bir isteği tek araçla çözdüğünde Friday değerleri cümleye hizalar (aynen, sözcük kökleriyle ya da zamanda aynı anla) ve isteğin iskeletini çıkarır: "şunu bir kenara yaz: {metin}", "{metin} {zaman} bildir", "{birim} bugün kaçtan satılıyor". Aynı iskelet iki farklı değerle görülünce o biçimdeki her yeni istek dil modeli beklenmeden yapılır. Gerçek modelle ölçümde 7 yeni cümlenin 6'sı anında çözüldü (model ~0,86 sn); uygulamada üçüncü not isteği 0,01 sn'de kaydedildi. Değerler denetlenir, "yanlış anladın" kalıbı unutturur. |
| **Listeye her sırayla ekleme** | "Süt ekle market listesine", "sütü market listesine ekle", "alışveriş listeme ekmek koy", "listeye yumurta ekle", "markete süt ekle" dil modeli beklenmeden eklenir; ad söylenmezse market listesi kullanılır. 15 söyleyişten 8'i yerine 15'i. |
| **"Aldım" deyince listeden düşer** | Markette "süt ve ekmeği aldım" demek ikisini de alışveriş listesinden düşer ve kalanı söyler; "marketten" gibi nereden alındığını anlatan sözler atılır, "ekmeği" "ekmek"i bulur. |
| **"Yaptım" deyince iş kapanır** | "Annemi aradım", "raporu gönderdim", "mail attım", "sütü aldım" yapılacaklardaki eşleşen işi kapatır: işin fiili geçmiş zamanda, nesneleri sözcük kökleriyle geçmelidir. Önce yalnızca "bitirdim/tamamladım/hallettim" iş kapatıyordu; ölçülen 12 söyleyişten 1'i. "Aramadım" gibi olumsuzlar kapatmaz. |
| **Hatırlatma silme** | "Dişçi hatırlatmasına gerek yok", "dişçi hatırlatmasını unut", "dişçiyle ilgili hatırlatmayı sil" de hatırlatmayı siler; silinecek hatırlatma sözcük kökleriyle bulunur ("dişçi" → "dişçiyi aramamı"). |
| **Önce iş, sonra zaman** | "Dişçiyi yarın 9'da hatırlat", "toplantıyı pazartesi 10:30'da hatırlat", "faturayı ödemeyi ayın 15'inde hatırlat" gibi işin önce söylendiği hatırlatmalar da dil modeli beklenmeden kurulur (14 söyleyişten 6'sı yerine 14'ü). "Cuma günü" artık hatırlatma metnine karışmaz; "bunu yarın hatırlat" gibi zamirli istekler sohbeti bilen dil modeline bırakılır. |
| **İşlerde son tarih** | "Raporu ayın 30'una kadar bitir", "kirayı ayın 5'inde öde", "3 Aralık'ta doktora git", "2 gün içinde dönüş yap", "bu hafta içinde bankaya git", "haftaya salıya kadar", "yarın akşama kadar" son tarihi doğru bulur ve iş metnini temiz bırakır. Ölçümde 14 söyleyişten 6'sı doğruydu, şimdi 14'ü. |
| **Hatırlatmayı taşıma** | "Dişçi hatırlatmasını 3'e al", "toplantı hatırlatmasını cumaya ertele", "hatırlatmayı bir saat ileri al" kurulu hatırlatmayı anında taşır; söylenmeyen kısım eskisinden alınır (gün söylenirse saat, saat söylenirse gün korunur). "Yarın 3'te" artık gece 03:00'e değil 15:00'e kurulur. |
| **Söylendiği gibi zaman** | Hatırlatmalarda "üç buçukta", "beşe çeyrek kala", "dokuzu on geçe", "dörde beş var", "yarın on bir buçukta", "akşamüstü", "hafta sonu", "23 Kasım'da", "ayın 15'inde", "2 Aralık akşam 7'de" doğru ana kurulur. Ölçümde 30 söyleyişten 18'i doğruydu ve bazıları sessizce yanlış kuruluyordu ("23 Kasım'da" bugün 23:00'e, "yarın on bir buçukta" 09:00'a); şimdi 37/37. "Bir ara" gibi zamansız sözler saat sanılmaz. |
| **Uygulamaları söylendiği gibi açma** | "Vatsapı aç", "kromu aç", "spotifayı aç", "ekseli aç" ve Whisper'ın "Zipotifiyo'a aç" yazışı doğru uygulamayı bulur: adlar İngilizce yazımın Türkçe okunuşuyla ünsüz iskeletine indirilir ("krom" ve "Chrome" ikisi de krm). Gerçek bir Başlat menüsünde (124 kısayol) "krom" Chrome'u, "stim" Steam'i bulur; "pencere", "ekran", "takvim" gibi 14 sözcük hiçbir uygulamayla eşleşmez. |
| **Mağaza uygulamaları** | WhatsApp, Spotify, Hesap Makinesi gibi Microsoft Mağazası uygulamalarının Başlat menüsü kısayolu olmadığı için "WhatsApp'ı aç" ancak ayarlara eklenmişse çalışıyordu. Kullanıcının uygulama paketleri açılışta arka planda okunur (52 uygulama, 1,2 sn) ve adıyla açılır. |
| **Güncellenen bilgiler** | "Ayşe'nin yeni numarası …", "kızı artık Ataşehir'deki okula gidiyor", "Levent'te çalışıyor" gibi bir bilgi, aynı kişinin aynı tek değerli özelliğinin (telefon, adres, okul, işyeri, doğum günü…) eski değerinin yerine geçer ve Friday bunu söyler. Hobi, alerji gibi çok değerliler ve "eski adresi" gibi geçmiş bilgiler korunur. 20 güncellemede eski kural 3'ünü tanıyordu, şimdi 20'sini; farklı kişilerin bilgisini birleştirip silme (1/20) artık yok. |
| **Sesle doğru anlama** | Friday'in sesiyle yapılan ölçümde Whisper'ın yazışları da tanınır: "Peki, euro.", yalnızca "Ankara'da", bitişik "Kirada", "sesi kız", "eurokaç", "Total toplantı…" (not al), "Bola vermem lazım" (mola). Birleşik komutlar sesle 7/10'dan 9/10'a, devam komutları 3/10'dan 10/10'a, tek komutlar 17–18/20'den 18–19/20'ye çıktı. |
| **Birleşik komutlar** | "Market listeme süt ekle, yarın 9'da dişçiyi aramamı hatırlat ve dolar kaç", "Spotify'ı açıp sesi kıs", "Chrome'u ve Spotify'ı aç": her parçası tek başına bir hızlı komutsa parçalar sırayla, dil modeli beklenmeden yapılır. Üç parçalı istek eskiden ajan moduna gidip 23,6 sn sürüyor, hatırlatma yerine iş ekliyor, kuru hiç sormuyordu; şimdi 0,19 sn'de üçü de yapılır. "Hatırlat bana süt ve ekmek al" gibi tek istekler bölünmez. |
| **Kısa devam komutları** | "Dolar kaç"tan sonra "peki euro?", listeye bir şey ekledikten sonra "yumurta da", hava sorusundan sonra "ya Ankara'da?" ya da "peki yarın?" son komutun üzerine kurulur. Dil modelinde 1,6 sn, 18 sn (yarıda kaldı) ve 36,7 sn süren bu sözler şimdi 0,04–0,11 sn. "Tamam", "güzel" gibi sözler devam sanılmaz. |
| **Doğru şahısla hatırlatma** | "Dişçiyi aramamı hatırlat" denince Friday "dişçiyi aramanı hatırlatırım", çalınca "Dişçiyi aramanı unutma" der ("ilacını", "anneni"); "kalemi" gibi sözcükler bozulmaz. Duraklamadan sonra "ve sesi kıs" diye başlayan söz de komut olarak tanınır. |
| **Konuşma hafızası** | "Geçen hafta bana hangi kitabı önermiştin?", "çorbanın yanına ne demiştin?" gibi geçmişe dönen sorularda eski sohbetlerdeki ilgili konuşma soruya eklenir; araç beklemeden ~0,6 sn'de cevaplanır. Türkçe köklerle ve nadirliğe göre aranır, "dün", "çarşamba", "geçen hafta" o günleri öne çeker; gün yanlış hatırlanırsa Friday düzeltir ("4 gün önce, 17 Kasım'da"). 20 soruluk ölçümde doğru konuşma 20/20 ilk sırada. |
| **Söylediğini yapan asistan** | Model bir işi araç çağırmadan "hafızama kaydettim", "listene ekledim", "hatırlatırım" derse o cümle okunmaz; tur, iddianın aracı adıyla verilerek yinelenir ve iş gerçekten yapılır. 20 dolaylı istekte 40 cevabın 10'u araçsız "yaptım" diyordu; yinelemeyle 10'u da doğru araçla yapıldı. |
| **Gereksiz düşünme yok** | Önceki cevapta bir rakam varken "hatırlatırsın değil mi" gibi istekler de düşünme adımını açıp ilk cümleyi 12 sn'ye çıkarıyordu; artık yalnızca değer soran takip sorularında (kaç, ne kadar, hangi) açılır. Aynı istek 2,5 sn. |
| **Kayıtlarını bilen cevaplar** | Bir soru notlarından, açık işlerinden, hatırlatıcılarından ya da günlüğünden birine gerçekten değiniyorsa (bir ad ya da birden çok nadir sözcük tutuyorsa) o en fazla üç kayıt soruya eklenir; "Müşteri hangi rengi istemişti?" arama aracı beklemeden ~0,5 sn'de doğru cevaplanır. |
| **Sesle komut doğruluğu** | Kısa komutlar ("geri al", "müziği durdur", "Spotify'ı aç") konuşma tanımaya ipucu olarak verilir. Friday'in kendi sesiyle okunan 20 komutun ölçümünde doğru komuta ulaşan 14–16'dan 17–18'e çıktı, süre değişmedi. |
| **Hızlı yol kapsamı** | 50 günlük söyleyiş ("mola vermem lazım", "market listeme süt ekle", "yapılacaklarımda ne var", "sıradaki şarkı", "çayı demledim, on beş dakika sonra söyle") dil modeli beklenmeden yakalanır (önce 34/50). 25 genel soru ("dolar neden yükseliyor", "pomodoro tekniğini kim buldu") yanlışlıkla komut sanılmaz. |
| **Eş anlamlıları bilen hafıza** | "Nerede çalışıyorum?" sorusu "İşyerim Maslak'ta" bilgisini, "hangi bilgisayarı kullanıyorum" "Laptopum Lenovo"yu bulur; 20 farklı söyleyişte 17/20'den 20/20'ye. |
| **Ayarları da geri alma** | Sesle yapılan ayar değişiklikleri (kur alarmı, uyku saati, kısaltma, okunuş, öğretilen adlar) "geri al" ile döner; değerler çalışan uygulamada da hemen yenilenir. |
| **Kaldığın yerden** | Son odaklanılan iş Friday yeniden açılınca da hatırlanır; dün yarım kalan iş sabah selamlamasında önerilir. Dil modeli daha yüklenirken soru gelirse Friday beklemenin sebebini söyler. |
| **Daha hızlı kesin cevaplar** | Ölçüme dayalı düşünme kuralı: kesin bilgi soruları ilk kez sorulduğunda model düşünmeden de doğru aracı seçiyor (10/10) ve ilk tepki ~3,4 sn yerine ~1,0 sn. Sohbette o konunun sayılı eski bir cevabı varken düşünme açılır; yoksa model eski sayıyı tekrarlayabiliyordu. Soruya göre modele giden araçlar 56 doğal söyleyişle sınandı ("kontrat", "masraf", "ajanda", "ekstre", "parça", "on dakika say", "masamı kaydet"); hepsinde doğru araç gidiyor (önce 45/56). Yalnızca hızlı komutta olan fiş okuma, panodakini kaydetme ve kelimenin anlamı modelin araçlarına da eklendi; başka söyleyişlerle de çalışır. |
| **Kişisel kulak** | Whisper'a kullanıcının dünyasındaki özel adlar (hafıza, işler, hatırlatıcılar, notlar, kısaltmalar, sık kullanılan uygulamalar, şehir) ipucu olarak verilir; "Ekinsu", "Validebağ", "Ilgaz Bey" gibi adlar doğru duyulur. Ölçümde test adlarının doğru duyulma oranı ~%40'tan ~%80'e çıktı, süre değişmedi. "X adını öğren" ile ad öğretilir; sesle söylenen bir cümle hemen ardından yazıyla düzeltilirse yanlış duyulan ad kendiliğinden öğrenilir. Sessizlikte ipucunun "duyulması" engellenir. |
| **Doğru anda hafıza** | Bir hatırlatma çaldığında ya da bir işe odaklanıldığında, kayıtlarda o anla gerçekten ilgili tek bir satır varsa söylenir ("Göktuğ'u aramayı unutma. Hafızamda: Göktuğ'a bütçe tablosunu gönderecektin."). Yalnızca bir kişi ya da yer adı ya da birden çok nadir sözcük tutunca; gürültü yapmaz. |
| **Kullandıkça hızlanma** | Hızlı komutlara uymayan bir söz için dil modeli iki kez aynı zararsız aracı aynı ayarla çağırırsa söz kısayol olur; üçüncüde düşünmeden (1–3 sn yerine ~0,1 sn) yapılır. "Yanlış anladın" kısayolu siler. |
| **Üslubu öğrenme** | Uzun cevapların sözü sık kesilirse Friday kendiliğinden kısalır ve bunu bir kez söyler; "daha kısa konuş", "cevaplarını daha ayrıntılı ver", "normal konuş" kalıcıdır. |
| **Geçmişi hatırlama** | "Geçen salı ne yaptım?" o günü kayıtlardan anlatır (bilgisayar başındaki saatler, uygulamalar, biten işler, odak, alışkanlık, harcama, günlük). "En son ne zaman koşuya gittim?" en yeni izi bulur. "Nerede kalmıştık?" son odak işini, son saatte açık olanları, son sohbeti ve bugün teslim işleri toparlar. "Ne zaman daha verimliyim?" en çok ve en az odaklanılan günleri, dikkat dağıtan sitelerin haftalık değişimini söyler. |
| **Çakışma farkındalığı** | Hatırlatıcı kurulurken 20 dakika içinde başka bir hatırlatma varsa, son tarihli iş yoğun bir güne düşüyorsa kurarken söylenir. |
| **Zamanla bozulmayan hafıza** | Hafızaya yazılan "yarın", "dün", "gelecek cuma" gibi göreli zamanlar gerçek tarihe çevrilir; bilgi bir hafta sonra yanlış anlama dönüşmez, yaklaşanlar sabah brifingine girer. |
| **Gizlilik kalkanı** | İnternete giden aramalardan TC kimlik, IBAN, kart ve telefon numarası, e-posta adresi çıkarılır (sağlama algoritmalarıyla; sıradan sayılara dokunulmaz). Şifre ve kart numarası hafızaya düz metin yazılmaz. |
| **Kendini açıklama** | "Bunu neden söyledin?" kendiliğinden söylenen son şeyin gerekçesini, "neler öğrendin?" kulak, kısayol, düzeltme, üslup, günlük ritim ve hafıza öğrenmelerini söyler. |
| **Sesle okunuş öğretme** | "Claude'u Klod diye oku": Friday'in sesi kelimeyi bundan sonra öyle okur; onay cümlesi yeni okunuşla söylenir. |
| **Temiz dikte** | Dikte sırasında "ııı", "eee" gibi dolgu sesleri atılır; "virgül", "soru işareti", "ünlem", sondaki "nokta" yazıya çevrilir. |
| **Geri al, geri getir** | Friday'in bir istekte kayıtlarda yaptığı her değişiklik (yapılacaklar, harcamalar, hatırlatıcılar, listeler, notlar, hafıza, alışkanlıklar, günlük) tek kayıt olur: "geri al" hepsini birlikte eski haline döndürür, "geri getir" yineler, "neleri değiştirdin" son değişiklikleri sayar. Paneldeki silme ve işaretlemeler de dahil; panelde Ctrl+Z / Ctrl+Y. Değişiklikten sonra başka bir yoldan değişen kayda dokunulmaz. |
| **"Yanlış anladın"** | Friday'in yaptığı geri alınır; hızlı komut yanlış anladıysa o söz bir daha komut sanılmaz ve istek ne yanlış yapıldığıyla birlikte dil modeline yeniden sorulur. "Yanlış anladın, yarın dokuzda hatırlat" gibi asıl istek de söylenebilir. "Öğrendiğin düzeltmeleri unut" hepsini sıfırlar. |
| **Öğrenilen günlük ritim** | Bilgisayar başında olunan yarım saatler (yalnızca sayılar) 28 gün tutulur; günün genelde bittiği saat öğrenilir. Gün sonu sorusu, alışkanlık serisi, son tarih, arife ve hava uyarısı sabit saatler yerine buna göre zamanlanır; gün planı da oraya göre biter. "Günlük ritmim ne" ne öğrendiğini söyler. |
| **Kendini düzelten araç seçimi** | Soruya göre seçilen araçlar yetmezse model "bunu yapamıyorum" demeye başladığı anda o cümle okunmaz, tur bütün araçlarla bir kez yinelenir. |
| **Tek zamanlayıcı** | Kendiliğinden söylenen her şey (kur alarmı, süre sınırı, uyku, arife, son tarih, göz molası, seri, gün sonu sorusu, hava) önem sırasıyla tek bir zamanlayıcıdan geçer: rahatsız etme, bilgisayar başında olmamak, tam ekran, akşam dürtmeleri arasındaki 45 dakika ve geri çevrilenler tek yerde uygulanır; aynı dakikada iki şey söylenmez. |
| **Uzun sohbetlerde süreklilik** | 16 mesajı aşan sohbette kırpılan eski sorular ve cevapların ilk cümleleri kısa bir notta kalır; model konuşmanın başını (konu, isimler, kararlar) unutmaz. |
| **Soruya göre hafıza** | Talimatta yalnızca yaklaşan tarihli bilgiler ve en yeni 20 bilgi durur; soruyla ilgili diğerleri bütün hafızada (2.000 bilgiye kadar) Türkçe köklerle aranıp yalnızca o soruya eklenir. Başka bir yapay zekâdan aktarılan eski bilgiler de bulunur, talimat kısa ve önbellekte kalır. |
| **Kendiliğinden konuşmalar öğrenir** | Bir öneriye ya da soruya (gün sonu sorusu, rutin önerisi, görüşme notu…) üst üste üç kez "hayır" dersen o tür bir hafta susar; hemen ardından "bunu bir daha sorma" dersen kalıcı susar. "Kapattığın hatırlatmalar", "kapattığın hatırlatmaları aç". Akşam dürtmeleri arasında en az 45 dakika olur. |
| **Anlık durum farkındalığı** | Dil modeli her soruda saati, açık ve bugün teslim edilecek işleri, sıradaki hatırlatmayı, odak ya da görüşme durumunu ve kalan alışkanlıkları kısa bir satırda görür; "gece yarısına kaç saat kaldı", "bugün yoğun muyum" gibi sorulara araç çağırmadan cevap verir. |
| **Günün özeti** | Bugün ekranındaki selam kartının altında tek satır: bekleyen işler (acil olanlar), kalan alışkanlıklar ve bu ayın harcaması. |
| **Şimdi ne yapayım?** | Geciken ve bugün teslim işlere, uzun süredir mola verilmemesine, ödeme gününe, serisi bozulacak alışkanlığa, gün planına bakıp tek bir öneri verir. Dil modeli kullanmaz. |
| **Haftalık hedefli alışkanlıklar** | "Haftada 3 kez spor alışkanlığı ekle": seri hafta hafta sayılır, kartta "bu hafta 2/3" görünür; yalnızca o hafta hedefe yetişmek için gün kalmadıysa hatırlatır. |
| **Fişten harcama ve ay sonu tahmini** | Fişin ekran alıntısını kopyala, "panodaki fişi harcamaya ekle" de: toplam ve mağaza yerel görme modeliyle okunur. Aylık özet bu gidişle ay sonunda ne kadar harcanacağını ve bütçenin aşılıp aşılmayacağını söyler. |
| **Son tarihli işler** | "Yapılacaklara ekle: cumaya kadar raporu bitir", "yarın bankaya git", "acil: faturayı öde". İşler son tarihe ve öneme göre sıralanır; kartta "Bugün", "Yarın", "Gecikti" rozeti görünür. Sabah son günü gelenler, akşam yarın teslim edilecekler söylenir. |
| **Günün planı kartı** | Bugün ekranında takvim, işler ve alışkanlıklar saat saat; şu anki blok vurgulanır, 5 dakikada bir ve her değişiklikte yenilenir. |
| **Her yerde arama** | "Her yerde kira ara", "doktor hakkında ne kaydetmiştim": notlar, günlük, işler, listeler, hafıza, harcamalar, sabit giderler, alışkanlıklar, kısaltmalar ve sohbetler bir arada taranır. |
| **Ben yokken ne dedin** | Bilgisayar başında değilken söylenen hatırlatmalar dönünce bir kez tekrar edilir; "ben yokken ne dedin", "kaçırdıklarım" ile son 6 saat dinlenir. |
| **Kelimenin anlamı** | Okurken İngilizce bir kelimeyi seç ya da söyle, "şu kelimenin anlamı ne" de: Türkçe karşılıklarını yerel model söyler. Hiçbir yere kaydedilmez. |
| **Ekrandaki yazı, panodan kayıt** | "Ekrandaki yazıyı kopyala": etkin penceredeki yazı panoya. "Panodakini yapılacaklara ekle", "kopyaladığımı not al", "panodakini market listesine ekle". |
| **Haftalık rapor** | "Haftalık raporu kaydet": odak, ekran süresi, alışkanlıklar, harcamalar, işler, günlük ve odağın hangi işlere gittiği tek bir Markdown dosyasında, Kaydedilenler klasörüne. |
| **Gün planı** | "Günümü planla": takvim ve saatli hatırlatmalar yerinde kalır, bekleyen işler 45 dakikalık odak bloklarına, yapılmamış alışkanlıklar akşama yerleşir; molalar ve yemekler için yer bırakılır. "Evet" dersen blokların başında hatırlatır. Dil modeli kullanmaz, anında hazırlanır. |
| **Bir işe odaklan** | "Raporu bitirmeye 40 dakika odaklan": odak başlar, bitince "bitirdin mi?" diye sorar; "evet" dersen iş yapılacaklardan düşer. |
| **Uygulama sesi** | "Spotify'ın sesini kıs", "Chrome'un sesini yüzde 30 yap", "Discord'u sessize al", "hangi uygulamalar ses çıkarıyor". Windows ses karıştırıcısıyla aynı ayar. |
| **Sabit giderler** | "Kira her ayın 5'inde 15 bin lira", "Netflix aboneliğim ayda 230 lira, her ayın 12'si". Ödeme günü sabah söylenir; "kirayı ödedim" deyince harcamalara işlenir. "Sabit giderlerim" aylık toplamı verir. |
| **Süre sınırları** | "YouTube'a günde 1 saat sınır koy": ekran süresi dolunca bir kez, nazikçe söyler. "Sınırlarım", "YouTube sınırını kaldır". |
| **Kur alarmı** | "Dolar 45 lirayı geçince haber ver", "euro 50'nin altına düşünce söyle": kur 15 dakikada bir kontrol edilir, eşik geçilince bir kez söylenir. |
| **Uyku saati** | "Uyku saatim 23:30": yarım saat önce ekranları bırakmayı hatırlatır, yarım saat geç kalırsan bir kez daha söyler. |
| **Bağlantı kontrolü** | "İnternetim nasıl", "internet yavaş mı": modeme ve internete gecikme, paket kaybı ve ad çözme ölçülür; sorun Wi-Fi'da mı, servis sağlayıcıda mı, DNS'te mi söylenir. |
| **Pano görseli** | Win+Shift+S ile bir alan seç, "panodaki resmi oku" de: görseldeki yazı yerel görme modeliyle çıkarılıp panoya konur. "Panodaki resimde ne var" da sorulabilir. |
| **Yazarken kısaltma** | Kısaltmanın adını yaz ("imza"), **Ctrl+Alt+K**'ye bas: yerine metni gelir. Komut satırı pencerelerinde çalışmaz. |
| **Sohbette kopyala ve yeniden sor** | Friday'in cevabının üstüne gelince kopyala ve "aynı soruyu yeniden sor" düğmeleri görünür. |
| **Akıllı dürtmeler** | Serisi olan bir alışkanlık akşam 20.00'ye kadar yapılmadıysa hatırlatır; 15 dakikadan uzun bir görüşme bitince not almak isteyip istemediğini sorar; 3 günden uzun bekleyen işi sabah önerir; ayın ilk günü geçen ayın harcama özetini, aylık özette geçen ayın aynı günleriyle karşılaştırmayı söyler. |
| **Sesli kontrol listeleri** | "Seyahat listesine pasaport, şarj aleti ekle", sonra "seyahat listesini kontrol et": Friday her maddeyi sorar, "tamam" ya da "yok" dersin, sonunda eksikleri söyler; bu sırada dinlemeye devam eder. |
| **Ruh hali** | "Ruh halim 7", "bugün kendimi yorgun hissediyorum": günlüğe yazılır, haftalık özette ortalaması söylenir. |
| **Temizlik** | "Geçici dosyaları temizle", "biraz yer aç": bir günden eski geçici dosyaların ve geri dönüşüm kutusunun boyutunu söyler, "evet" deyince temizler. |
| **Akşam hava uyarısı** | Akşam 20.00 civarı yarın yağmur, aşırı sıcak ya da don bekleniyorsa bir kez söyler. |
| **Haftalık otomatik yedek** | Haftada bir verilerin yedeği Friday'in diskindeki `Friday-yedekler` klasörüne alınır, son 4 yedek kalır. |
| **Komut paleti (Ctrl+K)** | Sayfalar, rutinler, sohbetler, notlar, yapılacaklar, hafıza ve sık komutlar tek kutuda aranır; Enter ile çalışır, eşleşme yoksa yazdığın şey Friday'e sorulur. |
| **Daha dolu sabah karşılaması** | Hava ve takvime ek olarak bekleyen işler, okuma listesi ve bugünkü odak hedefi ile serin. |
| **Rahatsız etme** | "1 saat rahatsız etme", "yarım saat sessiz ol", tepsi menüsü ya da başlıktaki rozet. Mola ve alışkanlık önerileri, odak hatırlatması ve sabah selamı susar; kurduğun hatırlatmalar yine gelir. |
| **Görünüm ve kısayollar** | Ayarlar › Görünüm: vurgu rengi (anında uygulanır) ve arayüz boyutu. Ctrl+1…8 sayfalar arasında geçer (Bugün, Sohbet, Ritim, Hafıza, Rutinler, Gizlilik, Ayarlar, Yetenekler), Esc düzenlemeyi kapatır. Tepsi menüsünden rutinler tek tıkla çalışır. |
| **Pano geçmişi** | İsteğe bağlı: "kopyaladıklarım", "2. kopyaladığımı yapıştır", "bir önce kopyaladığımı yapıştır". Yalnızca bellekte, son 20 metin. |
| **Küçük ama işe yarar** | "100 dolar kaç lira", "250 euro kaç dolar" (güncel kurla), "Discord'u kapat", "bu pencereyi kapat", "tekrar et" / "ne dedin". |
| **Araştırma raporu** | "Yerel sesli asistanlar hakkında rapor hazırla" ya da "elektrikli arabaları araştır": Friday arka planda arar, en iyi dört sayfayı okur, yerel modelle kaynaklı bir rapor yazar (`D:\Friday\data\reports`, Markdown). Sen işine devam edersin; hazır olunca özetini söyler, "raporu aç" deyince açar. |
| **Takvim** | Google ya da Outlook takviminin gizli iCal adresini Ayarlar › Takvim'e yapıştır: "bugün neler var", "yarın programım ne", "bu hafta neler var", "sıradaki toplantım ne". Etkinlikten 10 dk önce haber verir; sabah karşılaması ve Bugün ekranı etkinlikleri de gösterir. Tekrarlayan etkinlikler desteklenir. |
| **İndirilenler'i düzenle** | "İndirilenleri düzenle" önce ne yapacağını söyler ("52 belge, 40 resim ve 12 video var, klasörlere ayırayım mı?"); "evet" deyince Belgeler, Resimler, Videolar, Müzik, Arşivler, Kurulumlar klasörlerine taşır. Yarım indirmelere ve yeni dosyalara dokunmaz. "Düzenlemeyi geri al" her şeyi eski yerine koyar. |
| **Gün sonu** | "Günü kapat": bugün ne kadar çalıştığın, kaç mola verdiğin, kaç kez konuştuğumuz, yarının ilk etkinliği ve hatırlatmaları, yarının havası. |
| **Görsel cevaplar** | Hava, durum raporu, döviz, hatırlatmalar, notlar, haberler ve kronometre ekranın altındaki kapsülün üstünde küçük bir cam kart olarak da görünür: büyük sıcaklık, işlemci ve disk göstergeleri, kur listesi. Cevap yine sesli okunur. |
| **Seçili metin** | Herhangi bir uygulamada metni seç ve "seçili metni düzelt", "seçili metni İngilizceye çevir", "seçili e-postayı resmileştir", "kısalt" ya da "özetle" de. Sonuç seçimin yerine yazılır (özet okunur); pano eski haline döner. |
| **Dikte** | "Şunu yaz: yarın 10'da görüşelim" o an açık pencereye yazar. "Dikte modunu aç" deyince konuştukların yazılır; "yeni satır", "geri al" çalışır, "dikte bitti" deyince biter. |
| **Pencere düzeni** | "Pencereyi sola yasla", "sağa al", "tam ekran yap", "pencereyi küçült", "ekranı ikiye böl" (son iki pencere yan yana). |
| **Haberler** | "Gündem ne?", "spor / ekonomi / teknoloji / dünya haberleri": TRT Haber'in akışından son beş başlık (ulaşılamazsa Hürriyet ya da BBC Türkçe). |
| **Durum raporu** | "Durum raporu" ya da "her şey yolunda mı?" deyince yarım saniyede: işlemci, bellek, ekran kartı sıcaklığı, dolmak üzere olan disk, sıradaki hatırlatma, bugün ne kadar çalıştığın, bekleyen nöbetler. Bir sorun yoksa "Her şey yolunda." |
| **Nöbetçiler** | "İndirme bitince haber ver", "render bitince haber ver" (işlemci ya da ekran kartı yoğun çalıştıktan sonra boşa çıkınca), "internet gelince söyle", "ekran kartı 85 dereceyi geçerse uyar". Friday o an konuşuyorsa haber kaybolmaz, sırası gelince söylenir. "Neyi bekliyorsun?", "nöbeti iptal et". |
| **Bilgisayar kontrolü** | "Bilgisayarı kilitle", "uyku moduna al", "ekranı kapat", "masaüstünü göster", "karanlık moda geç", "ekran görüntüsü al", "30 dakika sonra bilgisayarı kapat" (en az 1 dakika sonraya kurulur), "kapatmayı iptal et". |
| **Özel komutlar** | "Baha dediğimde 'çayı tazeleyelim' de", "ders çalışıyorum deyince Spotify'ı aç". Sonra cümlende o söz geçince ("Baha geldi") Friday söyler ya da açar. Rutinler sayfasından düzenlenir. |
| **Küçük işler** | "Beni yarın 7'de uyandır", "kronometreyi başlat / kaç oldu / durdur", "yazı tura at", "iki zar at", "1 ile 100 arasında bir sayı tut". "Teşekkürler" ya da "bu kadar" deyince kısa bir karşılık verip dinlemeyi bırakır. Ayarlardan bir hitap seçersen ("patron") ara sıra öyle seslenir. |
| **Bugün ekranı** | Panel açılınca günün saatine göre selam, hava, yaklaşan hatırlatmalar ve tarihler, son notlar ve ritim özeti. İlk açılışta kısa bir tanışma: adın, şehrin, istersen başka bir yapay zekânın hafızası. |
| **Hatırlatıcı** | "Yarın 9'da doktoru hatırlat", "akşam 8'de ilacımı hatırlat", "pazartesi 10:30'da toplantıyı hatırlat". Friday kapansa da kaybolmaz; kapalıyken kaçırılanları açılışta söyler. "Hatırlatmalarım neler?", "doktor hatırlatmasını iptal et". |
| **Sesli notlar** | "Not al: süt ve ekmek", "notlarımı oku". Notlar D:\Friday\data\notes.md'de, Not Defteri'yle de açılır. |
| **Hesap ve birimler** | "345 çarpı 12 kaç", "200'ün yüzde 18'i", "5 mil kaç kilometre", "30 derece kaç fahrenheit", "KDV dahil 1180 lira, yüzde 18 KDV'siz fiyatı ne", "1000 lira artı KDV" (oran söylenmezse yüzde 20), "15 Mart 2027 hangi güne denk geliyor". İndirim, zam ve yüzde: "1500 liranın yüzde 20 indirimlisi kaç", "200, 800'ün yüzde kaçı", "500'den 650'ye artış yüzde kaç". Tarih: "bugünden 45 gün sonra hangi gün", "3 Mart ile 15 Nisan arası kaç gün". Mutfak ölçüleri: "2 su bardağı kaç ml", "3 yemek kaşığı kaç çay kaşığı". Hesap bölüşme ve bahşiş: "1450 lira hesabı 4 kişi bölüşürsek kişi başı kaç", "1450 liraya yüzde 10 bahşiş kaç". Kredi taksiti: "100 bin lira kredi aylık yüzde 3 faizle 12 ay taksit kaç" (vergiler hariç). Yaş: "1990 doğumlu biri kaç yaşında", "15 Mart 1990'da doğan kaç yaşında". Dil modeline gitmez, yanılmaz. |
| **Gün sayacı** | "Yılbaşına kaç gün kaldı", "29 Ekim'e kaç gün var", "doğum günüme kaç gün kaldı" (hafızadan bulur). |
| **Ekranını görür** | "Bu hata ne?", "Ekranımda ne var?" deyince aktif pencerenin görüntüsünü alır ve Gemma 4'ün görme yeteneğiyle bilgisayarında yorumlar. Görüntü diske yazılmaz. |
| **Pano büyüsü** | Bir metni kopyala, "özetle", "İngilizceye çevir", "yazımını düzelt" ya da "resmileştir" de. Sonuç panoya geri konur; Ctrl+V ile yapıştırırsın. |
| **Ritim koçu** | Ritim sayfasında büyük bir halka o anki durumu saniye saniye gösterir: "Çalışıyorsun · 32:10 aralıksız · molaya 18 dakika var", "Odaktasın · 11:58 kaldı", "Moladasın · 02:30 kaldı". Altında günün özeti, günün akışı, son 7 gün ve nasıl çalıştığının kısa açıklaması var. Kaç dakikadır aralıksız çalıştığını bilir; yazarken değil bir duraksamada, tam ekran oyun ya da film açık değilken mola önerir. Her seferinde başka bir öneri gelir: 20 saniye sayarak göz molası, rehberli esneme, su (içtiklerini sayar), uzun oturumda yürüyüş, gece geç saatte günü kapatma. "Nefes egzersizi" deyince seni sesli yönlendirir, "25 dakika odaklanacağım" deyince odak oturumu açar. |
| **Kaldığın yer** | Moladan dönünce "Tekrar hoş geldin, 6 dakika mola verdin. Kaldığın yer: Visual Studio Code, FridayAssistant.cs." der. "Nerede kalmıştım?" diye de sorabilirsin. |
| **Sabah karşılaması** | Günün ilk oturuşunda havayı ve yaklaşan tarihleri kısaca söyler. |
| **Kalıcı hafıza** | "Unutma, arabamın muayenesi 20 Kasım'da." Haftalar sonra da hatırlar; tarihli bilgilerde "3 gün kaldı" diye sayar ve sabah söyler. |
| **Hafızanı taşı** | ChatGPT'nin, Claude'un ya da Gemini'nin hafıza listesini .txt, .md ya da .json olarak içe aktar (ya da yapıştır); önizlemede seç, Friday zaten bildiklerini işaretler. Tersine, Friday'in hafızasını tek tıkla başka bir yapay zekâya yapıştırılacak bir mesaja ya da Markdown dosyasına çevir. |
| **Dosya radarı** | "Dün indirdiğim PDF'i bul", "içinde fatura geçen Excel'i aç". Windows Arama dizinini kullanır. |
| **Gizlilik defteri** | Mikrofonun ne zaman ve ne kadar açık kaldığı, neyin bilgisayarda kaldığı ve neyin dışarı çıktığı zaman çizelgesinde görünür. "Seni dinlemiyorum" iddiası denetlenebilir. |
| **Rutinler** | "Çalışma modunu aç" deyince uygulamalar ve siteler açılır. "Günaydın" deyince tarih, hava ve yaklaşan hatırlatmalar okunur. "Toplantı modu" 45 dakikalık odak açar, "iyi geceler" günün özetini söyler. Rutinler sayfasından yeni rutin ekle, düzenle, adımlarını sırala ya da sil; ya da yedi hazır şablondan (sabah, odak modu, kod zamanı, oyun modu, film gecesi, çay molası, gün sonu) başla. Adımlar: uygulama, site, arama, medya, ses seviyesi, söyle, günün özeti, ritim, hatırlatma, bekle, LinguaFlow. |
| **"Bilgisayar neden yavaş?"** | İşlemci, bellek, disk ve ekran kartını ölçer; en çok kaynak yiyen uygulamaları söyler. |
| **"Şu an ne çalıyor?"** | Spotify ya da tarayıcıdaki YouTube'da çalan şarkıyı Windows'tan okur; müziği durdurur ya da geçer. "Sesi yüzde 30 yap" ile sesi tam ayarlar. |
| **"Bugün ne konuştuk?"** | Sohbetlerini bilgisayarında tutar ve özetler. "Geçen hafta kampanya hakkında ne konuşmuştuk?" diye sorarsan bütün sohbetlerde arar. |
| **LinguaFlow bağlantısı** | "Bu videoyu çevir" deyince [LinguaFlow](https://github.com/kursatcnk/LinguaFlow) açılır ve canlı çeviri başlar. |
| **Devam sorusu ve sohbet modu** | Cevaptan sonra mikrofon 4 sn daha açık kalır; tuşa basmadan "peki yarın?" diye sorabilirsin. Ayarlardan 7 sn ya da "Sohbet modu"na (15 sn) çıkarılır; "teşekkürler" ya da "bu kadar" deyince biter. |
| **Kesme** | Friday konuşurken kısayola basarsan ya da "Hey Friday" dersen susar ve seni dinlemeye başlar. |
| **Yazarak sorma** | Konuşamadığın yerde panelden yazabilirsin. |

Tehlikeli işler bilerek yok: Friday dosya silemez, bilgisayarı kapatamaz, komut çalıştıramaz.

## Nasıl çalışır?

```
"Hey Friday"
ya da Ctrl+Alt+F ─►  modeller uyuyorsa yüklenmeye başlar (sen konuşurken biter)
                     mikrofon AÇILIR · bip · kapsül belirir
                     │  16 kHz mono ses, yalnızca bellekte
                     ▼
                Konuşma bitti mi?  (900 ms sessizlik → mikrofon KAPANIR)
                     │
                     ▼
                Whisper Large v3 Turbo, GPU (Vulkan)          → "yarın ankara'da hava nasıl"
                     │
                     ▼
                Gemma 4 (Ollama, yerel) + 95 araç, nöbetçiler, takvim, araştırma raporu, ortam sesleri, alışkanlıklar, görsel kartlar, dikte             → hava_durumu(sehir: "Ankara")
                     │   ▲                                       │
                     │   └──── araç sonucu ◄─────────────────────┘
                     ▼
                Cevap akarken cümlelere bölünür, sayılar ve yabancı adlar okunuşa çevrilir
                     │
                     ▼
                Piper Türkçe ses + oda/sıcaklık işlemi        → hoparlör
                     │
                     ▼
                4 sn devam sorusu beklenir · 2 dk boşta kalınca GPU ve RAM boşaltılır
```

Her sesli asistan dört parçadan oluşur:

| Parça | Görevi | Friday'de |
|---|---|---|
| **Tetikleme** | Ne zaman dinleyeceğini bilmek | "Hey Friday" (Friday için eğitilmiş model, [openWakeWord](https://github.com/dscripka/openWakeWord) özellikleri, ONNX Runtime, işlemci) ya da genel kısayol (`RegisterHotKey`) |
| **Kulak (STT)** | Sesi yazıya çevirmek | [Whisper.net](https://github.com/sandrohanea/whisper.net), Large v3 Turbo, GPU'da ~0,3 sn |
| **Beyin (LLM)** | Anlamak ve iş yapmak | [Ollama](https://ollama.com) + Gemma 4 E4B (Hızlı) ya da Gemma 4 12B (Akıllı), araç çağırma (tool calling) |
| **Ses (TTS)** | Cevabı okumak | [Piper](https://github.com/rhasspy/piper) + [Türkçe ses](https://huggingface.co/99eren99/piper-turkish-tts), işlemcide anında · isteğe bağlı XTTS v2 ya da Azure |

### "Hey Friday" nasıl çalışıyor?

Uyandırma kelimesi, mikrofonun **her an açık** olmasını gerektirir; bu yüzden Windows'un mikrofon simgesi görünür. Ses 80 ms'lik parçalar halinde yalnızca bellekte işlenip hemen atılır, diske yazılmaz, hiçbir yere gönderilmez. Üç küçük model zinciri her parçayı puanlar: mel spektrogram → konuşma gömmesi (openWakeWord) → Friday'in kendi "hey friday" sınıflandırıcısı.

- **Yanlış uyanmaya karşı.** Gerçek "Hey Friday" art arda 2–9 parça boyunca yüksek puan alır; benzer sesli cümlelerin çoğu tek parçada kalır. Friday iki parça şartı arar (gecikmeye 80 ms ekler).
- **Sessizlikte bedava.** Oda 1,3 sn'den uzun sessizse modeller hiç çalışmaz; arabellekler sessizliğin önceden hesaplanmış karşılığıyla kaydırılır. Ses gelince ilk parçada tam işlemeye dönülür.
- **Ölçüm.** Konuşma varken 80 ms'lik parça başına ~0,7–1,1 ms işlemci; boşta Friday'in tamamı tek çekirdeğin ~%1,8'i.
- **Kapatmak için** `WakeWord` ayarını boş bırak; mikrofon o zaman yalnızca kısayoldan sonra açılır ve simge de görünmez. Mikrofon bir soru için açıkken kapsülde kırmızı **"Mikrofon açık"** göstergesi yanar; her açılış gizlilik defterine yazılır.

**Friday için eğitildi.** Hazır bir "Hey Friday" modeli yok; `training\train-wakeword.ps1` onu bu bilgisayarda, tamamen D:\Friday\training altında eğitir (RTX 5070 Ti'de ~1 saat, ~330 MB indirme):

- **Olumlu örnekler:** Piper'ın çok konuşmacılı İngilizce sesleri (1.013 farklı konuşmacı) "Hey Friday" der; Türkçe Piper sesleri "Hey Fraydey" der. Her kayıt oda yankısı, mikrofon bant genişliği, gürültü, uğultu ve arka plan konuşmasıyla bozulur.
- **Olumsuz örnekler:** benzer sesler ("hey Fred", "it's Friday", "Hey Ferhat", "Cuma günü"…), binlerce Türkçe ve İngilizce cümle, saf gürültü ve openWakeWord'ün gerçek ses doğrulama verisinin %70'i. "Hey Fri…" gibi yarım kalan kelime de olumsuz sayılır.
- **Ölçüm** (eğitimde hiç kullanılmamış konuşmacılar ve 3,2 saatlik gerçek ses, iki parça şartıyla): eşik 0.50'te **yakalama %96**, **saatte 0,31 yanlış uyanma**.
- **Gerçekçi sınama** (eğitimde hiç duyulmamış Windows sesleri, Friday'in kendi çalışma hattında): bitişik söylenen "Hey Friday"lerin ve Türkçe aksanlı "Hey Fraydey"lerin hepsi yakalandı. "See you on Friday", "Thank god it's Friday", "Hey Jarvis", "Hey Ferhat", "Cuma günü" gibi tuzak cümlelerin hiçbiri normal seste uyandırmadı; çok kısık seste "Hey Fred" bir kez uyandırdı. "Hey, … Friday" diye araya uzun bir duraklama konunca kaçırabilir; bitişik söylemek yeterli.
- **İlk sürümden ders:** ilk model "see you on Friday"da da uyanıyordu ("Friday"i tek başına yeterli sanmıştı). Yüzlerce "Friday" bağlamı ve "Hey Fred/Frida/Frank…" gibi tuzaklar iki kat ağırlıkla eklenip ezber dropout'la azaltılınca düzeldi.

Sınıflandırıcı openWakeWord'ün özellik çıkarıcılarıyla (Apache 2.0) çalışır; eğitimde kullanılan doğrulama verisi ticari olmayan kullanım lisanslı olduğundan model de kişisel kullanım içindir.

### Araç çağırma (beyin nasıl iş yapıyor?)

Dil modeline araçların listesi JSON şeması olarak verilir (toplam 95 araç; her soruda hangilerinin gideceğini aşağıdaki araç yönlendirme seçer). "Not defterini aç" duyunca metin yerine `uygulama_ac(ad: "not defteri")` üretir; Friday aracı çalıştırır, sonucu modele verir, model "Açtım." der. Gemma 4, düşünme adımı kapalıyken aracı çağırmak yerine "aracı kullanacağım" diye anlatıyor. Bu yüzden kısa bir düşünme adımı açık; kısa sorulara ~0,5 sn ekliyor ve düşünce metni seslendirilmiyor.

## Hız

Günlük komutların çoğu kalıptır ve dil modeline hiç gitmez: saat ve tarih, hava durumu ("yarın İzmir'de yağmur yağacak mı?"), döviz, müzik ve ses, zamanlayıcı ("10 dakika sonra çayı hatırlat"), uygulama açma, rutinler ve ritim komutları. Bunlar veriden kurulan doğal bir cümleyle **0,1–0,5 sn'de** cevaplanır; model bu sorularda önce düşünüp sonra araç çağırdığı için 3–13 sn harcıyordu.

- **Tahmini yazıya dökme.** Sen yarım saniye susunca o ana kadar söylediğin yazıya dökülür. Tamamlanmış bir komut ya da soruysa Friday 1,2 sn'lik sessizliği beklemeden cevap verir; değilse yazı hazır bekler.
- **Düşünme yalnızca gerektiğinde.** Model, hangi aracı çağıracağına karar verirken düşünür; selamlaşma, espri ya da araç sonucunu cümleye dökerken düşünmez.
- **Döviz yarışı.** TCMB bülteni bazen 9 sn'de geliyor; TCMB ve piyasa ortalaması aynı anda istenir, önce gelen kullanılır, 15 dk saklanır.
- **Hızlı açılış.** NVIDIA kartı olan bilgisayarlarda Ollama'nın Vulkan taraması atlanır (~8 sn).

| Soru | Önce (ilk ses) | Şimdi |
|---|---|---|
| "Saat kaç?" | 2,8 sn | anında |
| "Bugün hava nasıl?" | 4,1 sn | 0,1 sn |
| "Dolar kaç lira?" | 9 sn'ye kadar | 0,2–0,5 sn |
| "Bana kısa bir espri yap." | 2,3 sn | 0,3 sn (model hazırken) |
| "Yarın 9'da doktoru hatırlat" · "345 çarpı 12" · "yılbaşına kaç gün kaldı" | modele gidiyordu | 0,0–0,1 sn |

### Dil modeline giden istek (v0.14)

- **Araç yönlendirme:** 76 aracın tanımı ~4.100 belirteç ediyor ve her yeni soruda baştan işleniyordu (12B modelde ~1,1 sn, 8192'lik bağlamın yarısı). Artık her soruya 14 araçlık sabit bir çekirdek, konuya göre ilgili araçlar ve son turlarda kullanılanlar gider; çok adımlı görevlerde hepsi. Çekirdekle istem ~1.470 belirteç ve Ollama'nın önek önbelleği devreye giriyor: ~85 ms.
- **Önbellek ısıtma:** Model yüklenince sistem talimatı ve çekirdek araçlar bir kez işletilir; günün ilk sorusu da önbellekten başlar.
- **Düşünme yalnızca gerektiğinde:** Soru işareti tek başına düşünmeyi açmıyor; "kaç", "ne zaman", "kim", "fiyat" gibi kesin bilgi isteyen sorularda açılıyor. Açıklama sorularında ilk cümle ~6,5 sn'den ~0,6–1 sn'ye indi.

## Bellek ve ekran kartı

Friday boşta **toplam ~60 MB RAM ve 0 GB VRAM**, konuşurken ~3,5 GB RAM ve ~4 GB VRAM kullanır:

- **Boşta neredeyse hiçbir şey kalmaz.** 2 dakika kullanılmazsa dil modeli (RAM'deki ~3,2 GB'lık gömme tablolarıyla birlikte), Whisper ve Piper kapanır; Friday yönetilen yığını sıkıştırıp çalışma kümesini işletim sistemine geri verir. Ölçüm: Friday 38 MB + Ollama sunucusu 21 MB.
- **Neden konuşurken 3 GB RAM?** Gemma 4 E4B'nin katman başına gömme tabloları tasarım gereği işlemci belleğinde durur. Diskten eşleyerek yüklemek RAM'i 0,5 GB'a indiriyor ama yüklemeyi 3 sn'den 46 sn'ye çıkarıyor; bu yüzden onun yerine model boşta erken kapatılır.
- **Halka animasyonu** panel öndeyken saniyede 15 kare nefes alır, arka plandayken hiç çizilmez.

- **Oyunda kenara çekilir.** Oyun, tam ekran video ya da sunum açıkken Friday yine tam güçle cevap verir ama modelleri ~20 sn sonra ekran kartından çıkarır (Windows'un "rahatsız etme" durumundan anlar; pencere taranmaz).
- **Arayüz ekran kartını kullanmaz.** Pencereler varsayılan olarak işlemciyle çizilir: arayüz VRAM tutmaz, oyunla ve dil modeliyle yarışmaz, ekran kartı sürücüsü takıldığında beyaz pencere sorunu yaşanmaz. İstenirse Ayarlar'dan ekran kartıyla çizim açılır. Küre boştayken yalnızca pencere öndeyken saniyede 15 kare nefes alır, arkadayken hiç çizilmez.
- **Uyandırma kelimesi odanın gürültüsüne uyar.** Fan sesi gibi sabit gürültüyü öğrenir, o seviyedeki parçalarda modelleri hiç çalıştırmaz; müziğin ya da konuşmanın üstünden söylenen "Hey Friday" yine tam işlenir.
- **Ollama ayarları ölçülerek seçildi.** Flash attention, q8_0 KV önbelleği ve tek paralel yuva: Gemma 4 12B aynı hızda ~300 MB daha az VRAM kullanıyor (RTX 5070 Ti, 8192 bağlam).
- **Akıllı modda düşünme adımı yok.** Gemma 4 12B araçları düşünmeden de doğru çağırıyor; düşünme cevap başına 0,7–9 sn ekliyordu. Küçük model düşünmeden araç çağırmak yerine anlatmaya kaçtığı için onda ilk turda açık kalır; çok adımlı görevlerde plan için her iki modelde de ilk turda düşünülür.
- **Gecikme ölçülür.** Her cevapta konuşmanın bittiği andan ilk cümlenin sese gittiği ana kadar geçen süre günlüğe yazılır ve Ayarlar › Akıl ve performans'ta görünür.
- **Hızlı ya da Akıllı.** Ayarlar › Akıl ve performans'tan beyin seçilir. Hızlı (varsayılan) Gemma 4 E4B'dir. Akıllı, Gemma 4 12B'nin görmesiz varyantıdır (`friday-smart`): niyeti, bağlamı ve genel bilgiyi çok daha iyi tutturur, ~8 GB VRAM ister ve kısa cevaplarda birkaç yüz milisaniye daha yavaştır. Geçiş anında olur: eski model ekran kartından çıkar, yenisi arkada yüklenir. 12B'yi indirmek için `.\setup.ps1 -Smart` (7,5 GB). Ekrana bakmak için küçük model kullanılmaya devam eder.
- **Görme modülü ayrı.** Sohbet, Gemma 4'ün görme modülü olmayan varyantıyla (`friday-text`) yapılır: 4,7 GB yerine 3,5 GB. Aynı model dosyasını paylaşır, diskte ek yer kaplamaz ve ilk açılışta otomatik oluşturulur. Görme modülü yalnızca "ekrana bak" denince yüklenir ve iş bitince boşaltılır.
- **Ön ısıtma.** "Hey Friday" duyulunca ya da kısayola basınca modeller hemen yüklenmeye başlar. Yükleme (~3 sn) sen konuşurken biter, bu yüzden uyandırma neredeyse hissedilmez.
- **Ses GPU kullanmaz.** Piper işlemcide çalışır (bir cümle ~0,03 sn).
- **Talimat önbelleği korunur.** Sistem talimatında saat değil yalnızca tarih var; böylece Ollama ~2.000 belirteçlik talimatı her soruda yeniden işlemez.

Ölçüm (RTX 3070): eskiden sürekli ~5,2 GB; şimdi konuşurken ~4,0 GB, boşta kalınca 0 GB. İlk ses, soru bittikten ~1,7–2,5 sn sonra gelir.

## Ses

Varsayılan ses, Türkçe verilerle eğitilmiş [topluluk Piper modeli](https://huggingface.co/99eren99/piper-turkish-tts). İşlemcide anında çalışır, ekran kartı kullanmaz. Sentetik hissini azaltmak için:

- **Değişken tonlama.** Hece süreleri ve ton daha serbest (`PiperNoiseW` 0,9, `PiperNoiseScale` 0,667). Fazla düzenli ritim sesi mekanik duyurur.
- **Hafif oda ve sıcaklık** (`VoiceRoom` 0,07). Uğultu süzülür, alçak frekanslara biraz gövde eklenir, çok hafif bir oda yankısı katılır. Tamamen "kuru" ses kulağa yapay gelir.
- **Doğal örnekleme hızı.** Piper'ın 22 kHz çıkışı yeniden örneklenmeden çalınır.

Bu ayarlar, aynı metnin dört varyantı dinlenerek seçildi. `0` değeriyle kapatılabilir.

Seçenekler (Ayarlar → Ses):

| Motor | Nasıl | VRAM | Not |
|---|---|---|---|
| **Piper** (varsayılan) | Yerel, işlemci | 0 | Anında konuşur |
| **XTTS v2** | Yerel, GPU (`setup-xtts.ps1`, ~5 GB indirme) | konuşurken ~1,8 GB | İstediğin sesi 6–15 sn'lik bir kayıttan klonlar (`XttsVoiceSample`). Hazır sesleri İngilizce konuşan kişilere ait olduğundan hafif aksanlı. Model lisansı ticari olmayan kullanım içindir. |
| **Azure nöral** | Bulut, ücretsiz F0 anahtarı | 0 | En doğal Türkçe (Emel, Ahmet). Okunacak metin Microsoft'a gider, gizlilik defterine yazılır. |

Azure anahtarı için: [portal.azure.com](https://portal.azure.com) → **Speech service** (*Free F0*, *West Europe*) → **Keys and Endpoint** → **KEY 1** → Friday → Ayarlar.

Yabancı adlar Türkçe sesle yanlış okunmasın diye seslendirmeden önce okunuşlarına çevrilir (YouTube → "Yutub", Chrome → "Krom", Spotify → "Spotifay"…). Sözlüğe `settings.json` içindeki `Pronunciations` bölümünden ekleme yapabilirsin.

## Kurulum

**Hazır sürüm:** [Releases](https://github.com/kursatcnk/Friday/releases) sayfasından `Friday-…-win-x64.zip`'i indir, D: sürücüsünde bir klasöre aç, `setup.ps1`'i çalıştır, sonra `app\Friday.exe`'yi aç. .NET kurmana gerek yok.

**Kaynaktan:**

Gereksinimler: Windows 10/11 x64, [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0), en az 8 GB VRAM'li bir GPU önerilir (RTX 3070'te test edildi).

```powershell
.\setup.ps1   # Ollama, Piper, Türkçe ses, "Hey Friday" ve Gemma 4'ü D:\Friday altına indirir (~7 GB, tek seferlik)
.\setup.ps1 -Smart   # isteğe bağlı: "Akıllı" mod için Gemma 4 12B de iner (+7,5 GB)
.\build.ps1   # derleme + testler
.\run.ps1     # Friday'i başlatır

.\setup-xtts.ps1   # isteğe bağlı: XTTS ses klonlama (Python + PyTorch + model, ~5 GB)
```

**C: sürücüsüne hiçbir şey kurulmaz.** Ollama kurulum sihirbazıyla değil, taşınabilir zip olarak açılır. Friday Ollama'yı kendisi başlatır ve ortam değişkenlerini yalnızca o alt süreç için ayarlar; Ollama'nın modelleri ve `.ollama` klasörü de D:'de kalır. Sistemde başka bir Ollama varsa çakışmaz (Friday 11435 portunu kullanır).

| Klasör | İçerik |
|---|---|
| `D:\Friday\tools` | Ollama ve Piper (taşınabilir) |
| `D:\Friday\models` | Gemma 4 (~6 GB), Türkçe Piper sesi, "Hey Friday" modelleri (`wakeword\`) |
| `D:\LinguaFlowModels` | Whisper, LinguaFlow ile paylaşılır (yoksa `D:\Friday\models\whisper`) |
| `D:\Friday\data` | `settings.json`, `memory.json`, gizlilik defteri (`ledger\`), sohbetler (`chats\`, eski sürümün `history\` klasörü ilk açılışta buraya aktarılır), dışa aktarılanlar (`exports\`), hata günlüğü (`logs\`, 14 gün) |
| `D:\CodexCache\Friday` | .NET SDK ev klasörü, NuGet paketleri, NuGet indirme önbelleği ve derlemenin geçici dosyaları |

### Kaldırma, yedek ve geri yükleme

Friday'in kişisel verileri (ayarlar, hafıza, sohbetler, hatırlatmalar, notlar, ritim) birkaç MB'tır; geri kalanı (modeller, araçlar) yeniden indirilebilir.

- **Yedekle**: Ayarlar › Verilerin › Yedekle, kişisel verileri tek bir zip'e yazar (varsayılan `D:\Friday-yedekler`).
- **Yer aç**: aynı yerdeki "Yer aç" kullanılmayan XTTS ortamını, Python indirme önbelleğini ve eğitim verisini gösterir, onaylarsan siler (~20 GB). Kişisel verilere dokunmaz.
- **Kaldır**: `.\uninstall.ps1` önce yedek alır, sonra `D:\Friday` ve `D:\CodexCache\Friday` klasörlerini siler (LinguaFlow'un da kullandığı Whisper için ayrıca sorar). C:'ye zaten bir şey yazılmamıştır.
- **Geri getir**: sürümü indir, `.\setup.ps1 -Restore D:\Friday-yedekler\friday-yedek-….zip` de. Modeller yeniden iner, Friday ilk açılışta verilerini yerine koyar. Panelden "Yedekten geri yükle" de aynı işi yapar.

## Kullanım

1. `.\run.ps1` ile başlat; ~8 sn sonra durum **Hazır** olur.
2. **"Hey Friday"** de ya da **Ctrl+Alt+F**'e bas, bipten sonra konuş ve sus. Bu kısayol başka bir uygulamadaysa Friday sırayla Ctrl+Alt+J, Ctrl+Shift+Space ve Win+Shift+F'yi dener ve hangisini kullandığını panelin sağ üstünde gösterir.
3. Ekranın altında cam bir kapsül belirir. Halkanın rengi durumu gösterir: **kırmızı** dinliyor, **mor** düşünüyor, **yeşil** konuşuyor. Kapsül tıklamaları geçirir, odağı çalmaz ve ekran görüntülerine girmez.
4. Pencereyi kapatınca (ya da tepsi simgesi → **Çıkış**) Friday tamamen kapanır: başlattığı Ollama, llama-server, Piper ve XTTS süreçleri kapatılır, kapanmayan varsa 5 sn içinde zorla sonlandırılır, D:\Friday\tools altından çalışan sahipsiz bir süreç kalmışsa o da kapatılır ve Friday'in kendi süreci kesin olarak biter; RAM ve VRAM'in tamamı geri döner. Friday Görev Yöneticisi'nden sonlandırılsa ya da çökse bile bu süreçler açık kalmaz, bir sonraki açılışta da önceki oturumdan kalan bir şey varsa temizlenir. Kısayolun çalışmaya devam etmesi için pencereyi kapatma, simge durumuna küçült. Friday zaten açıkken yeniden başlatırsan ikinci bir kopya açılmaz; çalışan Friday'in paneli öne gelir.
5. Beklenmeyen bir hata Friday'i kapatmaz; ayrıntısı `D:\Friday\data\logs` altındaki günlüğe yazılır. Ollama kapanırsa bir sonraki soruda kendiliğinden yeniden başlatılır.

![Görsel kart: hava](docs/images/hud-card-weather.png)
![Görsel kart: durum raporu](docs/images/hud-card-status.png)
![Bugün](docs/images/panel-today.png)
![Sohbetler](docs/images/panel-chat.png)
![Ritim](docs/images/panel-rhythm.png)
![Rutin düzenleyici](docs/images/panel-routines-edit.png)
![Ayarlar](docs/images/panel-settings.png)
![Hafıza](docs/images/panel-memory.png)
![Gizlilik defteri](docs/images/panel-privacy.png)

## Ayarlar

Panelin **Ayarlar** bölümünden (kısayollar, Windows açılışında başlatma, uyandırma, dinleme sabrı, ritim, kişilik, yeni sohbet süresi, ses motoru ve Piper sesi, konuşma hızı, ekran kartını boşaltma süresi, verileri silme, güncelleme denetimi) ya da `D:\Friday\data\settings.json` dosyasından (yeni sürümde eklenen ayarlar dosyaya kendiliğinden yazılır):

| Ayar | Varsayılan | Açıklama |
|---|---|---|
| `UserName` | boş | Adın |
| `AddressAs` | boş | Hitap ("patron", "Kürşat Bey"); ara sıra kullanılır |
| `Triggers` | boş | Özel komutlar: cümlede bu söz geçince çalışacak adımlar (`{"baha": ["soyle:Çayı tazeleyelim."]}`) |
| `Personality` | `esprili` | `esprili`, `sade` ya da `resmi` |
| `Hotkey` | `Ctrl+Alt+F` | `Ctrl`/`Alt`/`Shift`/`Win` + tuş; panelden değiştirince hemen geçerli olur |
| `QuickAskHotkey` | `Ctrl+Alt+Space` | Hızlı komut kutusu; boş bırakılırsa kapalı |
| `StartWithWindows` | `false` | Windows açılınca tepside sessizce başlar (yalnızca kullanıcı kayıt defterindeki Run satırı) |
| `ConversationMemoryMinutes` | `30` | Bu kadar konuşulmazsa sonraki soru yeni bir sohbet olur |
| `SpeechSpeed` / `SilenceMilliseconds` | `1.0` / `1200` | Konuşma hızı; sustuktan sonra kaydın bitmesi için beklenen süre |
| `WakeWord` / `WakeWordThreshold` | `hey_friday` / `0.50` | Uyandırma kelimesi; boş bırakılırsa kapalı. Yanlışlıkla uyanıyorsa eşiği artır, duymuyorsa azalt |
| `FollowUpSeconds` | `4` | Cevaptan sonra devam sorusu bekleme süresi; `0` kapatır, `15` sohbet modu |
| `SpeechEngine` | `piper` | `piper`, `xtts` ya da `azure` |
| `PiperNoiseScale` / `PiperNoiseW` / `VoiceRoom` | `0.667` / `0.9` / `0.07` | Ton ve ritim değişkenliği, oda ve sıcaklık |
| `XttsSpeaker` / `XttsVoiceSample` | `Ana Florence` / boş | XTTS sesi ya da klonlanacak .wav kaydı |
| `AzureSpeechKey` / `AzureSpeechRegion` / `AzureVoice` | boş / `westeurope` / `tr-TR-EmelNeural` | Doğal ses |
| `Pronunciations` | boş | Ek okunuşlar, ör. `{"Kubernetes": "Kubernetis"}` |
| `OllamaModel` / `VisionModel` | `friday-text` / `gemma4:e4b` | Sohbet ve görme modelleri; Akıllı modda sohbet `friday-smart` olur |
| `SmartModel` | `gemma4:12b` | Akıllı modun kaynak modeli |
| `Rhythm` / `BreakEveryMinutes` / `BreakMinutes` | `true` / `50` / `5` | Ritim koçu, mola önerisi aralığı ve "mola ver" süresi |
| `MorningGreeting` | `true` | Günün ilk oturuşunda kısa karşılama |
| `GpuIdleMinutes` | `2` | Bu kadar boşta kalınca dil modeli, Whisper ve Piper kapanır (GPU ve RAM boşalır) |
| `City` | `İstanbul` | Hava durumunda şehir söylenmezse |
| `CalendarUrl` | boş | Takvimin gizli iCal (.ics) adresi; boşsa takvim kapalı |
| `HabitSuggestions` / `ClipboardHistory` | `true` / `false` | Alışkanlık önerileri; pano geçmişi (yalnızca bellekte) |
| `AmbientVolume` | `0.25` | Ortam seslerinin düzeyi (0–1) |
| `RoutineSchedules` / `RoutineHotkeys` | boş | Rutin adı → `"09:00 haftaici"`, `"18:30 hergun"`, `"acilis"`; rutin adı → `"Ctrl+Alt+1"` |
| `HomeOrder` / `HomeHidden` | boş | Bugün ekranındaki kartların sırası ve gizlenenler |
| `AccentColor` / `UiScale` | `#FF8A5B` / `1.0` | Vurgu rengi; arayüz boyutu (0.9–1.25) |
| `DocumentMemory` / `DocumentFolders` | `true` / boş | Belge hafızası; taranacak klasörler (boşsa Belgeler ve Masaüstü) |
| `RemoteAccess` / `RemotePort` / `RemoteKey` | `false` / `8765` / üretilir | Telefondan erişim; ev ağı portu; bağlantının gizli anahtarı |
| `ScreenTime` / `FocusGuard` | `true` / `true` | Ekran süresi sayacı; odak oturumunda dikkat dağıtan site hatırlatması |
| `YieldToFullScreen` / `GpuRendering` | `true` / `false` | Oyunda modelleri erken bırak; arayüzü ekran kartıyla çiz |
| `KeepHistory` | `true` | Sohbetleri `D:\Friday\data\chats` altında sakla |
| `LinguaFlowPath` | LinguaFlow yayını | "Bu videoyu çevir" komutu |
| `Routines` | çalışma modu, günaydın, mola, toplantı modu, iyi geceler | Panelden düzenlenir. Adımlar: `uygulama:`, `site:`, `ara:`, `medya:`, `ses:30`, `soyle:`, `ozet`, `ritim:odak 25`, `hatirlat:5 dakika sonra\|çay`, `bekle:3`, `linguaflow` |
| `Apps` | not defteri, hesap makinesi… | Sesli ad → komut; olmayanlar Başlat menüsünde aranır |

## Gizlilik

- "Hey Friday" açıkken mikrofon sürekli açıktır ama ses 80 ms'lik parçalar halinde yalnızca bellekte puanlanıp atılır. `WakeWord` boşsa mikrofon yalnızca kısayoldan sonra, bir soru boyunca açılır. Sorunun sesi de bellekte işlenir, diske yazılmaz, hiçbir yere gönderilmez.
- Konuşma tanıma, dil modeli, ekran yorumlama ve pano işlemleri tamamen yereldir.
- Ritim koçu yalnızca Windows'un tuttuğu "son klavye/fare kullanımı" zamanını okur; tuşlar, ekran ve pencere içerikleri okunmaz. Moladan önce yalnızca öndeki pencerenin başlığı hatırlanır. Günlük süreler `D:\Friday\data\rhythm` altında, 90 gün tutulur.
- Dışarı yalnızca şunlar çıkar ve hepsi gizlilik defterine yazılır: Azure açıksa okunacak cevap metni; hava durumu sorulursa şehir adı (Open-Meteo); açmasını istediğin siteler ve aramalar (tarayıcın üzerinden); "Güncellemeleri denetle"ye basarsan GitHub'daki son sürüm numarası sorgusu.
- Sohbetler, hafıza ve hatırlatmalar Ayarlar › Verilerin bölümünden tek tıkla (onayla) kalıcı olarak silinir.
- "Ekran görüntüsü al" görüntüyü yalnızca `D:\Friday\data\captures` altına kaydeder. "İnternet gelince haber ver" nöbeti sürerken 10 sn'de bir 1.1.1.1'e ping atar; bu da deftere yazılır. Durum raporu ve nöbetler yalnızca sistem sayaçlarını ve `nvidia-smi`'yi okur. "Gündem ne" haber akışını (TRT Haber) indirir; bu da deftere yazılır.
- Araştırma raporu arama motoruna yalnızca konuyu gönderir, sayfaları okur ve raporu yerel modelle yazar; her sayfa deftere yazılır. Takvim adresi yalnızca `settings.json`'da durur, takvim 15 dk'da bir okunur.
- Belge hafızası belgelerin metnini yalnızca bu bilgisayarda, `data\documents.txt` ve `data\documents.json` içinde tutar; dil modeline yalnızca soruyla ilgili birkaç parça verilir. Telefondan erişim varsayılan kapalıdır; açılınca yalnızca özel ağ adreslerinden (192.168.x, 10.x, 172.16–31.x) ve her istekte 12 haneli gizli anahtarla cevap verir.
- Ekran süresi (`screentime.json`) yalnızca uygulama ya da bilinen site adını ve saniyeyi tutar; pencere başlıkları, adresler ve içerikler saklanmaz, 14 günden eskisi silinir. Masa düzenleri (`workspaces.json`) yalnızca program yolunu ve pencere yerini tutar. Vikipedi'ye yalnızca konu adı gider.
- Pano geçmişi varsayılan kapalıdır; açılırsa metinler yalnızca bellekte tutulur ve Friday kapanınca silinir. Alışkanlık kaydı (`habits.json`) yalnızca hangi rutinin ya da uygulamanın ne zaman açıldığını tutar, 30 günden eskisini siler.
- Seçili metin komutları seçimi Ctrl+C ile alır, yerel modelde işler ve panonun eski içeriğini geri koyar. Dikte sesi kaydetmez; yazılan metin sohbete de yazılmaz.

## Geliştirme

```
src/Friday.Core            Saf mantık: konuşma sonu algılama, hızlı yol kalıpları, Türkçe zaman ve sayı, hesap,
                           sohbetler, hafıza ve aktarımı, hatırlatma ve notlar, ritim, rutinler, gizlilik defteri, talimatlar
src/Friday.Infrastructure  Mikrofon, uyandırma kelimesi, Whisper, Ollama, Azure + Piper ses, 95 araç, ritim koçu, asistan döngüsü
src/Friday.Desktop         Bugün ekranı, sohbetler, ritim halkası, rutin düzenleyici, ayarlar, hızlı komut kutusu, cam kapsül,
                           ses küresi, genel kısayollar, sistem tepsisi
tests/Friday.UnitTests     Birim testleri
training/                  "Hey Friday" uyandırma kelimesi eğitimi (train-wakeword.ps1)
models/wakeword            Eğitilmiş "Hey Friday" modeli
release.ps1                İndirilebilir sürümü (zip) hazırlar
```

Arayüzü uygulamayı çalıştırmadan örnek verilerle PNG olarak çizmek için:

```powershell
.\src\Friday.Desktop\bin\Release\net10.0-windows10.0.19041.0\win-x64\Friday.exe --snapshot work\snapshots
```
