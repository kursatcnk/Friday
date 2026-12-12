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
    private readonly AssistantTools _tools;

    public PresentationScriptTests()
    {
        var data = _temp.Path;
        Directory.CreateDirectory(data);
        Assert.True(PresentationHistory.Seed(data, Path.Combine(AppContext.BaseDirectory, "Models"), DateTime.Now));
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
        _tools.Dispose();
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

    [Fact]
    public async Task EveryScriptedQuestionIsAnsweredWithoutTheModel()
    {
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
    public void MisheardQuestionsReachTheirTool(string heard, string tool) => Assert.Equal(tool, Understood(heard)?.Tool);

    [Theory]
    [InlineData("Bana bir fıkra anlat.")]
    [InlineData("Precision ve recall arasındaki fark ne?")]
    [InlineData("Bunu hatırla.")]
    [InlineData("Baba nasıl?")]
    [InlineData("Termometre kaç derece gösteriyor?")]
    [InlineData("Annem aradı.")]
    [InlineData("Sprint review için üç maddelik gündem yaz.")]
    public void ModelQuestionsAreLeftAlone(string sentence) => Assert.Null(Understood(sentence));

    [Fact]
    public void CorrectlyHeardSentencesAreNeverRewritten()
    {
        Assert.Equal("takvim", Understood("Bugün neler var?")?.Tool);
        Assert.Equal("haftalik_ozet", Understood("Haftam nasıl geçti?")?.Tool);
    }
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
