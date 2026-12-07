using Friday.Core;
using Friday.Infrastructure;

namespace Friday.UnitTests;

/// <summary>Sunum geçmişi: dört haftalık kayıtlar Friday'in kendi depolarıyla okunabiliyor ve tutarlı.</summary>
public sealed class PresentationHistoryTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [Fact]
    public void FillsEveryPageWithFourWeeksOfUse()
    {
        var data = _temp.Path;
        var models = Path.Combine(AppContext.BaseDirectory, "Models");
        var now = new DateTime(2026, 12, 6, 15, 30, 0);

        Assert.True(PresentationHistory.Seed(data, models, now));
        Assert.False(PresentationHistory.Seed(data, models, now));

        var screen = ScreenTimeLog.FromJson(File.ReadAllText(Path.Combine(data, "screentime.json")));
        Assert.True(screen.Day(now.AddDays(-1)).Sum(app => app.Seconds) > 3 * 3600);
        Assert.Contains(screen.Day(now.AddDays(-2)), app => app.App == "Chrome");
        Assert.Equal(PresentationHistory.Days, Directory.GetFiles(Path.Combine(data, "rhythm"), "*.json").Length);

        var chats = new ChatStore(Path.Combine(data, "chats"));
        Assert.Equal(9, chats.List().Count);
        Assert.All(chats.List(), chat => Assert.True(chat.Updated <= now));

        // Hafızadaki bilgiler birbirinin yerine geçmez (aynı özelliğe düşen iki bilgi yok) ve hepsi kullanıcının ağzından.
        var memory = new MemoryStore(Path.Combine(data, "memory.json")).Items;
        Assert.Equal(PresentationHistory.FactCount, memory.Count);
        Assert.All(memory, item => Assert.DoesNotContain("Kullanıcı", item.Text, StringComparison.Ordinal));

        // Faturalar gününde ödenmiş: günü geçen hiçbir fatura ödenmemiş kalmaz.
        var bills = new ExpenseBook(Path.Combine(data, "expenses.json")).Bills;
        Assert.All(bills.Where(bill => bill.Day <= now.Day), bill => Assert.True(bill.IsPaid(DateOnly.FromDateTime(now))));

        var todos = new TodoStore(Path.Combine(data, "todos.json"));
        Assert.True(todos.DoneSince(now.AddDays(-7)) >= 4);
        Assert.Contains(todos.Visible(now), item => item.Done is null && item.Important);
        // Veri bilimi ödevi bugün, bilişim hukuku ödevi 22 Aralık'ta teslim.
        Assert.Contains(todos.Visible(now), item => item.Text.Contains("eri bilimi ödevi", StringComparison.Ordinal) && item.Due == DateOnly.FromDateTime(now));
        Assert.Contains(todos.Visible(now), item => item.Text.Contains("ilişim hukuku ödevi", StringComparison.Ordinal) && item.Due == new DateOnly(2026, 12, 22));

        var reminders = new ReminderStore(Path.Combine(data, "reminders.json"));
        Assert.Empty(reminders.TakeDue(now));

        var habits = new HabitBook(Path.Combine(data, "habit-book.json"));
        Assert.True(HabitBook.Streak(habits.Find("Kitap okuma")!, DateOnly.FromDateTime(now)) >= 9);

        var expenses = new ExpenseBook(Path.Combine(data, "expenses.json"));
        Assert.Equal(3, expenses.Bills.Count);
        Assert.NotNull(expenses.Newest());

        var automations = new AutomationBook(Path.Combine(data, "automations.json"));
        Assert.Equal(6, automations.Rules.Count);
        Assert.Equal(11, automations.Rules.Single(rule => rule.Trigger == AutomationTrigger.AppOpened).FireCount);
        Assert.False(automations.Rules.Single(rule => rule.Trigger == AutomationTrigger.ScreenText).Enabled);

        Assert.Equal(3, new LearnedShortcuts(Path.Combine(data, "shortcuts.json")).Learned.Count);

        if (IntentModel.TryLoad(Path.Combine(models, "intent.bin")) is null)
        {
            return;
        }

        var learning = new IntentLearning(Path.Combine(data, "learning"));
        var stamp = new IntentLearner(learning, models, null).BaseStamp;
        Assert.Equal(3, learning.Runs.Count);
        Assert.Contains(learning.Runs, run => run.Deployed);
        Assert.All(learning.Runs, run => Assert.True(run.At < now && run.GeneralTop3Before > 0.5));
        Assert.NotNull(learning.Live(stamp));
        // Kapıdan geçemeyen turun söyleyişleri de sırada kalır: en az sona eklenen iki söyleyiş.
        Assert.True(learning.Pending.Count >= 2);
        Assert.StartsWith("Bu hafta", learning.Summary(now, stamp).Headline(), StringComparison.Ordinal);
    }

    [Fact]
    public void KeepsRealRecordsInTheFolder()
    {
        var data = _temp.Path;
        var now = new DateTime(2026, 12, 6, 22, 30, 0);
        var yesterday = now.Date.AddDays(-1);
        var rhythm = Directory.CreateDirectory(Path.Combine(data, "rhythm")).FullName;
        var real = new RhythmDay { Date = DateOnly.FromDateTime(yesterday), ActiveMinutes = 40, Water = 2 };
        real.Segments.Add(new RhythmSegment(yesterday.AddHours(12), yesterday.AddHours(12).AddMinutes(40), RhythmSegmentKind.Work));
        File.WriteAllText(Path.Combine(rhythm, "2026-12-05.json"), System.Text.Json.JsonSerializer.Serialize(real));
        var screen = new ScreenTimeLog();
        screen.Add(yesterday.AddHours(12), "Friday", 2400);
        File.WriteAllText(Path.Combine(data, "screentime.json"), screen.ToJson());

        Assert.True(PresentationHistory.Seed(data, Path.Combine(AppContext.BaseDirectory, "Models"), now));

        var day = System.Text.Json.JsonSerializer.Deserialize<RhythmDay>(File.ReadAllText(Path.Combine(rhythm, "2026-12-05.json")))!;
        Assert.Contains(day.Segments, segment => segment.Start == yesterday.AddHours(12) && segment.End == yesterday.AddHours(12).AddMinutes(40));
        Assert.True(day.ActiveMinutes > 40);
        // Örnek aralıklar gerçek aralıkla çakışmaz.
        Assert.All(day.Segments.Zip(day.Segments.Skip(1)), pair => Assert.True(pair.First.End <= pair.Second.Start));
        Assert.Contains(ScreenTimeLog.FromJson(File.ReadAllText(Path.Combine(data, "screentime.json"))).Day(yesterday), app => app.App == "Friday");
    }
}
