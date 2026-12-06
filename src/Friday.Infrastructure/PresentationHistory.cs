using System.Globalization;
using System.Text.Json;
using Friday.Core;

namespace Friday.Infrastructure;

/// <summary>
/// Sunum modunun geçmişi: Friday dört haftadır kullanılıyormuş gibi kayıtlar (bir yüksek lisans öğrencisinin haftaları).
/// Ekran süresi ve ritim, sohbetler, hafıza, işler, alışkanlıklar, harcamalar, notlar, günlük, otomasyonlar, öğrenilmiş
/// kısayollar, gizlilik kaydı ve kendi kendine öğrenme turları. Kayıtlar Friday'in kendi depolarıyla, geçmiş tarihli saatle
/// yazılır (dosya biçimi elle yazılmaz); öğrenme turları gerçek ince ayar ve gerçek ölçümdür. Yalnızca sunum klasörüne
/// (D:\Friday\sunum) yazılır, gerçek kayıtlara dokunulmaz. Kişisel bilgi yoktur; rastgelelik sabit tohumludur.
/// </summary>
public static class PresentationHistory
{
    /// <summary>Geçmişin yazıldığını gösteren dosya; varsa yeniden yazılmaz.</summary>
    public const string Marker = "gecmis-eklendi";

    /// <summary>Kaç günlük geçmiş.</summary>
    public const int Days = 28;

    private static readonly JsonSerializerOptions RhythmJson = new() { WriteIndented = true };

    /// <summary>Geçmişi yazar (daha önce yazılmadıysa). Öğrenme turları birkaç saniye sürer.</summary>
    /// <param name="data">Sunum veri klasörü.</param>
    /// <param name="models">Program klasöründeki Models (niyet modeli ve eğitim verisi).</param>
    public static bool Seed(string data, string models, DateTime now)
    {
        if (File.Exists(Path.Combine(data, Marker)))
        {
            return false;
        }

        Directory.CreateDirectory(data);
        var random = new Random(2026);
        Activity(data, now, random);
        Chats(data, now);
        Memory(data, now);
        Work(data, now);
        Money(data, now, random);
        Writing(data, now);
        Automations(data, now);
        Shortcuts(data);
        Ledger(data, now);
        Learning(data, models, now);
        File.WriteAllText(Path.Combine(data, Marker), now.ToString("O", CultureInfo.InvariantCulture));
        return true;
    }

    /// <summary>Elle ayarlanan saat: depolar kaydın zamanını buradan alır.</summary>
    private sealed class SeedClock(DateTime start) : TimeProvider
    {
        public DateTime Now { get; set; } = start;

        public override DateTimeOffset GetUtcNow() => new DateTimeOffset(Now).ToUniversalTime();
    }

    // ---- Ekran süresi ve ritim -------------------------------------------------------------------------------------

    private static readonly string[] FocusTasks = ["tez yazımı", "literatür taraması", "Friday geliştirme", "makine öğrenmesi ödevi", "sunum hazırlığı"];

    private static void Activity(string data, DateTime now, Random random)
    {
        var screen = new ScreenTimeLog();
        var hourly = new HourlyActivity();
        var hours = new ActiveHours();
        var rhythm = Path.Combine(data, "rhythm");
        Directory.CreateDirectory(rhythm);
        for (var back = Days - 1; back >= 0; back--)
        {
            var date = now.Date.AddDays(-back);
            var weekend = date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
            var start = date.AddHours(weekend ? 11 : 9).AddMinutes(random.Next(0, 75));
            var end = date.AddHours(weekend ? 21 : 23).AddMinutes(random.Next(0, 70));
            if (back == 0)
            {
                end = now.AddMinutes(-2);
            }

            var day = new RhythmDay { Date = DateOnly.FromDateTime(date), Water = random.Next(3, 8) };
            var at = start;
            var lunch = false;
            var dinner = false;
            while (at < end)
            {
                var focus = !weekend && random.NextDouble() < 0.45;
                var length = focus ? (random.NextDouble() < 0.6 ? 50 : 25) : random.Next(30, 85);
                var stop = at.AddMinutes(length) > end ? end : at.AddMinutes(length);
                if (stop - at < TimeSpan.FromMinutes(5))
                {
                    break;
                }

                var task = FocusTasks[random.Next(FocusTasks.Length)];
                for (var slice = at; slice < stop; slice = slice.AddMinutes(5))
                {
                    var seconds = (int)Math.Min(300, (stop - slice).TotalSeconds);
                    var app = App(focus, task, weekend, slice, random);
                    screen.Add(slice, app, seconds);
                    hourly.Add(slice, app, seconds);
                    hours.Add(slice, seconds);
                }

                var minutes = (stop - at).TotalMinutes;
                day.Segments.Add(new RhythmSegment(at, stop, focus ? RhythmSegmentKind.Focus : RhythmSegmentKind.Work));
                day.ActiveMinutes += minutes;
                day.LongestStretchMinutes = Math.Max(day.LongestStretchMinutes, minutes);
                if (focus)
                {
                    day.FocusMinutes += minutes;
                    day.Sessions.Add(new FocusSession(at, Math.Round(minutes), task));
                }

                // Mola: öğle ve akşam yemeği uzun, diğerleri kısa.
                var pause = random.Next(5, 22);
                if (!lunch && stop.Hour >= 13)
                {
                    (lunch, pause) = (true, random.Next(45, 75));
                }
                else if (!dinner && stop.Hour >= 19)
                {
                    (dinner, pause) = (true, random.Next(50, 80));
                }

                day.Breaks++;
                at = stop.AddMinutes(pause);
            }

            File.WriteAllText(Path.Combine(rhythm, $"{day.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}.json"), JsonSerializer.Serialize(day, RhythmJson));
        }

        File.WriteAllText(Path.Combine(data, "screentime.json"), screen.ToJson());
        File.WriteAllText(Path.Combine(data, "screen-time-by-hour.json"), hourly.ToJson());
        File.WriteAllText(Path.Combine(data, "active-hours.json"), hours.ToJson());
    }

    private static string App(bool focus, string task, bool weekend, DateTime at, Random random)
    {
        var roll = random.NextDouble();
        if (focus)
        {
            return task switch
            {
                "tez yazımı" => roll < 0.7 ? "Word" : roll < 0.9 ? "Chrome" : "Zotero",
                "literatür taraması" => roll < 0.6 ? "Chrome" : roll < 0.85 ? "Adobe Acrobat" : "Zotero",
                "sunum hazırlığı" => roll < 0.7 ? "PowerPoint" : "Chrome",
                _ => roll < 0.7 ? "Visual Studio" : roll < 0.9 ? "Windows Terminal" : "Chrome"
            };
        }

        if (weekend)
        {
            return roll < 0.3 ? "Steam" : roll < 0.55 ? "YouTube" : roll < 0.75 ? "Chrome" : roll < 0.9 ? "Discord" : "Spotify";
        }

        return at.Hour >= 21
            ? roll < 0.35 ? "YouTube" : roll < 0.6 ? "Discord" : roll < 0.8 ? "Chrome" : "Spotify"
            : roll < 0.3 ? "Visual Studio" : roll < 0.55 ? "Chrome" : roll < 0.68 ? "Word" : roll < 0.78 ? "Teams" : roll < 0.9 ? "Spotify" : "Discord";
    }

    // ---- Sohbetler ve hafıza -----------------------------------------------------------------------------------------

    private static readonly (int DaysAgo, int Hour, (string User, string Friday)[] Turns)[] Conversations =
    [
        (19, 10, [
            ("yerel çalışan konuşma tanıma modelleri hakkında tezime koyabileceğim üç kaynak öner",
             "Üç sağlam başlangıç: Whisper'ın makalesi (Radford ve ark., 2022, büyük ölçekli zayıf denetim), Wav2Vec 2.0 (Baevski ve ark., 2020, öz-denetimli ön eğitim) ve Distil-Whisper (Gandhi ve ark., 2023, damıtma ile hızlandırma). Üçü de çevrimdışı çalışmayı tartışıyor."),
            ("distil-whisper türkçe destekliyor mu",
             "Hayır, Distil-Whisper yalnızca İngilizce için damıtıldı. Türkçe için Whisper'ın çok dilli küçük ya da orta modelini, ya da Türkçe veriyle ince ayarlanmış bir sürümünü kullanmak gerekir.")
        ]),
        (16, 21, [
            ("kira sözleşmesinde erken çıkışla ilgili madde neydi",
             "Kira Sözleşmesi.pdf, madde 9: kiracı iki ay önceden yazılı bildirimle sözleşmeyi feshedebilir; bildirim süresine uyulmazsa bir aylık kira tutarında tazminat öder."),
        ]),
        (12, 15, [
            ("danışmanıma toplantıyı perşembeye ertelemek için kibar bir ingilizce mail yaz",
             "Dear Professor, I hope you are doing well. Would it be possible to move our meeting to Thursday at the same time? I am finishing the evaluation chapter and would like to bring the latest results. Thank you for your understanding. Best regards"),
            ("biraz daha kısa olsun",
             "Dear Professor, could we move our meeting to Thursday, same time? I would like to bring the new evaluation results. Thank you, best regards")
        ]),
        (9, 13, [
            ("bu hafta kahveye ne kadar harcadım",
             "Bu hafta kahveye 6 kez, toplam 410 lira harcadın; geçen haftadan 70 lira fazla."),
        ]),
        (6, 18, [
            ("evde yumurta, peynir ve biraz ıspanak var, akşama ne yapabilirim",
             "Ispanaklı omlet iyi gider: ıspanağı tavada iki dakika söndür, çırpılmış yumurtayı ekle, üstüne peyniri rendele ve kapağı kapalı pişir. 15 dakikada hazır."),
        ]),
        (3, 11, [
            ("geçen hafta tez için ne kadar çalışmışım",
             "Geçen hafta 9 odak oturumunda 6 saat 40 dakika tez üzerinde çalıştın; en verimli günün çarşambaydı (2 saat 30 dakika)."),
            ("bu hafta nasıl gidiyor",
             "Bu hafta şimdiye kadar 4 oturumda 3 saat 15 dakika. Bu tempoyla geçen haftayı yakalarsın.")
        ]),
        (1, 20, [
            ("yarınki sunum için bana üç maddelik bir açılış cümlesi öner",
             "1) \"Bugün size bilgisayarınızda, internete hiçbir şey göndermeden çalışan bir asistanı göstereceğim.\" 2) \"Friday, kaçırdığı istekleri kendi kendine öğreniyor.\" 3) \"Ve bunu yaparken eskisinden kötü olmayacağını kendisi ölçüyor.\""),
        ]),
        (0, 9, [
            ("günaydın, bugün neler var",
             "Günaydın. Bugün takvimin boş; fizik ödevinin son günü perşembe, cuma 14:30'da proje toplantın var. Hava 15 derece, parçalı bulutlu."),
        ])
    ];

    private static readonly (int DaysAgo, string Fact)[] Facts =
    [
        (26, "Yüksek lisans tezim bilgisayarda yerel çalışan sesli asistanlar üzerine."),
        (25, "Tez danışmanımla görüşmeler perşembe günleri."),
        (24, "Kahveyi sütsüz içerim."),
        (22, "Laktoza toleransım düşük."),
        (20, "Sabahları genelde 9 gibi çalışmaya başlarım."),
        (17, "En sevdiğim dizi Dark."),
        (15, "Annemin doğum günü 14 Mart."),
        (11, "Spor salonuna salı, perşembe ve cumartesi gidiyorum."),
        (8, "Tez savunmam ocağın son haftasında."),
        (4, "Bilgisayarımda 16 GB ekran kartı var.")
    ];

    private static void Chats(string data, DateTime now)
    {
        var clock = new SeedClock(now);
        var chats = new ChatStore(Path.Combine(data, "chats"), clock);
        foreach (var (daysAgo, hour, turns) in Conversations)
        {
            clock.Now = now.Date.AddDays(-daysAgo).AddHours(hour).AddMinutes(12);
            if (clock.Now > now)
            {
                clock.Now = now.AddMinutes(-30);
            }

            chats.NewChat();
            foreach (var (user, friday) in turns)
            {
                chats.Append(user, friday);
                clock.Now = clock.Now.AddMinutes(2);
            }
        }

        chats.NewChat();
    }

    private static void Memory(string data, DateTime now)
    {
        var clock = new SeedClock(now);
        var memory = new MemoryStore(Path.Combine(data, "memory.json"), clock);
        foreach (var (daysAgo, fact) in Facts)
        {
            clock.Now = now.AddDays(-daysAgo).AddHours(-3);
            memory.Remember(fact, out _);
        }
    }

    // ---- İşler, hatırlatmalar, alışkanlıklar ---------------------------------------------------------------------------

    private static void Work(string data, DateTime now)
    {
        var todos = new TodoStore(Path.Combine(data, "todos.json"));
        var today = DateOnly.FromDateTime(now);
        (string Text, int Created, int? Done, int? Due, bool Important)[] items =
        [
            ("literatür tablosunu güncelle", 20, 17, null, false),
            ("etik kurul formunu imzalat", 18, 14, null, true),
            ("veri setini temizle", 15, 11, null, false),
            ("deney sonuçlarını grafiğe dök", 12, 8, null, false),
            ("danışmana ara rapor gönder", 9, 6, null, true),
            ("niyet modelini yeniden eğit", 7, 5, null, false),
            ("bench sonuçlarını tabloya ekle", 5, 2, null, false),
            ("sunum slaytlarının ilk taslağı", 4, 1, null, true),
            ("tez 4. bölüm: değerlendirme", 6, null, 5, true),
            ("sunum provası yap", 2, null, 1, true),
            ("kaynakçayı APA biçimine çevir", 3, null, 9, false),
            ("kütüphaneye kitapları iade et", 1, null, 3, false)
        ];
        foreach (var (text, created, done, due, important) in items)
        {
            var item = todos.Add(text, now.AddDays(-created).Date.AddHours(10), due is { } days ? today.AddDays(days) : null, important);
            if (done is { } finished)
            {
                todos.Complete(item.Id, now.AddDays(-finished).Date.AddHours(17).AddMinutes(created * 3));
            }
        }

        var reminders = new ReminderStore(Path.Combine(data, "reminders.json"));
        reminders.Add(now.Date.AddDays(1).AddHours(10), "Danışmanla tez görüşmesi", now);
        reminders.Add(now.Date.AddDays(2).AddHours(19), "Spor salonu", now);
        reminders.Add(now.Date.AddDays(4).AddHours(9).AddMinutes(30), "Sunum provası, laboratuvarda", now);
        reminders.Add(now.Date.AddDays(1).AddHours(20), "Annemi ara", now);

        var habits = new HabitBook(Path.Combine(data, "habit-book.json"));
        var start = today.AddDays(-Days);
        habits.Add("Kitap okuma", start);
        habits.Add("Spor", start, perWeek: 3);
        habits.Add("Yürüyüş", start.AddDays(10));
        for (var day = start; day <= today; day = day.AddDays(1))
        {
            var offset = today.DayNumber - day.DayNumber;
            // Kitap: son 9 gün kesintisiz, öncesinde ara ara.
            if (offset <= 8 || offset % 3 != 0)
            {
                habits.Mark("Kitap okuma", day);
            }

            if (day.DayOfWeek is DayOfWeek.Tuesday or DayOfWeek.Thursday or DayOfWeek.Saturday && offset != 12)
            {
                habits.Mark("Spor", day);
            }

            if (day > start.AddDays(10) && offset % 4 != 1 && offset > 0)
            {
                habits.Mark("Yürüyüş", day);
            }
        }

        var lists = new ListStore(Path.Combine(data, "lists.json"));
        lists.Add("market", "ekmek, peynir, ıspanak, domates");
    }

    private static void Money(string data, DateTime now, Random random)
    {
        var expenses = new ExpenseBook(Path.Combine(data, "expenses.json"));
        expenses.AddBill("Spotify", 99, 12);
        expenses.AddBill("İnternet", 450, 20);
        expenses.AddBill("Telefon", 380, 5);
        for (var back = Days - 1; back >= 0; back--)
        {
            var day = now.Date.AddDays(-back);
            if (random.NextDouble() < 0.75)
            {
                expenses.Add(random.Next(6, 12) * 10, "kahve", day.AddHours(10).AddMinutes(random.Next(0, 50)));
            }

            if (random.NextDouble() < 0.5)
            {
                expenses.Add(random.Next(12, 30) * 10, random.NextDouble() < 0.5 ? "öğle yemeği" : "döner", day.AddHours(13).AddMinutes(random.Next(0, 40)));
            }

            if (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Wednesday)
            {
                expenses.Add(random.Next(25, 60) * 10, "market", day.AddHours(18).AddMinutes(random.Next(0, 50)));
            }

            if (random.NextDouble() < 0.3)
            {
                expenses.Add(random.Next(2, 6) * 10 + 5, "ulaşım", day.AddHours(8).AddMinutes(30));
            }
        }

        expenses.Add(250, "kitap", now.Date.AddDays(-11).AddHours(16));
        expenses.Add(420, "sinema ve yemek", now.Date.AddDays(-8).AddHours(21));
        foreach (var bill in expenses.Bills)
        {
            var paid = new DateTime(now.Year, now.Month, 1).AddMonths(-1).AddDays(bill.Day - 1).AddHours(12);
            if (paid < now)
            {
                expenses.PayBill(bill.Name, paid);
            }
        }
    }

    // ---- Notlar, günlük, otomasyonlar, kısayollar, gizlilik --------------------------------------------------------------

    private static void Writing(string data, DateTime now)
    {
        var notes = new NoteStore(Path.Combine(data, "notes.md"));
        notes.Add("Tez başlığı önerisi: Yerel Büyük Dil Modelleriyle Gizliliği Koruyan Türkçe Sesli Asistan", now.AddDays(-21));
        notes.Add("Danışman: değerlendirme bölümünde hem genel test hem kullanıcıya özgü söyleyişler ayrı raporlansın", now.AddDays(-13));
        notes.Add("Sunum 5 dakika: açılış, canlı demo (otomasyon + öğrenme), sonuç", now.AddDays(-2));

        var journal = new JournalStore(Path.Combine(data, "journal"));
        journal.Add(now.AddDays(-10).Date.AddHours(23), "Niyet modelini eğittim, dolaylı isteklerde araç bulma %46'dan %74'e çıktı. Çok mutluyum.");
        journal.Add(now.AddDays(-5).Date.AddHours(22).AddMinutes(30), "Danışman görüşmesi iyi geçti; kendi kendine öğrenme fikrini çok beğendi.");
        journal.Add(now.AddDays(-1).Date.AddHours(23).AddMinutes(10), "Sunum provası: süre 5 dakikayı biraz aşıyor, demoyu kısaltmalıyım.");
    }

    private static void Automations(string data, DateTime now)
    {
        var book = new AutomationBook(Path.Combine(data, "automations.json"));
        (string Sentence, int Created, int[] Fired)[] rules =
        [
            ("Spotify açılınca sesi 30 yap", 18, [17, 15, 14, 11, 9, 7, 6, 4, 3, 1, 0]),
            ("her sabah 9'da günün özetini oku", 16, [15, 14, 13, 12, 11, 10, 9, 8, 7, 6, 5, 4, 3, 2, 1, 0]),
            ("Discord kapanınca odak modunu aç", 12, [10, 8, 5, 2]),
            ("pil yüzde 20'nin altına düşünce parlaklığı azalt", 9, [6, 2]),
            ("ekranda hata yazısı çıkınca haber ver", 5, [4, 1]),
            ("internet gidince bana söyle", 3, [])
        ];
        foreach (var (sentence, created, fired) in rules)
        {
            if (QuickIntents.Automation(sentence) is not { } draft)
            {
                continue;
            }

            var rule = book.Add(draft.ToRule(now.AddDays(-created).Date.AddHours(20)));
            foreach (var daysAgo in fired.Order().Reverse())
            {
                var at = now.Date.AddDays(-daysAgo).AddHours(9).AddMinutes(daysAgo % 5 * 7);
                book.MarkFired(rule.Id, at > now ? now.AddMinutes(-20) : at);
            }

            // Ekran okuyan kural kapalı başlar: sunum sırasında öndeki pencere okunmasın; sayfadan tek tıkla açılır.
            if (rule.Trigger == AutomationTrigger.ScreenText)
            {
                book.SetEnabled(rule.Id, false);
            }
        }
    }

    private static void Shortcuts(string data)
    {
        var shortcuts = new LearnedShortcuts(Path.Combine(data, "shortcuts.json"));
        (string Text, string Tool, Dictionary<string, string> Arguments)[] learned =
        [
            ("müziği durdur", "medya", new() { ["komut"] = "durdur" }),
            ("spotify'ı aç", "uygulama_ac", new() { ["ad"] = "Spotify" }),
            ("dolar ne kadar", "doviz", new() { ["birim"] = "USD" })
        ];
        foreach (var (text, tool, arguments) in learned)
        {
            for (var time = 0; time < LearnedShortcuts.Confirmations; time++)
            {
                shortcuts.Observe(text, tool, arguments);
            }
        }
    }

    private static void Ledger(string data, DateTime now)
    {
        var clock = new SeedClock(now);
        var ledger = new PrivacyLedger(Path.Combine(data, "ledger"), clock);
        (int DaysAgo, int Hour, DataFlow Flow, string Category, string Detail)[] entries =
        [
            (6, 9, DataFlow.Outbound, "Hava durumu", "İstanbul için tahmin (Open-Meteo); konum yalnızca şehir adı"),
            (6, 21, DataFlow.Local, "Ses", "Konuşma bu bilgisayarda yazıya çevrildi (Whisper)"),
            (5, 11, DataFlow.Local, "Belgeler", "Belgeler klasörü dizinlendi: 214 dosya"),
            (4, 15, DataFlow.Local, "Ekran", "Öndeki pencere okundu (OCR, yerel); görüntü saklanmadı"),
            (3, 10, DataFlow.Outbound, "Bilgi", "Vikipedi'de arandı: \"Whisper (konuşma tanıma)\""),
            (2, 16, DataFlow.Local, "Öğrenme", "Niyet modeli bu bilgisayarda ince ayarlandı; hiçbir şey dışarı çıkmadı"),
            (1, 9, DataFlow.Outbound, "Döviz", "Güncel kur (TCMB)"),
            (0, 9, DataFlow.Outbound, "Hava durumu", "İstanbul için tahmin (Open-Meteo); konum yalnızca şehir adı")
        ];
        foreach (var (daysAgo, hour, flow, category, detail) in entries)
        {
            clock.Now = now.Date.AddDays(-daysAgo).AddHours(hour);
            if (clock.Now <= now)
            {
                ledger.Record(flow, category, detail);
            }
        }
    }

    // ---- Kendi kendine öğrenme: gerçek ince ayar, gerçek ölçüm ------------------------------------------------------------

    /// <summary>Kaçırılan söyleyişler ve benzerleri (ilk turunkiler Gemma'nın canlı denemede ürettikleri).</summary>
    private static readonly (int DaysAgo, (string Text, string Tool, string[] Paraphrases)[] Missed)[] Rounds =
    [
        (6, [
            ("çay demleniyor, yedi dakika sonra beni bir dürt", "zamanlayici",
            [
                "Çay demlenirken yedi dakika sonra beni ara.", "Yedi dakika sonra beni araman için bir zamanlayıcı kur.",
                "Çay demlenmeye başladı, yedi dakika sonra beni ara.", "Bir zamanlayıcı kur ki çay demlendikten yedi dakika sonra beni ara.",
                "Yedi dakika sonra beni ara, çay demlenirken.", "Demlikteki çay için yedi dakika sonra beni arat.",
                "Çay demleniyor, yedi dakikalık bir bekleyişten sonra beni ara.", "Bu çay demlenme süresi bitince yedi dakika sonra beni ara."
            ]),
            ("dün akşamki dönerle kola 260 tutmuştu, onu da yaz", "harcama",
            [
                "Dünkü döner ve kola 260 TL olmuş, bunu da kaydet.", "Geçen akşam yediğimiz döner ve kola toplamda 260'a geldi, bunu da sisteme gir.",
                "Dün akşamki döner ve kola faturası 260 idi, onu da ekle.", "O döner ve kola, dün akşam 260 TL'ye mal olmuştu, bunu da not et.",
                "260 TL'lik döner ve kola masrafını da kaydet lütfen.", "Dün akşamki o döner ve kola için ödediğimiz 260'ı da yaz.",
                "Dönerle kola, dün akşam 260 TL oldu, bunu da harcama olarak ekle."
            ]),
            ("geçen sefer bana hangi diziyi önermiştin", "gecmis",
            [
                "Daha önce hangi diziyi tavsiye etmiştin?", "Geçen sefer önerdiğin dizi neydi?", "Hatırlarsan, bana hangi diziyi söylemiştin?",
                "Hangi diziye yönlendirmiştin en son?", "Daha önce bahsettiğin dizi hangisiydi?", "Bana önerdiğin o diziyi tekrar söyler misin?",
                "Konuşurken bir dizi önermiştin, adı neydi?", "Önceki sohbetimizde hangi diziden bahsetmiştin?"
            ]),
            ("şu açık sözleşmede fesih maddesi ne diyor", "onumdeki",
            [
                "Bu sözleşmedeki fesih şartları nelerdir?", "Fesihle ilgili madde neyi belirtiyor?", "Sözleşmenin bitiş koşulları hakkında bilgi verir misin?",
                "O anlaşmadaki cayma/fesih hükmü nedir?", "Fesih maddesi ne diyor acaba?", "Bu sözleşme nasıl sonlandırılabilir?",
                "Fesihle ilgili kısım neyi içeriyor?", "Açık olan sözleşmede fesih nasıl düzenlenmiş?"
            ])
        ]),
        (3, [
            ("bu ay dışarıda yemeğe ne kadar gitti", "harcama",
            [
                "Bu ay restoranlara ne kadar para verdim?", "Dışarıda yemek bu ay bana kaça patladı?", "Bu ay yeme içmeye toplam ne harcadım?",
                "Bu ayki dışarıda yemek masraflarım ne kadar?", "Bu ay kafe ve restoranlara giden para ne kadar?", "Ay başından beri dışarıda yemeğe ne ödedim?",
                "Bu ay yemek harcamalarım toplam ne tuttu?", "Dışarıda yediklerime bu ay ne kadar verdim?"
            ]),
            ("makarnayı suya attım, dokuz dakikaya haber ver", "zamanlayici",
            [
                "Makarna kaynıyor, dokuz dakika sonra haber verir misin?", "Dokuz dakika sonra makarnaya bakmamı söyle.", "Makarna için dokuz dakikalık bir süre tut.",
                "Makarnayı suya koydum, dokuz dakika sonra uyar.", "Dokuz dakika sonra makarnayı süzmem gerektiğini hatırlat.", "Makarna pişiyor, dokuz dakikaya beni uyar.",
                "Dokuz dakika dolunca makarna için haber ver.", "Makarnayı ocağa attım, dokuz dakika sonra söyle."
            ]),
            ("ekrandaki bu grafikte en yüksek değer hangisi", "ekran_metni",
            [
                "Şu grafikte en büyük değer hangisi?", "Ekrandaki grafiğin en yüksek noktası ne?", "Bu grafikte zirve hangi değer?",
                "Ekranda gördüğüm grafikte en yüksek rakam ne?", "Grafikteki en büyük sayı hangisi?", "Önümdeki grafikte en tepedeki değer ne?",
                "Bu çizelgede en yüksek değer kaç?", "Ekrandaki tablo grafiğinde maksimum hangisi?"
            ])
        ]),
        (1, [
            ("sunumdan önce yarım saatlik bir odak başlat", "ritim",
            [
                "Sunumdan önce otuz dakika odaklanmak istiyorum, başlat.", "Yarım saatlik bir odak oturumu aç.", "Otuz dakikalık odak süresi başlat.",
                "Sunum öncesi yarım saat çalışma modu aç.", "Bana yarım saatlik odak zamanı başlat.", "Otuz dakika boyunca odak modunu aç.",
                "Yarım saat odaklanacağım, süreyi başlat.", "Sunuma hazırlanmak için 30 dakikalık odak başlat."
            ]),
            ("eurodaki son durum ne", "doviz",
            [
                "Euro şu an kaç lira?", "Euro kuru ne durumda?", "Güncel euro fiyatı ne?", "Euro bugün ne kadar?",
                "Euro'nun son kuru kaç?", "Şu an bir euro kaç TL?", "Euro'da son durum nedir?", "Euro kuru şu sıralar ne kadar?"
            ])
        ])
    ];

    private static void Learning(string data, string models, DateTime now)
    {
        if (IntentModel.TryLoad(Path.Combine(models, "intent.bin")) is not { } model)
        {
            return;
        }

        var current = model;
        var store = new IntentLearning(Path.Combine(data, "learning"));
        var at = now;
        var paraphrases = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var learner = new IntentLearner(store, models, (_, user, _) =>
            Task.FromResult(string.Join('\n', paraphrases.First(pair => user.Contains(pair.Key, StringComparison.Ordinal)).Value)))
        {
            Current = () => current,
            Deploy = tuned => current = tuned,
            Clock = () => at
        };
        foreach (var (daysAgo, missed) in Rounds)
        {
            foreach (var (text, tool, phrases) in missed)
            {
                at = now.Date.AddDays(-daysAgo - 1).AddHours(14).AddMinutes(text.Length);
                paraphrases[text] = phrases;
                store.Observe(text, tool, "kaçırdı", at);
            }

            at = now.Date.AddDays(-daysAgo).AddHours(daysAgo == 1 ? 13 : 2).AddMinutes(17);
            learner.LearnAsync(spoken: false, CancellationToken.None).GetAwaiter().GetResult();
        }

        // Sırada bekleyenler: sunumda "Şimdi öğren" ile canlı öğretilebilir (Gemma açıksa).
        store.Observe("yarım saat sonra çayı demlemeyi unutmayayım", "zamanlayici", "kaçırdı", now.AddHours(-3));
        store.Observe("bu ayki faturalardan hangisi hâlâ ödenmedi", "sabit_gider", "kaçırdı", now.AddHours(-1));
    }
}
