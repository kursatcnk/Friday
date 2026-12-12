using System.Globalization;
using System.Text.Json;
using Friday.Core;

namespace Friday.Infrastructure;

/// <summary>
/// Sunum modunun geçmişi: Friday dört haftadır kullanılıyormuş gibi kayıtlar. Tek bir kişinin hayatı: hafta içi 09.00–18.00
/// iş analisti (Jira, Confluence, Power BI, gereksinim dokümanları, toplantılar), akşamları okul ödevleri (veri bilimi, bilişim
/// hukuku), salı-perşembe akşamları ve cumartesi serbest web tasarımı. Ekran süresi ve ritim, sohbetler, hafıza, işler,
/// alışkanlıklar, harcamalar, notlar, günlük, otomasyonlar, öğrenilmiş kısayollar, gizlilik kaydı ve kendi kendine öğrenme
/// turları. Kayıtlar Friday'in kendi depolarıyla, geçmiş tarihli saatle yazılır (dosya biçimi elle yazılmaz); sohbetlerdeki
/// sayılar (ödev süresi, kahve harcaması) aynı kayıtlardan hesaplanır, sunumda sorulunca çelişmez. Öğrenme turları gerçek ince
/// ayar ve gerçek ölçümdür. Yalnızca sunum klasörüne (D:\Friday\sunum) yazılır, gerçek kayıtlara dokunulmaz. Kişisel bilgi
/// yoktur; rastgelelik sabit tohumludur.
/// </summary>
public static class PresentationHistory
{
    /// <summary>Geçmişin yazıldığını gösteren dosya; varsa yeniden yazılmaz.</summary>
    public const string Marker = "gecmis-eklendi";

    /// <summary>Kaç günlük geçmiş.</summary>
    public const int Days = 28;

    private static readonly JsonSerializerOptions RhythmJson = new() { WriteIndented = true };
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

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
        var days = Activity(data, now, random);
        var coffee = Money(data, now, random);
        Chats(data, now, days, coffee);
        Memory(data, now);
        Work(data, now);
        Writing(data, now);
        Automations(data, now);
        Shortcuts(data);
        Ledger(data, now);
        Learning(data, models, now);
        File.WriteAllText(Path.Combine(data, Marker), now.ToString("O", CultureInfo.InvariantCulture));
        return true;
    }

    /// <summary>
    /// Örnek geçmiş bugünden önceki bir günde mi kuruldu: o zaman ödevler "6 gün önce geçti" görünür, geçmiş hatırlatmalar
    /// açılışta topluca okunur. İşaret okunamıyorsa eski sayılmaz (klasör boşuna silinmesin).
    /// </summary>
    public static bool IsStale(string data, DateTime now)
    {
        try
        {
            var path = Path.Combine(data, Marker);
            return File.Exists(path)
                && DateTime.TryParse(File.ReadAllText(path).Trim(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var seeded)
                && seeded.Date < now.Date;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Bilişim hukuku ödevinin teslimi: 22 Aralık (geçtiyse bir sonraki yılın).</summary>
    public static DateOnly LawDue(DateOnly today)
    {
        var due = new DateOnly(today.Year, 12, 22);
        return due < today ? due.AddYears(1) : due;
    }

    /// <summary>Elle ayarlanan saat: depolar kaydın zamanını buradan alır.</summary>
    private sealed class SeedClock(DateTime start) : TimeProvider
    {
        public DateTime Now { get; set; } = start;

        public override DateTimeOffset GetUtcNow() => new DateTimeOffset(Now).ToUniversalTime();
    }

    // ---- Ekran süresi ve ritim -------------------------------------------------------------------------------------

    private const string DataScience = "veri bilimi ödevi";
    private const string Law = "bilişim hukuku ödevi";

    /// <summary>
    /// Hafta içi 09.00–18.00 iş (öğle arası bir saat); akşamları pazartesi-çarşamba ödev, salı-perşembe web tasarımı, cuma
    /// boş. Cumartesi öğlen web işi, pazar ödev günü. Son on günde ödevlerin çoğu bugün teslim edilecek veri bilimi ödevine gider.
    /// </summary>
    private static List<RhythmDay> Activity(string data, DateTime now, Random random)
    {
        // Klasörde gerçek kayıtlar varsa korunur: örnekler onların üstüne eklenir, gerçek aralıklarla çakışan örnek atlanır.
        var screen = Read(Path.Combine(data, "screentime.json"), ScreenTimeLog.FromJson) ?? new ScreenTimeLog();
        var hourly = Read(Path.Combine(data, "screen-time-by-hour.json"), HourlyActivity.FromJson) ?? new HourlyActivity();
        var hours = Read(Path.Combine(data, "active-hours.json"), ActiveHours.FromJson) ?? new ActiveHours();
        var rhythm = Path.Combine(data, "rhythm");
        Directory.CreateDirectory(rhythm);
        var result = new List<RhythmDay>();
        for (var back = Days - 1; back >= 0; back--)
        {
            var date = now.Date.AddDays(-back);
            var blocks = new List<(DateTime Start, DateTime End, string Kind)>();
            switch (date.DayOfWeek)
            {
                case DayOfWeek.Saturday:
                    blocks.Add((date.AddHours(11).AddMinutes(random.Next(0, 40)), date.AddHours(16).AddMinutes(random.Next(0, 40)), "web"));
                    break;
                case DayOfWeek.Sunday:
                    blocks.Add((date.AddHours(12).AddMinutes(random.Next(0, 40)), date.AddHours(17).AddMinutes(random.Next(0, 30)), "odev"));
                    blocks.Add((date.AddHours(20).AddMinutes(random.Next(0, 30)), date.AddHours(22).AddMinutes(random.Next(0, 40)), "bos"));
                    break;
                default:
                    blocks.Add((date.AddHours(9).AddMinutes(random.Next(0, 15)), date.AddHours(12).AddMinutes(random.Next(25, 45)), "is"));
                    blocks.Add((date.AddHours(13).AddMinutes(random.Next(25, 45)), date.AddHours(18).AddMinutes(random.Next(0, 35)), "is"));
                    var evening = date.DayOfWeek switch
                    {
                        DayOfWeek.Monday or DayOfWeek.Wednesday => "odev",
                        DayOfWeek.Tuesday or DayOfWeek.Thursday => "web",
                        _ => "bos"
                    };
                    blocks.Add((date.AddHours(20).AddMinutes(random.Next(15, 50)), date.AddHours(23).AddMinutes(random.Next(0, 40)), evening));
                    break;
            }

            var file = Path.Combine(rhythm, $"{date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}.json");
            var water = random.Next(3, 8);
            var day = Read(file, json => JsonSerializer.Deserialize<RhythmDay>(json)) ?? new RhythmDay { Date = DateOnly.FromDateTime(date) };
            day.Water = Math.Max(day.Water, water);
            var real = day.Segments.ToList();
            foreach (var (start, blockEnd, kind) in blocks)
            {
                var end = back == 0 && blockEnd > now.AddMinutes(-2) ? now.AddMinutes(-2) : blockEnd;
                var at = start;
                while (at < end)
                {
                    var chance = kind switch { "is" => 0.35, "odev" => 0.6, "web" => 0.55, _ => 0.0 };
                    var focus = random.NextDouble() < chance;
                    var length = focus ? (random.NextDouble() < 0.5 ? 25 : 50) : random.Next(20, 70);
                    var stop = at.AddMinutes(length) > end ? end : at.AddMinutes(length);
                    if (stop - at < TimeSpan.FromMinutes(5))
                    {
                        break;
                    }

                    if (real.Any(segment => segment.Start < stop && at < segment.End))
                    {
                        at = stop.AddMinutes(random.Next(5, 16));
                        continue;
                    }

                    var task = kind switch
                    {
                        "is" => random.NextDouble() < 0.6 ? "gereksinim analizi" : "Power BI raporu",
                        "odev" => random.NextDouble() < (back <= 10 ? 0.8 : 0.5) ? DataScience : Law,
                        _ => "klinik sitesi tasarımı"
                    };
                    for (var slice = at; slice < stop; slice = slice.AddMinutes(5))
                    {
                        var seconds = (int)Math.Min(300, (stop - slice).TotalSeconds);
                        var app = App(focus, task, kind, random);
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

                    day.Breaks++;
                    at = stop.AddMinutes(random.Next(5, 16));
                }
            }

            day.Segments.Sort((a, b) => a.Start.CompareTo(b.Start));
            day.Sessions.Sort((a, b) => a.Start.CompareTo(b.Start));
            result.Add(day);
            File.WriteAllText(file, JsonSerializer.Serialize(day, RhythmJson));
        }

        File.WriteAllText(Path.Combine(data, "screentime.json"), screen.ToJson());
        File.WriteAllText(Path.Combine(data, "screen-time-by-hour.json"), hourly.ToJson());
        File.WriteAllText(Path.Combine(data, "active-hours.json"), hours.ToJson());
        return result;
    }

    /// <summary>Var olan bir kayıt dosyasını okur; yoksa ya da okunamıyorsa null.</summary>
    private static T? Read<T>(string file, Func<string, T?> parse)
        where T : class
    {
        try
        {
            return File.Exists(file) && File.ReadAllText(file) is { Length: > 0 } json ? parse(json) : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string App(bool focus, string task, string kind, Random random)
    {
        var roll = random.NextDouble();
        if (focus)
        {
            return task switch
            {
                "gereksinim analizi" => roll < 0.4 ? "Confluence" : roll < 0.65 ? "Word" : roll < 0.85 ? "Jira" : "Miro",
                "Power BI raporu" => roll < 0.6 ? "Power BI" : roll < 0.9 ? "Excel" : "DBeaver",
                DataScience => roll < 0.65 ? "Visual Studio Code" : roll < 0.9 ? "Chrome" : "Excel",
                Law => roll < 0.6 ? "Word" : "Chrome",
                _ => roll < 0.55 ? "Figma" : roll < 0.85 ? "Visual Studio Code" : "Chrome"
            };
        }

        return kind switch
        {
            "is" => roll < 0.3 ? "Teams" : roll < 0.5 ? "Outlook" : roll < 0.65 ? "Jira" : roll < 0.8 ? "Excel" : roll < 0.9 ? "Chrome" : "Confluence",
            "odev" => roll < 0.4 ? "Chrome" : roll < 0.6 ? "Visual Studio Code" : roll < 0.75 ? "Word" : roll < 0.9 ? "YouTube" : "WhatsApp",
            "web" => roll < 0.35 ? "Figma" : roll < 0.6 ? "Chrome" : roll < 0.8 ? "Visual Studio Code" : roll < 0.9 ? "WhatsApp" : "Spotify",
            _ => roll < 0.35 ? "YouTube" : roll < 0.55 ? "Netflix" : roll < 0.75 ? "WhatsApp" : roll < 0.9 ? "Chrome" : "Spotify"
        };
    }

    // ---- Sohbetler ve hafıza -----------------------------------------------------------------------------------------

    /// <summary>
    /// Kullanıcının kendi ağzından, konuşur gibi söylediği bilgiler. Hepsi öbür kayıtlarla örtüşür: mesai ve ritim, spor
    /// günleri ve alışkanlıklar, İstanbulkart ve market harcamaları, işler ve hatırlatmalar. Aynı tek değerli özelliğe
    /// (işyeri, okul, adres) iki bilgi düşmesin diye "çalış-", "gidiyorum", "oturuyorum" geçmez, "okul" bir kez geçer; yoksa
    /// hafıza yenisini eskisinin güncellemesi sayıp eskisini siler.
    /// </summary>
    private static readonly (int DaysAgo, string Fact)[] Facts =
    [
        (27, "İş analistiyim; ekipte Jira ve Confluence kullanıyoruz."),
        (27, "Hafta içi mesaim 09.00–18.00, öğle arası 12.30'da."),
        (26, "Her sabah 09.30'da daily toplantımız var."),
        (25, "Sprintlerimiz iki haftalık; sprint planlama pazartesi 10.00'da."),
        (24, "Şu sıralar ödeme modülünün iade akışıyla uğraşıyorum."),
        (22, "Q4 satış panosu Power BI'da, onun bakımı bende."),
        (21, "Bu dönem okulda veri bilimi ve bilişim hukuku derslerim var; dersler akşam."),
        (21, "Veri bilimi ödevlerini Python ile VS Code'da yapıyorum."),
        (20, "Pazartesi ve çarşamba akşamları, pazar da öğleden sonra ödevlerimi yapıyorum."),
        (19, "Salı ve perşembe akşamları ile cumartesi sabahları serbest web tasarımı yapıyorum."),
        (18, "Tasarımları Figma'da yapıp siteleri VS Code'da kodluyorum."),
        (17, "Kahveyi sütsüz ve şekersiz içerim."),
        (16, "Salı ve perşembe günleri iş çıkışı, cumartesi de öğleden sonra spor yapıyorum."),
        (15, "Her gece yatmadan yarım saat kitap okurum."),
        (14, "Şu an bir diş kliniğinin sitesini yapıyorum; ana renk açık mavi."),
        (13, "İşe toplu taşımayla gidip geliyorum; İstanbulkart'ı pazartesi sabahları dolduruyorum."),
        (11, "Odaklanırken Spotify'da lo-fi dinlerim."),
        (10, "Bu yıl Power BI sertifikası almak istiyorum."),
        (9, "Bilişim hukuku ödevimin konusu KVKK ve çerezler; 22 Aralık'ta teslim."),
        (8, "Kısa, gerilimli dizileri severim."),
        (7, "Yöneticim haftalık raporu cuma öğlene kadar istiyor."),
        (5, "Toplantı notlarını Confluence'ta tutuyorum."),
        (4, "Market alışverişini çarşamba akşamları ve cumartesi günleri yapıyorum."),
        (3, "Bu ay dışarıda daha az yemek istiyorum."),
        (2, "Genelde gece 12 gibi yatıp 07.30'da kalkıyorum.")
    ];

    /// <summary>Hafızaya yazılan bilgi sayısı (sunum testleri için).</summary>
    public static int FactCount => Facts.Length;

    private static void Chats(string data, DateTime now, IReadOnlyList<RhythmDay> days, IReadOnlyList<(DateTime At, decimal Amount)> coffee)
    {
        var conversations = new List<(int DaysAgo, int Hour, (string User, string Friday)[] Turns)>
        {
            (24, 11, [
                ("şifre sıfırlama user story'si için kabul kriterlerini given when then formatında yaz",
                 "Senaryo 1, kayıtlı e-posta: Given kullanıcı giriş sayfasında \"Şifremi unuttum\"a tıkladı, When kayıtlı e-posta adresini girip gönderdiğinde, Then 15 dakika geçerli bir sıfırlama bağlantısı e-postasına gönderilir.\n"
                 + "Senaryo 2, kayıtsız e-posta: Given kullanıcı sıfırlama formunda, When sistemde olmayan bir adres girdiğinde, Then aynı genel mesaj gösterilir; hesabın var olup olmadığı belli edilmez.\n"
                 + "Senaryo 3, süresi dolmuş bağlantı: Given bağlantı 15 dakikadan eski, When kullanıcı bağlantıya tıkladığında, Then \"Bağlantının süresi doldu\" mesajı ve yeni bağlantı isteme seçeneği gösterilir."),
                ("yeni şifre kuralını da ekle",
                 "Senaryo 4, zayıf şifre: Given kullanıcı yeni şifre ekranında, When 8 karakterden kısa ya da rakam içermeyen bir şifre girdiğinde, Then kaydet düğmesi pasif kalır ve eksik kural kırmızıyla gösterilir.")
            ]),
            (21, 21, [
                ("pandas'ta eksik değerleri sütun ortalamasıyla nasıl doldururum",
                 "Bütün sayısal sütunlar için: df = df.fillna(df.mean(numeric_only=True)). Tek bir sütun için: df[\"yas\"] = df[\"yas\"].fillna(df[\"yas\"].mean()). Aykırı değer çoksa ortalama yerine medyan (median()) daha güvenli."),
                ("kategorik sütunlarda ne yapayım",
                 "En sık görülen değerle doldurabilirsin: df[\"sehir\"] = df[\"sehir\"].fillna(df[\"sehir\"].mode()[0]). Eksik oranı yüksekse \"Bilinmiyor\" diye ayrı bir kategori açmak bilgiyi kaybetmemek için daha iyi olabilir.")
            ]),
            (18, 16, [
                ("iş birimine UAT'nin bir hafta kayacağını bildiren kibar bir mail yaz",
                 "Konu: UAT tarihinde güncelleme\n\nMerhaba,\n\nÖdeme modülündeki iade akışında yapılan son değişikliklerin testleri planlanandan uzun sürdüğü için kullanıcı kabul testlerini bir hafta ileri almamız gerekiyor. Yeni başlangıç tarihini ve güncel test senaryolarını yarın paylaşacağım.\n\nAnlayışınız için teşekkür ederim.\nİyi çalışmalar"),
                ("biraz daha kısa olsun",
                 "Merhaba, iade akışındaki son değişikliklerin testleri uzadığı için UAT bir hafta kayacak. Yeni tarihi ve senaryoları yarın paylaşacağım. Teşekkürler, iyi çalışmalar.")
            ]),
            (15, 22, [
                ("diş kliniği sitesinin ana sayfasında hangi bölümler olmalı",
                 "Sırayla: 1) kısa bir karşılama cümlesi ve \"Randevu al\" düğmesi, 2) hizmetler (implant, ortodonti, beyazlatma…), 3) hekimler ve kısa özgeçmişleri, 4) hasta yorumları, 5) sık sorulan sorular, 6) adres, harita ve çalışma saatleri. Telefonda randevu düğmesi her zaman görünür kalsın.")
            ]),
            (12, 23, [
                ("kvkk'da açık rıza ile aydınlatma yükümlülüğü arasındaki fark ne",
                 "Aydınlatma yükümlülüğü (KVKK m. 10) her veri işlemede geçerli: kimin, hangi amaçla ve hangi hukuki sebeple veri işlediği ve kişinin hakları anlatılır; onay alınmaz, yalnızca bilgi verilir. Açık rıza ise işleme şartlarından yalnızca biri (m. 5 ve 6): sözleşmenin kurulması, kanuni yükümlülük ya da meşru menfaat gibi başka bir sebep yoksa gerekir ve belirli bir konuya ilişkin, bilgilendirilmiş, özgür iradeyle verilmiş olmalıdır. Bu yüzden iki metin ayrı hazırlanır; aydınlatma metnine onay kutusu konmaz.")
            ]),
            (9, 22, [
                ("akşam izlemek için kısa ve gerilimli bir dizi önerir misin",
                 "Adolescence iyi bir seçim: 4 bölüm, her bölüm tek plan çekilmiş. Biraz daha uzun ve gizemli bir şey istersen Severance.")
            ]),
            (6, 11, [("son bir haftada ödevlere ne kadar çalışmışım", StudyAnswer(now.Date.AddDays(-6), days))]),
            (4, 13, [("son bir haftada kahveye ne kadar harcamışım", CoffeeAnswer(now.Date.AddDays(-4).AddHours(13), coffee))]),
            (1, 23, [
                ("confusion matrix'te precision ve recall'u nasıl yorumlarım, ödevde soruyor",
                 "Precision: modelin \"pozitif\" dediklerinin ne kadarı gerçekten pozitif, TP / (TP + FP). Recall: gerçek pozitiflerin ne kadarını yakalamış, TP / (TP + FN). Yanlış alarm pahalıysa (ör. spam filtresi) precision'a, kaçırmak pahalıysa (ör. hastalık taraması) recall'a bakılır. İkisini birlikte özetlemek için F1 skorunu da rapora ekleyebilirsin.")
            ])
        };

        var clock = new SeedClock(now);
        var chats = new ChatStore(Path.Combine(data, "chats"), clock);
        foreach (var (daysAgo, hour, turns) in conversations)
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

    /// <summary>Sohbet gününden önceki 7 günde ödevlere ayrılan odak süresi (Ritim'de görünenlerle aynı kayıtlar).</summary>
    private static string StudyAnswer(DateTime asked, IReadOnlyList<RhythmDay> days)
    {
        var week = days.Where(day => day.Date >= DateOnly.FromDateTime(asked.AddDays(-7)) && day.Date < DateOnly.FromDateTime(asked)).ToList();
        var homework = week.SelectMany(day => day.Sessions.Where(session => session.Task is DataScience or Law).Select(session => (day.Date, Session: session))).ToList();
        if (homework.Count == 0)
        {
            return "Son 7 günde ödevler için kayıtlı bir odak oturumun yok.";
        }

        string Spoken(double minutes) => ScreenTimeLog.Spoken((int)(minutes * 60));
        double Of(string task) => homework.Where(item => item.Session.Task == task).Sum(item => item.Session.Minutes);
        var parts = new[] { ("veri bilimi", Of(DataScience)), ("bilişim hukuku", Of(Law)) }.Where(part => part.Item2 > 0)
            .Select(part => $"{part.Item1} {Spoken(part.Item2)}");
        var best = homework.GroupBy(item => item.Date).MaxBy(group => group.Sum(item => item.Session.Minutes))!;
        return $"Son 7 günde ödevlere {homework.Count} odak oturumunda {Spoken(homework.Sum(item => item.Session.Minutes))} ayırmışsın: {string.Join(", ", parts)}. "
            + $"En çok {best.Key.ToString("dddd", Turkish).ToLower(Turkish)} günü çalışmışsın ({Spoken(best.Sum(item => item.Session.Minutes))}).";
    }

    private static string CoffeeAnswer(DateTime asked, IReadOnlyList<(DateTime At, decimal Amount)> coffee)
    {
        var week = coffee.Where(item => item.At >= asked.AddDays(-7) && item.At < asked).ToList();
        var total = week.Sum(item => item.Amount);
        return $"Son 7 günde {week.Count} kez kahve almışsın, toplam {ExpenseBook.Money(total)}. "
            + $"Bu gidişle ayda {ExpenseBook.Money(Math.Round(total * 30 / 7 / 10) * 10)} civarı ediyor.";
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
        (string Text, int Created, int? Done, DateOnly? Due, bool Important)[] items =
        [
            ("Q4 satış panosunu Power BI'da güncelle", 20, 17, null, false),
            ("ödeme modülü için BRD taslağı", 18, 13, null, true),
            ("klinik sitesi: ana sayfa tasarımı", 15, 11, null, false),
            ("UAT senaryolarını test ekibiyle paylaş", 10, 6, null, true),
            ("veri bilimi: veri setini temizle", 9, 5, null, false),
            ("sprint review sunumu", 6, 3, null, false),
            ("kliniğe revize tasarımı gönder", 4, 2, null, false),
            ("bilişim hukuku: kaynakları topla", 3, 1, null, false),
            ("veri bilimi ödevini teslim et", 7, null, today, true),
            ("bilişim hukuku ödevi", 10, null, LawDue(today), true),
            ("iade süreci için as-is / to-be akışını çiz", 2, null, today.AddDays(3), false),
            ("klinik sitesine randevu formunu ekle", 2, null, today.AddDays(6), false)
        ];
        foreach (var (text, created, done, due, important) in items)
        {
            var item = todos.Add(text, now.AddDays(-created).Date.AddHours(18).AddMinutes(30), due, important);
            if (done is { } finished)
            {
                todos.Complete(item.Id, now.AddDays(-finished).Date.AddHours(17).AddMinutes(created * 3));
            }
        }

        static DateTime Next(DateTime from, DayOfWeek day)
        {
            var date = from.Date.AddDays(1);
            while (date.DayOfWeek != day)
            {
                date = date.AddDays(1);
            }

            return date;
        }

        // Çalıştay iki gün sonra, hafta sonuna denk gelirse pazartesiye.
        var workshop = now.Date.AddDays(2);
        while (workshop.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
        {
            workshop = workshop.AddDays(1);
        }

        var reminders = new ReminderStore(Path.Combine(data, "reminders.json"));
        reminders.Add(Next(now, DayOfWeek.Monday).AddHours(10), "Sprint planlama", now);
        reminders.Add(workshop.AddHours(14), "Ödeme modülü gereksinim çalıştayı", now);
        reminders.Add(Next(now, DayOfWeek.Saturday).AddHours(11), "Kliniğe tasarım sunumu (online)", now);
        reminders.Add(Next(now, DayOfWeek.Friday).AddHours(11), "Haftalık raporu yöneticine gönder", now);

        var habits = new HabitBook(Path.Combine(data, "habit-book.json"));
        var start = today.AddDays(-Days);
        habits.Add("Kitap okuma", start);
        habits.Add("Spor", start, perWeek: 3);
        habits.Add("Yürüyüş", start.AddDays(10));
        for (var day = start; day <= today; day = day.AddDays(1))
        {
            var offset = today.DayNumber - day.DayNumber;
            // Kitap: dünden geriye 9 gün kesintisiz, öncesinde ara ara. Bugün boş: sunumda "Kitap okudum" denince
            // "zaten işaretliydi" yerine işaretlenip seri 10 güne çıksın.
            if (offset >= 1 && (offset <= 9 || offset % 3 != 0))
            {
                habits.Mark("Kitap okuma", day);
            }

            // Spor: salı ve perşembe iş çıkışı, cumartesi öğleden sonra.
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
        lists.Add("market", "su, yoğurt, makarna, meyve");
    }

    /// <summary>Çalışan bütçesi: hafta içi kahve ve öğle yemeği, ara sıra yemek siparişi, haftada iki market. Kahveler sohbette sayılır.</summary>
    private static List<(DateTime At, decimal Amount)> Money(string data, DateTime now, Random random)
    {
        var expenses = new ExpenseBook(Path.Combine(data, "expenses.json"));
        var coffee = new List<(DateTime At, decimal Amount)>();
        expenses.AddBill("Spotify", 99, 12);
        expenses.AddBill("Telefon faturası", 450, 5);
        expenses.AddBill("İnternet", 600, 20);
        for (var back = Days - 1; back >= 0; back--)
        {
            var day = now.Date.AddDays(-back);
            var weekend = day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
            void Spend(decimal amount, string note, DateTime at)
            {
                if (at < now)
                {
                    expenses.Add(amount, note, at);
                }
            }

            if (random.NextDouble() < (weekend ? 0.4 : 0.7))
            {
                var at = day.AddHours(weekend ? 14 : 10).AddMinutes(random.Next(0, 50));
                decimal amount = random.Next(9, 15) * 10;
                Spend(amount, "kahve", at);
                if (at < now)
                {
                    coffee.Add((at, amount));
                }
            }

            if (!weekend && random.NextDouble() < 0.8)
            {
                Spend(random.Next(22, 39) * 10, "öğle yemeği", day.AddHours(12).AddMinutes(random.Next(35, 59)));
            }

            if (random.NextDouble() < 0.3)
            {
                Spend(random.Next(30, 50) * 10, "yemek siparişi", day.AddHours(19).AddMinutes(random.Next(0, 50)));
            }

            if (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Wednesday)
            {
                Spend(random.Next(40, 110) * 10, "market", day.AddHours(day.DayOfWeek == DayOfWeek.Saturday ? 17 : 19).AddMinutes(random.Next(0, 50)));
            }

            if (day.DayOfWeek == DayOfWeek.Monday)
            {
                Spend(500, "İstanbulkart dolum", day.AddHours(8).AddMinutes(20));
            }
        }

        expenses.Add(400, "Udemy kursu", now.Date.AddDays(-16).AddHours(21));
        expenses.Add(300, "sinema", now.Date.AddDays(-8).AddHours(21));
        // Faturalar gününde ödenir: bu ayın günü geçtiyse bu ay, gelmediyse geçen ay ödenmiş. Eskiden hepsi geçen ay
        // ödenmiş görünüyordu; ayın 5'indeki telefon faturası gecikmiş, "sıradaki" ise Spotify gösteriliyordu.
        foreach (var bill in expenses.Bills)
        {
            var thisMonth = new DateTime(now.Year, now.Month, 1).AddDays(bill.Day - 1).AddHours(12);
            expenses.PayBill(bill.Name, thisMonth < now ? thisMonth : thisMonth.AddMonths(-1));
        }

        return coffee;
    }

    // ---- Notlar, günlük, otomasyonlar, kısayollar, gizlilik --------------------------------------------------------------

    private static void Writing(string data, DateTime now)
    {
        var notes = new NoteStore(Path.Combine(data, "notes.md"));
        notes.Add("Ödeme modülü BRD: kısmi iade, iade süresi ve hata kodları netleşmeli; ürün sahibine sor.", now.AddDays(-19));
        notes.Add("Klinik sitesi: hizmetler, hekimler, yorumlar, randevu formu, harita. Renkler beyaz ve açık mavi.", now.AddDays(-14));
        notes.Add("Sprint review: ürün sahibi panoya bölge filtresi istedi; bir sonraki sprinte yaz.", now.AddDays(-10).Date.AddHours(17).AddMinutes(20));
        notes.Add("Bilişim hukuku ödevi: KVKK kapsamında çerez politikası ve açık rıza, 22 Aralık teslim.", now.AddDays(-9));
        notes.Add("Veri bilimi raporu: confusion matrix, precision/recall ve F1'i ekle; kaynakçayı unutma.", now.AddDays(-1).Date.AddHours(23).AddMinutes(25));

        var journal = new JournalStore(Path.Combine(data, "journal"));
        journal.Add(now.AddDays(-10).Date.AddHours(23), "Sprint review iyi geçti, ürün sahibi Power BI panosunu çok beğendi.");
        journal.Add(now.AddDays(-5).Date.AddHours(22).AddMinutes(30), "Klinik ana sayfa tasarımını onayladı, haftaya geliştirmeye başlıyorum.");
        journal.Add(now.AddDays(-1).Date.AddHours(23).AddMinutes(40), "Veri bilimi ödevinde model %87 doğrulukta. Yarın raporu bitirip teslim edeceğim.");
    }

    private static void Automations(string data, DateTime now)
    {
        var book = new AutomationBook(Path.Combine(data, "automations.json"));
        (string Sentence, int Created, int[] Fired)[] rules =
        [
            ("Spotify açılınca sesi 30 yap", 18, [17, 15, 14, 11, 9, 7, 6, 4, 3, 1, 0]),
            ("her sabah 9'da günün özetini oku", 16, [15, 14, 13, 12, 11, 10, 9, 8, 7, 6, 5, 4, 3, 2, 1, 0]),
            ("Teams kapanınca odak modunu aç", 12, [10, 8, 5, 2]),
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
            (3, 22, DataFlow.Outbound, "Bilgi", "Vikipedi'de arandı: \"Kişisel Verileri Koruma Kanunu\""),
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
            ("toplantıdan önce yarım saatlik bir odak başlat", "ritim",
            [
                "Toplantıdan önce otuz dakika odaklanmak istiyorum, başlat.", "Yarım saatlik bir odak oturumu aç.", "Otuz dakikalık odak süresi başlat.",
                "Toplantı öncesi yarım saat çalışma modu aç.", "Bana yarım saatlik odak zamanı başlat.", "Otuz dakika boyunca odak modunu aç.",
                "Yarım saat odaklanacağım, süreyi başlat.", "Toplantıya hazırlanmak için 30 dakikalık odak başlat."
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
