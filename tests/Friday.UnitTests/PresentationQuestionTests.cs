using Friday.Core;
using Friday.Infrastructure;

namespace Friday.UnitTests;

/// <summary>
/// Sunumda sorulan sorular dil modeline gitmeden cevaplanır: ödevler, bir işin son günü, kronometre, hatırlatmalar,
/// bugünkü plan. Model sırada beklerken ya da yüklenirken "aklımı topluyorum" denmesin diye.
/// </summary>
public sealed class PresentationQuestionTests : IDisposable
{
    private readonly TempDirectory _temp = new();
    private readonly HttpClient _http = new();
    private readonly AssistantTools _tools;
    private readonly ReminderStore _reminders;

    public PresentationQuestionTests()
    {
        var paths = new FridayPaths(_temp.Path);
        _reminders = new ReminderStore(Path.Combine(_temp.Path, "reminders.json"));
        _tools = new AssistantTools(_http, new OllamaChatClient(_http, new OllamaServer(paths, _http)),
            new MemoryStore(Path.Combine(_temp.Path, "memory.json")), new PrivacyLedger(_temp.Path), new ChatStore(Path.Combine(_temp.Path, "chats")),
            _reminders, new NoteStore(Path.Combine(_temp.Path, "notes.md")))
        {
            Todos = new TodoStore(Path.Combine(_temp.Path, "todos.json"))
        };
    }

    public void Dispose()
    {
        _http.Dispose();
        _temp.Dispose();
    }

    [Theory]
    [InlineData("Ödevlerim neler?")]
    [InlineData("Bugün hangi ödevlerim var?")]
    [InlineData("Teslim edilecek ödevlerim var mı?")]
    public void HomeworkQuestionsListOnlyHomework(string sentence)
    {
        var command = QuickIntents.Match(sentence);
        Assert.Equal("yapilacak", command?.Tool);
        Assert.Equal("listele", command!.Arguments["islem"]);
        Assert.Equal("ödev", command.Arguments["metin"], ignoreCase: true);
    }

    [Theory]
    [InlineData("Bilişim hukuku ödevi ne zaman?", "Bilişim hukuku ödevi")]
    [InlineData("Bilişim hukuku ödevinin son günü ne zaman?", "Bilişim hukuku ödevinin")]
    [InlineData("Bayram ne zaman?", "Bayram")]
    public void WhenQuestionsAskTheListFirst(string sentence, string subject)
    {
        var command = QuickIntents.Match(sentence);
        Assert.Equal("is_ne_zaman", command?.Tool);
        Assert.True(command!.Tentative);
        Assert.Equal(subject, command.Arguments["metin"]);
    }

    [Theory]
    [InlineData("Kronometre kaç dakika oldu?")]
    [InlineData("Kronometre ne kadar oldu?")]
    [InlineData("Kronometre ne durumda?")]
    public void StopwatchStatusIsQuick(string sentence)
    {
        var command = QuickIntents.Match(sentence);
        Assert.Equal("kronometre", command?.Tool);
        Assert.Equal("durum", command!.Arguments["islem"]);
    }

    [Theory]
    [InlineData("Hatırlatmalarımı göster.")]
    [InlineData("Hatırlatmalarımı oku.")]
    public void ReminderListIsQuick(string sentence)
    {
        var command = QuickIntents.Match(sentence);
        Assert.Equal("hatirlatici", command?.Tool);
        Assert.Equal("listele", command!.Arguments["islem"]);
    }

    [Theory]
    [InlineData("Bugün ne yapacağım?")]
    [InlineData("Bugün neler yapacağım?")]
    public void TodaysPlanIsQuick(string sentence) => Assert.Equal("ne_yapayim", QuickIntents.Match(sentence)?.Tool);

    [Fact]
    public async Task ListsOnlyTheHomework()
    {
        var now = DateTime.Now;
        _tools.Todos!.Add("Bilişim hukuku ödevi", now.AddDays(-3), DateOnly.FromDateTime(now).AddDays(15), important: true);
        _tools.Todos.Add("Klinik sitesine randevu formunu ekle", now.AddDays(-2));

        var reply = await _tools.RunQuickAsync(QuickIntents.Match("Ödevlerim neler?")!, CancellationToken.None);

        Assert.Contains("Bilişim hukuku ödevi", reply!.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("Klinik", reply.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SaysWhenThereIsNoHomework()
    {
        _tools.Todos!.Add("Klinik sitesine randevu formunu ekle", DateTime.Now.AddDays(-2));

        var reply = await _tools.RunQuickAsync(QuickIntents.Match("Ödevlerim neler?")!, CancellationToken.None);

        Assert.Contains("geçen açık bir iş yok", reply!.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GivesTheDueDayOfATask()
    {
        var now = DateTime.Now;
        _tools.Todos!.Add("Bilişim hukuku ödevi", now.AddDays(-3), DateOnly.FromDateTime(now).AddDays(15), important: true);

        var reply = await _tools.RunQuickAsync(QuickIntents.Match("Bilişim hukuku ödevi ne zaman?")!, CancellationToken.None);

        var due = DateOnly.FromDateTime(now).AddDays(15).ToDateTime(TimeOnly.MinValue).ToString("d MMMM", System.Globalization.CultureInfo.GetCultureInfo("tr-TR"));
        Assert.StartsWith("\"Bilişim hukuku ödevi\" için son gün " + due, reply!.Text, StringComparison.Ordinal);
        Assert.EndsWith("15 gün var.", reply.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GivesTheTimeOfAReminderWhenNoTaskMatches()
    {
        _reminders.Add(DateTime.Now.AddDays(2).Date.AddHours(11), "Kliniğe tasarım sunumu", DateTime.Now);

        var reply = await _tools.RunQuickAsync(QuickIntents.Match("Kliniğe tasarım sunumu ne zaman?")!, CancellationToken.None);

        Assert.StartsWith("Kliniğe tasarım sunumu: ", reply!.Text, StringComparison.Ordinal);
        Assert.Contains("11:00", reply.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task UnknownSubjectsGoToTheModel()
    {
        _tools.Todos!.Add("Bilişim hukuku ödevi", DateTime.Now.AddDays(-3), DateOnly.FromDateTime(DateTime.Now).AddDays(15));

        Assert.Null(await _tools.RunQuickAsync(QuickIntents.Match("Bayram ne zaman?")!, CancellationToken.None));
        Assert.Null(await _tools.RunQuickAsync(QuickIntents.Match("Veri bilimi ödevi ne zaman?")!, CancellationToken.None));
    }
}

/// <summary>Kullanıcı konuşunca arka plandaki bakım işleri yol verir; yeni işler yeni belirteçle başlar.</summary>
public class BackgroundBrainTests
{
    [Fact]
    public void YieldCancelsOnlyTheWorkThatWasRunning()
    {
        var running = BackgroundBrain.Token;
        BackgroundBrain.Yield();
        Assert.True(running.IsCancellationRequested);
        Assert.False(BackgroundBrain.Token.IsCancellationRequested);
    }
}

/// <summary>Genel testte bulunan sunum hataları: yanlış araca giden sorular, birinci şahısla okunan bilgiler, tekrar eden öneri.</summary>
public sealed class PresentationAnswerTests : IDisposable
{
    private static readonly System.Globalization.CultureInfo Turkish = System.Globalization.CultureInfo.GetCultureInfo("tr-TR");
    private readonly TempDirectory _temp = new();
    private readonly HttpClient _http = new();
    private readonly MemoryStore _memory;
    private readonly AssistantTools _tools;

    public PresentationAnswerTests()
    {
        var paths = new FridayPaths(_temp.Path);
        _memory = new MemoryStore(Path.Combine(_temp.Path, "memory.json"));
        _tools = new AssistantTools(_http, new OllamaChatClient(_http, new OllamaServer(paths, _http)),
            _memory, new PrivacyLedger(_temp.Path), new ChatStore(Path.Combine(_temp.Path, "chats")),
            new ReminderStore(Path.Combine(_temp.Path, "reminders.json")), new NoteStore(Path.Combine(_temp.Path, "notes.md")))
        {
            Todos = new TodoStore(Path.Combine(_temp.Path, "todos.json")),
            Expenses = new ExpenseBook(Path.Combine(_temp.Path, "expenses.json"))
        };
    }

    public void Dispose()
    {
        _tools.Dispose();
        _http.Dispose();
        _temp.Dispose();
    }

    private Task<QuickReply?> Say(string sentence) => _tools.RunQuickAsync(QuickIntents.Match(sentence)!, CancellationToken.None);

    [Fact]
    public void EatingOutIsAMoneyQuestion()
    {
        var command = QuickIntents.Match("Bu ay dışarıda yemeğe ne kadar harcadım?");
        Assert.Equal("harcama", command?.Tool);
        Assert.Equal("ozet", command!.Arguments["islem"]);
        Assert.Equal("yemek", command.Arguments["kategori"]);
    }

    [Theory]
    [InlineData("Rapora ne kadar zaman harcadım?")]
    [InlineData("Sunuma kaç saat harcadım?")]
    [InlineData("Rapora ne kadar çalıştım?")]
    public void TimeSpentStaysAFocusQuestion(string sentence) => Assert.Equal("ritim", QuickIntents.Match(sentence)?.Tool);

    [Theory]
    [InlineData("Hangi faturalarım ödenmedi?")]
    [InlineData("Sıradaki fatura ne?")]
    [InlineData("Ödenmemiş faturalarım var mı?")]
    [InlineData("Bir sonraki ödemem ne zaman?")]
    public void UnpaidBillQuestionsListTheBills(string sentence)
    {
        var command = QuickIntents.Match(sentence);
        Assert.Equal("sabit_gider", command?.Tool);
        Assert.Equal("listele", command!.Arguments["islem"]);
    }

    [Fact]
    public async Task BillListNamesWhatIsStillWaiting()
    {
        var today = DateTime.Today;
        _tools.Expenses!.AddBill("Spotify", 99, today.Day);
        if (today.Day <= 25)
        {
            _tools.Expenses.AddBill("İnternet", 600, today.Day + 3);
        }

        var reply = await Say("Hangi faturalarım ödenmedi?");
        Assert.Contains("Sıradaki: spotify, bugün", reply!.Text, StringComparison.Ordinal);
        if (today.Day <= 25)
        {
            Assert.Contains("Ardından: internet (3 gün sonra)", reply.Text, StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData("Pazartesi ve çarşamba akşamları ödevlerimi yapıyorum", "Pazartesi ve çarşamba akşamları ödevlerini yapıyorsun")]
    [InlineData("Kahveyi sütsüz ve şekersiz içerim.", "Kahveyi sütsüz ve şekersiz içersin.")]
    [InlineData("Q4 satış panosunun bakımı bende.", "Q4 satış panosunun bakımı sende.")]
    [InlineData("Bu dönem veri bilimi derslerim var", "Bu dönem veri bilimi derslerin var")]
    [InlineData("Sprintlerimiz iki haftalık; ekipte Jira kullanıyoruz.", "Sprintleriniz iki haftalık; ekipte Jira kullanıyorsunuz.")]
    [InlineData("Her gece yatmadan kitap okurum", "Her gece yatmadan kitap okursun")]
    public void FactsAreReadBackToTheUser(string fact, string spoken) => Assert.Equal(spoken, TurkishGrammar.FactToYou(fact));

    [Fact]
    public async Task TodaysRoutineIsSpokenInSecondPerson()
    {
        var day = DateTime.Today.ToString("dddd", Turkish).ToLower(Turkish);
        _memory.Remember($"İşe toplu taşımayla gidiyorum; İstanbulkart'ı {day} sabahları dolduruyorum.");
        var reply = await Say("Bugün neler var?");
        Assert.Contains("İstanbulkart'ı " + day + " sabahları dolduruyorsun", reply!.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("dolduruyorum", reply.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("toplu taşıma", reply.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task NamedDayQuestionsUseThatDay()
    {
        var name = TurkishGrammar.Capitalize(DateTime.Today.AddDays(2).ToString("dddd", Turkish).ToLower(Turkish));
        _memory.Remember($"{name} akşamları yüzmeye gidiyorum.");
        var command = QuickIntents.Match($"{name} neler var?");
        Assert.Equal("takvim", command?.Tool);
        var reply = await _tools.RunQuickAsync(command!, CancellationToken.None);
        Assert.StartsWith(name, reply!.Text, StringComparison.Ordinal);
        Assert.Contains("yüzmeye gidiyorsun", reply.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void SpecialDayTitlesSpeakToTheUser() => Assert.Equal("annenin doğum günü", SpecialDays.Title("Annemin doğum günü 12 Mart."));

    [Fact]
    public async Task NextStepDoesNotRepeatTheSameTask()
    {
        var now = DateTime.Now;
        _tools.Todos!.Add("Raporu bitir", now, DateOnly.FromDateTime(now).AddDays(-1));
        var reply = await Say("şimdi ne yapayım");
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(reply!.Text, "raporu bitir", System.Text.RegularExpressions.RegexOptions.IgnoreCase));
    }

    [Fact]
    public async Task NotesAreReadWithoutDoublePeriods()
    {
        await Say("Not al: renkler beyaz ve açık mavi.");
        await Say("Not al: kaynakçayı unutma.");
        var reply = await Say("Notlarımı oku.");
        Assert.DoesNotContain("..", reply!.Text, StringComparison.Ordinal);
        Assert.DoesNotContain(".;", reply.Text, StringComparison.Ordinal);
    }
}
