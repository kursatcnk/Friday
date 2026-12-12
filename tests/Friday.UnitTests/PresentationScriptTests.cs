using System.Text.RegularExpressions;
using Friday.Core;
using Friday.Infrastructure;

namespace Friday.UnitTests;

/// <summary>
/// Sunum provası: sunum klasörü Friday'in kurduğu gibi kurulur (dört haftalık geçmiş, ardından sunum örnekleri Friday'in
/// kendi komutlarıyla), sunumda sorulacak sorular sırayla sorulur. Her soru dil modeline gitmeden doğru araca gitmeli ve
/// boş, "kullanılamıyor", çift noktalı ya da birinci şahısla okunan bir cevap vermemeli. Bir değişiklik sunum sorularından
/// birini bozarsa bu test kırılır.
/// </summary>
public sealed partial class PresentationScriptTests : IDisposable
{
    private readonly TempDirectory _temp = new();
    private readonly HttpClient _http = new();
    private readonly Xunit.Abstractions.ITestOutputHelper _output;
    private AssistantTools _tools = null!;

    public PresentationScriptTests(Xunit.Abstractions.ITestOutputHelper output) => _output = output;

    /// <summary>Sunum klasörü <paramref name="seeded"/> günü kurulmuş gibi (sunum günü "--sunum-yenile" unutulduysa daha eski).</summary>
    private void Build(DateTime seeded)
    {
        var data = _temp.Path;
        Directory.CreateDirectory(data);
        Assert.True(PresentationHistory.Seed(data, Path.Combine(AppContext.BaseDirectory, "Models"), seeded));
        var paths = new FridayPaths(data);
        _tools = new AssistantTools(_http, new OllamaChatClient(_http, new OllamaServer(paths, _http)),
            new MemoryStore(Path.Combine(data, "memory.json")), new PrivacyLedger(data), new ChatStore(Path.Combine(data, "chats")),
            new ReminderStore(Path.Combine(data, "reminders.json")), new NoteStore(Path.Combine(data, "notes.md")))
        {
            Todos = new TodoStore(Path.Combine(data, "todos.json")),
            HabitBook = new HabitBook(Path.Combine(data, "habit-book.json")),
            Expenses = new ExpenseBook(Path.Combine(data, "expenses.json")),
            Lists = new ListStore(Path.Combine(data, "lists.json")),
            SaveFolder = Path.Combine(data, "Kaydedilenler")
        };
    }

    public void Dispose()
    {
        _tools?.Dispose();
        _http.Dispose();
        _temp.Dispose();
    }

    /// <summary>Sunumda güvenle sorulabilecek sorular ve gitmeleri gereken araç (sırası sunumdaki gibi).</summary>
    public static TheoryData<string, string> Script => new()
    {
        { "Bugün neler var?", "takvim" },
        { "Yarın neler var?", "takvim" },
        { "Pazartesi neler var?", "takvim" },
        { "Bu hafta neler var?", "takvim" },
        { "Haftam nasıl geçti?", "haftalik_ozet" },
        { "Yapılacaklarım neler?", "yapilacak" },
        { "Ödevlerim neler?", "yapilacak" },
        { "Bilişim hukuku ödevi ne zaman?", "is_ne_zaman" },
        { "Bilişim hukuku ödevine kaç gün kaldı?", "gun_sayaci" },
        { "Bugün ne yapacağım?", "ne_yapayim" },
        { "Şimdi ne yapayım?", "ne_yapayim" },
        { "Hatırlatmalarımı göster.", "hatirlatici" },
        { "Yarın saat 10'da sprint planlamayı hatırlat.", "hatirlatici" },
        { "Yapılacaklara ekle: sunum slaytlarını gözden geçir", "yapilacak" },
        { "Kahveye 120 lira harcadım.", "harcama" },
        { "Bu ay ne kadar harcadım?", "harcama" },
        { "Bu ay dışarıda yemeğe ne kadar harcadım?", "harcama" },
        { "Hangi faturalarım ödenmedi?", "sabit_gider" },
        { "Sıradaki fatura ne?", "sabit_gider" },
        { "Laktoz toleransım düşük, aklında olsun.", "hatirla" },
        { "Kitap okudum.", "aliskanlik" },
        { "Alışkanlıklarım nasıl gidiyor?", "aliskanlik" },
        { "Not al: sunum sonrası geri bildirimleri topla", "not" },
        { "Notlarımı oku.", "not" },
        { "Kronometreyi başlat.", "kronometre" },
        { "Kronometre kaç dakika oldu?", "kronometre" },
        { "Kronometreyi durdur.", "kronometre" },
        { "5 dakikalık zamanlayıcı kur.", "zamanlayici" },
        { "Market listeme süt ekle.", "liste" },
        { "Market listemde ne var?", "liste" },
    };

    private static readonly string[] Broken = ["kullanılamıyor", "kapalı;", "Bunu şu an yapamadım", "..", ".;", "{", "}", "Kullanıcı"];

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(6)]
    public async Task EveryScriptedQuestionIsAnsweredWithoutTheModel(int seededDaysAgo)
    {
        Build(DateTime.Now.AddDays(-seededDaysAgo));
        foreach (var sentence in PresentationSeed.Sentences)
        {
            await _tools.RunQuickAsync(QuickIntents.Match(sentence)!, CancellationToken.None);
        }

        var problems = new List<string>();
        foreach (var row in Script)
        {
            var sentence = (string)row[0];
            var tool = (string)row[1];
            var command = QuickIntents.Match(sentence);
            if (command?.Tool != tool)
            {
                problems.Add($"{sentence} → {command?.Tool ?? "model"} (beklenen {tool})");
                continue;
            }

            var reply = await _tools.RunQuickAsync(command, CancellationToken.None);
            var text = reply?.Text ?? "";
            _output.WriteLine($"» {sentence}{Environment.NewLine}  {text}");
            if (text.Trim().Length == 0)
            {
                problems.Add($"{sentence} → boş cevap (modele düşer)");
            }
            else if (Broken.FirstOrDefault(word => text.Contains(word, StringComparison.Ordinal)) is { } bad)
            {
                problems.Add($"{sentence} → \"{bad}\": {text}");
            }
            else if (tool is "takvim" or "ne_yapayim" && FirstPerson().Match(text) is { Success: true } said)
            {
                problems.Add($"{sentence} → birinci şahıs \"{said.Value}\": {text}");
            }
        }

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    /// <summary>Whisper'ın sunum sorularını gerçekte yazdığı biçimler de aynı araca gitmeli (7 Aralık kayıtları ve ses provası).</summary>
    [Theory]
    [InlineData("Masa üstündeki ödev pdf'ini açar mısın?", "dosya_bul")]
    [InlineData("Masal üstündeki ödev PDF'den açar mısın?", "dosya_bul")]
    [InlineData("Masa üstünde bulunan ödev pdf'ini açar mısın?", "dosya_bul")]
    [InlineData("Masaüstündeki ödev PDF'ini açar mısın?", "dosya_bul")]
    public void HeardVariantsKeepTheirTool(string heard, string tool) => Assert.Equal(tool, QuickIntents.Match(heard)?.Tool);

    [GeneratedRegex(@"\b\p{L}+(?:ıyorum|iyorum|uyorum|üyorum|yorum)\b")]
    private static partial Regex FirstPerson();
}

/// <summary>Ses provasında Whisper'ın sunum sorularını yazdığı hatalı biçimler onarılınca doğru araca gider.</summary>
public sealed class HearingRepairTests
{
    private static QuickCommand? Understood(string heard) => HearingRepair.Understand(heard, sentence => QuickIntents.Match(sentence)).Command;

    [Theory]
    [InlineData("Hedevlerim neler?", "yapilacak")]
    [InlineData("Devlerim neler?", "yapilacak")]
    [InlineData("Ödevleri mi neler?", "yapilacak")]
    [InlineData("Yapılacaklara ekle. Veri bilimi raporuna kaynakça ekle.", "yapilacak")]
    [InlineData("İade akışı işini tamamladı.", "yapilacak")]
    [InlineData("Kılışkanlıklarım nasıl gidiyor?", "aliskanlik")]
    [InlineData("Kırşatcanlıklarım nasıl gidiyor?", "aliskanlik")]
    [InlineData("Kitap okudu.", "aliskanlik")]
    [InlineData("Toplarımı oku.", "not")]
    [InlineData("Notlarımı okur.", "not")]
    [InlineData("Dev klasürünü aç.", "klasor_ac")]
    [InlineData("Öde, plasörünü aç.", "klasor_ac")]
    [InlineData("Kavan nasıl?", "hava_durumu")]
    [InlineData("Ava nasıl?", "hava_durumu")]
    [InlineData("Havanası", "hava_durumu")]
    [InlineData("Ve denmemiş faturalarım var mı?", "sabit_gider")]
    [InlineData("Edenmemiş faturalarım var mı?", "sabit_gider")]
    [InlineData("Hangi faturalarımı denmedi?", "sabit_gider")]
    [InlineData("Sırıdaki Faturane.", "sabit_gider")]
    [InlineData("Koronometre kaç saniye oldu?", "kronometre")]
    [InlineData("Kronomete kaç saniye oldu?", "kronometre")]
    [InlineData("Konum eteyi durdur.", "kronometre")]
    [InlineData("Haftan nasıl geçti?", "haftalik_ozet")]
    [InlineData("Bu ay ne kadar harcadın?", "harcama")]
    [InlineData("Bu ay ne kadar harcadır?", "harcama")]
    [InlineData("Bu ay dışarıda yemeği ne kadar harcadım.", "harcama")]
    [InlineData("Bu ay dışarıda yemeği ne kadar harcadı?", "harcama")]
    [InlineData("Beş dakikalık zamanlayıcı kuru.", "zamanlayici")]
    [InlineData("5 Dakikalık Samanlayıcı Kuş", "zamanlayici")]
    [InlineData("5 dakikalık samanlayıcı kus.", "zamanlayici")]
    [InlineData("25 dakika odakla.", "ritim")]
    [InlineData("Sprint planlamayı yarın onda hatırlatın.", "hatirlatici")]
    [InlineData("Spring planlamayı yarın onda hatırlardı.", "hatirlatici")]
    [InlineData("Yarın saat 10'da Spring planlamayı hatırla.", "hatirlatici")]
    [InlineData("Market listeme süt ekli.", "liste")]
    [InlineData("Marketlist'den de ne var?", "liste")]
    [InlineData("Masal üstündeki ödev PDF'den açar mısın?", "dosya_bul")]
    // İkinci ses provası (onarım bunlara bakılmadan yazıldıktan sonra genişletildi).
    [InlineData("Darın neler var?", "takvim")]
    [InlineData("Aftan nasıl geçti?", "haftalik_ozet")]
    [InlineData("Devlerin neler?", "yapilacak")]
    [InlineData("Vay ne kadar harcadım.", "harcama")]
    [InlineData("Kahveye 120 lira harcadın.", "harcama")]
    [InlineData("Alışkanlıkları nasıl gidiyor?", "aliskanlik")]
    [InlineData("Dotlarımı oku.", "not")]
    [InlineData("Not al. Sunum sonrası geri bildirimleri topla.", "not")]
    [InlineData("Kronometriyi başlat.", "kronometre")]
    [InlineData("Tonometreyi durdur.", "kronometre")]
    [InlineData("Södenmemiş faturalarım var mı?", "sabit_gider")]
    [InlineData("Hangi faturaların ödenmedi?", "sabit_gider")]
    [InlineData("sıradaki faturanı", "sabit_gider")]
    [InlineData("Ödev plasörünü aç.", "klasor_ac")]
    [InlineData("Bilişim hukuku ödevine zaman.", "is_ne_zaman")]
    [InlineData("Yarın saat 10'da Spring planlamayı hatırlar.", "hatirlatici")]
    [InlineData("Asa üstündeki ödev PDF'ini açın.", "dosya_bul")]
    [InlineData("sesi 30 yapı.", "medya")]
    // Üçüncü ses provası.
    [InlineData("Alışkanlıkların nasıl gidiyor?", "aliskanlik")]
    [InlineData("Ova nasıl?", "hava_durumu")]
    [InlineData("Bedenmemiş faturalarım var mı?", "sabit_gider")]
    [InlineData("Pronometre kaç saniye oldu?", "kronometre")]
    [InlineData("Konumete kaç dakika oldu?", "kronometre")]
    [InlineData("Konometreyi durdur.", "kronometre")]
    [InlineData("Devleri neler?", "yapilacak")]
    [InlineData("Hangi faturaları mı denmedi?", "sabit_gider")]
    [InlineData("25 dakika odaklanır.", "ritim")]
    [InlineData("25 Dakika Odaklar", "ritim")]
    [InlineData("Masa üstündeki ödevi ağaç.", "uygulama_ac")]
    [InlineData("Yapılacakları ekle, veri bilimi raporuna kaynakça ekle.", "yapilacak")]
    [InlineData("Beş dakikalık zamanlayıcı kut.", "zamanlayici")]
    [InlineData("Bu hafta kaç kere kahve aldı.", "aliskanlik")]
    // Gürültüde "yarın saat onda" → "yarım saat onda": 30 dakikalık zamanlayıcı kurulurdu.
    [InlineData("Yarım saat onda spin planlamayı hatırlat.", "hatirlatici")]
    [InlineData("Yarım saat 10'da sprint planlamayı hatırlat.", "hatirlatici")]
    [InlineData("yarım saat 14:30 toplantıyı hatırlat", "hatirlatici")]
    // Dördüncü ses provasında onarımla da kaçanlar.
    [InlineData("Sığadaki fatura ne?", "sabit_gider")]
    [InlineData("Sıradaki faturan ne?", "sabit_gider")]
    [InlineData("Potal, sunum sonrası geri bildirimleri topla.", "not")]
    [InlineData("Hotal, sunum sonrası geri bildirimleri topla.", "not")]
    [InlineData("Dırım neler var?", "takvim")]
    [InlineData("Yapılacakları neler?", "yapilacak")]
    [InlineData("Ödeyebilirim neler?", "yapilacak")]
    [InlineData("Bilişim Hukuku Ödevi Ne Zamanı?", "is_ne_zaman")]
    [InlineData("Kronometreyi durduk.", "kronometre")]
    [InlineData("Tesi 30'u yap.", "medya")]
    [InlineData("Power, nasıl?", "hava_durumu")]
    [InlineData("Ödev, Plasörün Ağaç.", "klasor_ac")]
    [InlineData("Market listinde ne var?", "liste")]
    // Beşinci ses provası.
    [InlineData("Fıday, Bugün Neler Var?", "takvim")]
    [InlineData("Fliday, Bugün neler var?", "takvim")]
    [InlineData("Sesi 30 yaptı.", "medya")]
    [InlineData("Hangi faturaların ödenmediği?", "sabit_gider")]
    [InlineData("Kaptan nasıl geçti?", "haftalik_ozet")]
    [InlineData("Avanasıl.", "hava_durumu")]
    [InlineData("Hava nası", "hava_durumu")]
    [InlineData("Kronometreyi buldu.", "kronometre")]
    [InlineData("Kronometreyi gördü.", "kronometre")]
    [InlineData("Not A. Sunum sonrası geri bildirimleri topla.", "not")]
    [InlineData("Kitap okudun.", "aliskanlik")]
    [InlineData("Market listende ne var?", "liste")]
    [InlineData("Spotify Watch", "uygulama_ac")]
    [InlineData("Spotify Arch.", "uygulama_ac")]
    [InlineData("Ödevlerimi ver.", "yapilacak")]
    [InlineData("Laktoz toleransın düşük, aklında olsun.", "hatirla")]
    [InlineData("Laktoz toleransın düşük, aklımda olsun.", "hatirla")]
    [InlineData("Yarım saat 10'da sıkın planlamayı hatırlardı.", "hatirlatici")]
    public void MisheardQuestionsReachTheirTool(string heard, string tool) => Assert.Equal(tool, Understood(heard)?.Tool);

    [Theory]
    [InlineData("Bana bir fıkra anlat.")]
    [InlineData("Precision ve recall arasındaki fark ne?")]
    [InlineData("Bunu hatırla.")]
    [InlineData("Baba nasıl?")]
    [InlineData("Termometre kaç derece gösteriyor?")]
    [InlineData("Annem aradı.")]
    [InlineData("Sprint review için üç maddelik gündem yaz.")]
    [InlineData("Power BI'da tablo nasıl birleştirilir?")]
    [InlineData("Ne zamanı geldi sence?")]
    [InlineData("Seni kim yaptı?")]
    [InlineData("Seni kim geliştirdi?")]
    [InlineData("Sen dün ne okudun?")]
    [InlineData("Yarım saat 10'da ne vardı?")]
    public void ModelQuestionsAreLeftAlone(string sentence) => Assert.Null(Understood(sentence));

    /// <summary>Gerçek "yarım saat" istekleri yarına çevrilmez.</summary>
    [Theory]
    [InlineData("Yarım saat sonra çamaşırı hatırlat.")]
    [InlineData("Yarım saatlik zamanlayıcı kur.")]
    [InlineData("Yarım saat odaklan.")]
    public void RealHalfHoursAreNotRewritten(string sentence)
    {
        var (command, repaired) = HearingRepair.Understand(sentence, text => QuickIntents.Match(text));
        Assert.Null(repaired);
        Assert.Equal(QuickIntents.Match(sentence)?.Tool, command?.Tool);
    }

    [Fact]
    public void CorrectlyHeardSentencesAreNeverRewritten()
    {
        Assert.Equal("takvim", Understood("Bugün neler var?")?.Tool);
        Assert.Equal("haftalik_ozet", Understood("Haftam nasıl geçti?")?.Tool);
    }
}

/// <summary>Sunumda sorulacak kimlik soruları ve kapanış sözleri.</summary>
public sealed class PresentationManners
{
    private static readonly FridaySettings Settings = new() { UserName = "Kürşatcan" };

    [Theory]
    [InlineData("Seni kim yaptı?")]
    [InlineData("Seni kim geliştirdi?")]
    [InlineData("Yaratıcın kim?")]
    public void CreatorIsTheUserNotGoogle(string question) => Assert.Contains("\"Beni Kürşatcan geliştirdi.\"", SystemPrompt.SelfContext(question, Settings));

    [Theory]
    [InlineData("Herkese merhaba de.")]
    [InlineData("Seyircilere selam ver.")]
    [InlineData("Jüriye merhaba de.")]
    public void GreetingTheRoomBringsTheIntroduction(string question) => Assert.Contains("merhaba demen istenirse", SystemPrompt.SelfContext(question, Settings));

    [Fact]
    public void UnrelatedQuestionsGetNoSelfContext() => Assert.Equal("", SystemPrompt.SelfContext("Yarın hava nasıl?", Settings));

    [Fact]
    public void WithoutANameTheOwnerIsStillTheCreator() => Assert.Contains("\"Beni sen geliştirdin.\"", SystemPrompt.SelfContext("Seni kim yaptı?", new FridaySettings()));

    [Theory]
    [InlineData("Görüşürüz Friday", "Görüşürüz.")]
    [InlineData("tamam teşekkürler görüşürüz", "Görüşürüz.")]
    [InlineData("Hoşça kal", "Hoşça kal.")]
    [InlineData("iyi geceler friday", "İyi geceler.")]
    [InlineData("Teşekkür ederim yeterli", "Rica ederim.")]
    [InlineData("tamam sağ ol bu kadar", "Rica ederim.")]
    [InlineData("Sus", "Tamam.")]
    [InlineData("şimdilik bu kadar", "Tamam.")]
    public void ClosingRepliesMatchWhatWasSaid(string said, string first)
    {
        Assert.NotNull(QuickIntents.Match(said) is { Tool: "kapanis" } ? said : null);
        Assert.Equal(first, QuickIntents.ClosingReplies(said)[0]);
    }
}

/// <summary>"Hazırlık listesi çıkar": maddeleri model yazar; kayıtlı listelere ekleme liste aracında kalır.</summary>
public sealed class DraftListNoteTests
{
    [Theory]
    [InlineData("Ödeme modülü çalıştayı için hazırlık listesi çıkar.")]
    [InlineData("Sunum için bir kontrol listesi hazırla.")]
    [InlineData("Yarınki toplantı için yapılacaklar listesi çıkar.")]
    [InlineData("Yarınki toplantı için 3 maddelik bir liste çıkarır mısın?")]
    [InlineData("Bilişim hukuku ödevi için bir okuma listesi önerir misin?")]
    public void DraftRequestsGetTheNote(string asked) => Assert.Contains("maddeleri sen yazacaksın", AgentPlan.DraftNote(asked));

    [Theory]
    [InlineData("Market listeme süt ve ekmek ekle.")]
    [InlineData("Market listesi oluştur.")]
    [InlineData("Alışveriş listesi hazırla: süt, yumurta.")]
    [InlineData("Listemde ne var?")]
    [InlineData("Yapılacaklarımı listele.")]
    [InlineData("Sprint review için üç maddelik gündem yaz.")]
    [InlineData("Bu listeyi kaydet.")]
    public void SavedListsAndOtherRequestsDoNot(string asked) => Assert.Equal("", AgentPlan.DraftNote(asked));
}

/// <summary>Hızlı yolu kaçan dosya, masaüstü ve ekran işleri düşünme açık başlar (düşünmeden model gizlice düşünüp susuyordu).</summary>
public sealed class FileRequestThinkingTests
{
    [Theory]
    [InlineData("Masa üstündeki ödev pdf'ini açar mısın?")]
    [InlineData("Masal üstündeki ödev PDF'den açar mısın?")]
    [InlineData("İndirilenlerdeki faturayı bul")]
    [InlineData("Ekrandaki hatayı açıkla")]
    [InlineData("Ödev klasörünü aç")]
    public void FileAndScreenRequestsThink(string sentence) => Assert.True(AgentPlan.ActsOnFilesOrScreen(sentence));

    [Theory]
    [InlineData("Bana bir fıkra anlat")]
    [InlineData("Bugün hava nasıl")]
    [InlineData("Yarın neler var")]
    [InlineData("Sprint review için üç maddelik gündem yaz")]
    public void OtherRequestsDoNot(string sentence) => Assert.False(AgentPlan.ActsOnFilesOrScreen(sentence));
}

/// <summary>Sunum örnekleri başka bir gün kurulduysa açılışta yenilenir; aynı gün kurulduysa ya da işaret bozuksa dokunulmaz.</summary>
public sealed class PresentationStaleTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public PresentationStaleTests() => Directory.CreateDirectory(_temp.Path);

    public void Dispose() => _temp.Dispose();

    private void Mark(string text) => File.WriteAllText(Path.Combine(_temp.Path, PresentationHistory.Marker), text);

    [Fact]
    public void SeededYesterdayIsStale()
    {
        Mark(new DateTime(2026, 12, 11, 22, 30, 0).ToString("O", System.Globalization.CultureInfo.InvariantCulture));
        Assert.True(PresentationHistory.IsStale(_temp.Path, new DateTime(2026, 12, 12, 9, 0, 0)));
    }

    [Fact]
    public void SeededTodayIsNotStale()
    {
        Mark(new DateTime(2026, 12, 12, 0, 5, 0).ToString("O", System.Globalization.CultureInfo.InvariantCulture));
        Assert.False(PresentationHistory.IsStale(_temp.Path, new DateTime(2026, 12, 12, 23, 50, 0)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("bozuk")]
    public void MissingOrBrokenMarkerIsNotStale(string? text)
    {
        if (text is not null)
        {
            Mark(text);
        }

        Assert.False(PresentationHistory.IsStale(_temp.Path, new DateTime(2026, 12, 12, 9, 0, 0)));
    }

    [Fact]
    public void SeedWritesAMarkerThatReadsBack()
    {
        var seeded = new DateTime(2026, 12, 10, 14, 0, 0);
        Assert.True(PresentationHistory.Seed(_temp.Path, Path.Combine(AppContext.BaseDirectory, "Models"), seeded));
        Assert.False(PresentationHistory.IsStale(_temp.Path, seeded.AddHours(3)));
        Assert.True(PresentationHistory.IsStale(_temp.Path, seeded.AddDays(1)));
    }
}

/// <summary>"Araçsız iddia" yinelemesi yalnızca zor işlerde düşünerek yapılır.</summary>
public sealed class ClaimRetryThinkingTests
{
    [Theory]
    [InlineData("Ödeme modülü çalıştayı için hazırlık listesi çıkar.", "Ödeme modülü çalıştayına hazırlık için şu maddeleri listeye ekledim:", false)]
    [InlineData("Ödeme modülü çalıştayı için hazırlık listesi çıkar.", "Ödeme modülü çalıştayına hazırlık için şu maddeleri ekliyorum: sunum taslağı", false)]
    [InlineData("Not al: süt bitti", "Notunu aldım.", false)]
    [InlineData("Masaüstündeki ödev pdf'ini aç", "Dosyayı açtım.", true)]
    [InlineData("Ekrandaki pencereyi küçült", "Tamamdır, hallettim.", true)]
    public void OnlyHardClaimsThink(string asked, string said, bool thinks) =>
        Assert.Equal(thinks, AgentPlan.RetryNeedsThought(AgentPlan.ClaimedTools(said), asked));
}

/// <summary>"… aklında olsun" hızlı yoldan hafızaya yazılır; söyleniş kullanıcının harfleriyle kalır.</summary>
public sealed class QuickRememberTests : IDisposable
{
    private readonly TempDirectory _temp = new();
    private readonly HttpClient _http = new();
    private readonly MemoryStore _memory;
    private readonly AssistantTools _tools;

    public QuickRememberTests()
    {
        Directory.CreateDirectory(_temp.Path);
        _memory = new MemoryStore(Path.Combine(_temp.Path, "memory.json"));
        _tools = new AssistantTools(_http, new OllamaChatClient(_http, new OllamaServer(new FridayPaths(_temp.Path), _http)), _memory,
            new PrivacyLedger(_temp.Path), new ChatStore(Path.Combine(_temp.Path, "chats")), new ReminderStore(Path.Combine(_temp.Path, "reminders.json")),
            new NoteStore(Path.Combine(_temp.Path, "notes.md")));
    }

    public void Dispose()
    {
        _tools.Dispose();
        _http.Dispose();
        _temp.Dispose();
    }

    private async Task<string?> Say(string sentence)
    {
        _tools.LastUserText = sentence;
        return (await _tools.RunQuickAsync(QuickIntents.Match(sentence)!, CancellationToken.None))?.Text;
    }

    [Fact]
    public async Task SavesWithTheUsersLetters()
    {
        Assert.Equal("Tamam, aklımda tutacağım.", await Say("Laktoz toleransım düşük, aklında olsun."));
        Assert.Equal("Ela'nın yeni öğretmeninin adı Selin Hanım.", await Say("Ela'nın yeni öğretmeninin adı Selin Hanım, bunu aklında tut") is not null
            ? _memory.Items[^1].Text : null);
        Assert.Contains(_memory.Items, item => item.Text == "Laktoz toleransım düşük.");
    }

    [Fact]
    public async Task AnUpdateSaysWhatItReplaced()
    {
        await Say("annemin doğum günü 12 mart, aklında olsun");
        var reply = await Say("annemin doğum günü 14 mart, aklında olsun");
        Assert.StartsWith("Tamam, güncelledim.", reply);
        Assert.Contains("12 mart", reply);
        Assert.DoesNotContain("Kullanıcı", reply);
    }
}
