using Friday.Core;

namespace Friday.UnitTests;

/// <summary>
/// Gerçek cümlelerle denenip yanlış yere giden istekler: zamanlayıcı iptali, not silme, sesle ajandaya ekleme ve
/// "şu açık pdf'i özetle".
/// </summary>
public class EverydayFixesTests
{
    [Theory]
    [InlineData("zamanlayıcıyı iptal et")]
    [InlineData("Zamanlayıcıyı durdur")]
    [InlineData("geri sayımı iptal et")]
    [InlineData("bütün zamanlayıcıları kapat")]
    public void CancelsTimers(string sentence)
    {
        var command = QuickIntents.Match(sentence);
        Assert.Equal("zamanlayici", command?.Tool);
        Assert.Equal("iptal", command!.Arguments["islem"]);
    }

    [Fact]
    public void StoppingTheStopwatchIsNotATimerCancel() =>
        Assert.Equal("kronometre", QuickIntents.Match("kronometreyi durdur")?.Tool);

    [Theory]
    [InlineData("son notumu sil", "")]
    [InlineData("en son notu sil", "")]
    [InlineData("süt notunu sil", "süt")]
    public void DeletesNotes(string sentence, string match)
    {
        var command = QuickIntents.Match(sentence);
        Assert.Equal("not", command?.Tool);
        Assert.Equal("sil", command!.Arguments["islem"]);
        Assert.Equal(match, command.Arguments.GetValueOrDefault("metin", ""));
    }

    [Theory]
    [InlineData("ajandama cuma 3'te dişçi ekle", "cuma 3'te dişçi")]
    [InlineData("Ajandaya yarın sunum yaz", "yarın sunum")]
    [InlineData("pazartesi 10'da toplantı takvimime ekle", "pazartesi 10'da toplantı")]
    public void AddsToTheAgendaByVoice(string sentence, string item)
    {
        var command = QuickIntents.Match(sentence);
        Assert.Equal("ajanda_ekle", command?.Tool);
        Assert.Equal(item, command!.Arguments["metin"], ignoreCase: true);
    }

    [Theory]
    [InlineData("şu açık pdf'i özetle")]
    [InlineData("açık belgeyi özetle")]
    public void OpenDocumentsAreSummarizedFromTheDocument(string sentence) =>
        Assert.Equal("onumdeki", QuickIntents.Match(sentence)?.Tool);

    [Fact]
    public void RemovesTheLastOrMatchingNote()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "friday-notes-" + Guid.NewGuid().ToString("N"));
        try
        {
            var notes = new NoteStore(Path.Combine(folder, "notes.md"));
            var now = new DateTime(2026, 11, 28, 20, 0, 0);
            notes.Add("Süt ve ekmek al", now);
            notes.Add("Sunumu sadeleştir", now.AddMinutes(5));
            notes.Add("Annemi ara", now.AddMinutes(10));

            Assert.Equal("Süt ve ekmek al", notes.RemoveLast("süt")?.Text);
            Assert.Equal("Annemi ara", notes.RemoveLast()?.Text);
            Assert.Null(notes.RemoveLast("yok böyle"));
            Assert.Equal(["Sunumu sadeleştir"], notes.All.Select(note => note.Text));
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, true);
            }
        }
    }

    [Theory]
    [InlineData("faturayı öde işini tamamla", "faturayı öde")]
    [InlineData("sunum işini bitir", "sunum")]
    public void CompletingANamedTodoIsExplicit(string sentence, string item)
    {
        var command = QuickIntents.Match(sentence);
        Assert.Equal("yapilacak", command?.Tool);
        Assert.Equal("tamamla", command!.Arguments["islem"]);
        Assert.Equal(item, command.Arguments["metin"]);
        Assert.Equal("1", command.Arguments["kesin"]);
    }

    [Fact]
    public void ASharedVerbAloneDoesNotMatchAnotherTodo()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "friday-todos-" + Guid.NewGuid().ToString("N"));
        try
        {
            var todos = new TodoStore(Path.Combine(folder, "todos.json"));
            todos.Add("Kirayı öde", DateTime.Now);
            todos.Add("Elektrik faturasını öde", DateTime.Now);
            Assert.Null(todos.Find("suyu öde"));
            Assert.Equal("Elektrik faturasını öde", todos.Find("faturayı ödedim")?.Text);
            Assert.Equal("Kirayı öde", todos.Find("kirayı öde")?.Text);
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, true);
            }
        }
    }

    [Theory]
    [InlineData("odaklanmam lazım 45 dakika", "45")]
    [InlineData("45 dakika odaklanacağım", "45")]
    [InlineData("odak modu", "25")]
    public void StartsFocusWithTheDurationAnywhere(string sentence, string minutes)
    {
        var command = QuickIntents.Match(sentence);
        Assert.Equal("ritim", command?.Tool);
        Assert.Equal(minutes, command!.Arguments["dakika"]);
    }

    [Theory]
    [InlineData("market harcamamı sil", "market")]
    [InlineData("son kahve harcamasını sil", "kahve")]
    public void RemovesANamedExpense(string sentence, string kind)
    {
        var command = QuickIntents.Match(sentence);
        Assert.Equal("harcama", command?.Tool);
        Assert.Equal("sil_son", command!.Arguments["islem"]);
        Assert.Equal(kind, command.Arguments["aciklama"]);
    }

    [Fact]
    public void TodayIsAPastDayQuestionToo() => Assert.Equal("o_gun", QuickIntents.Match("bugün ne yaptım")?.Tool);

    [Fact]
    public void RemovesTheLastExpenseOfAKind()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "friday-expenses-" + Guid.NewGuid().ToString("N"));
        try
        {
            var book = new ExpenseBook(Path.Combine(folder, "expenses.json"));
            var now = new DateTime(2026, 11, 28, 12, 0, 0);
            book.Add(150, "market", now);
            book.Add(430, "eczane", now.AddMinutes(5));
            Assert.Equal(150, book.RemoveLast("market")?.Amount);
            Assert.Null(book.RemoveLast("kahve"));
            Assert.Equal(430, book.RemoveLast()?.Amount);
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, true);
            }
        }
    }

    [Fact]
    public void RemovingATodoIsNotCompletingIt()
    {
        var command = QuickIntents.Match("kira işini sil");
        Assert.Equal("yapilacak", command?.Tool);
        Assert.Equal("sil", command!.Arguments["islem"]);
        Assert.Equal("kira", command.Arguments["metin"]);
    }

    [Theory]
    [InlineData("sunum işini yarına ertele", "sunum", "yarına")]
    [InlineData("kira işini cumaya al", "kira", "cumaya")]
    public void PostponesATodo(string sentence, string item, string when)
    {
        var command = QuickIntents.Match(sentence);
        Assert.Equal("yapilacak", command?.Tool);
        Assert.Equal("ertele", command!.Arguments["islem"]);
        Assert.Equal(item, command.Arguments["metin"]);
        Assert.Equal(when, command.Arguments["zaman"]);
    }

    [Fact]
    public void FindsATodoByAShortStem()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "friday-todos-" + Guid.NewGuid().ToString("N"));
        try
        {
            var todos = new TodoStore(Path.Combine(folder, "todos.json"));
            var item = todos.Add("Kirayı öde", DateTime.Now);
            Assert.Equal("Kirayı öde", todos.Find("kira")?.Text);
            Assert.True(todos.Reschedule(item.Id, new DateOnly(2026, 12, 4)));
            Assert.Equal(new DateOnly(2026, 12, 4), todos.Open[0].Due);
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, true);
            }
        }
    }

    [Fact]
    public void RemovesTheNewestReminder()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "friday-reminders-" + Guid.NewGuid().ToString("N"));
        try
        {
            var reminders = new ReminderStore(Path.Combine(folder, "reminders.json"));
            var now = new DateTime(2026, 11, 28, 12, 0, 0);
            reminders.Add(now.AddHours(5), "Mert'i ara", now);
            reminders.Add(now.AddDays(1), "Dişçi", now.AddMinutes(3));
            Assert.Equal("Dişçi", reminders.RemoveNewest()?.Text);
            Assert.Equal("Mert'i ara", Assert.Single(reminders.Upcoming).Text);
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, true);
            }
        }
    }

    [Fact]
    public void FindsAReminderAskedAsItsReminder()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "friday-reminders-" + Guid.NewGuid().ToString("N"));
        try
        {
            var reminders = new ReminderStore(Path.Combine(folder, "reminders.json"));
            var now = new DateTime(2026, 11, 28, 12, 0, 0);
            reminders.Add(now.AddDays(1), "Dişçi randevusu", now);
            Assert.Equal("Dişçi randevusu", reminders.Find("dişçi hatırlatması", now)?.Text);
            Assert.Equal(1, reminders.Cancel("dişçi hatırlatmasını"));
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, true);
            }
        }
    }

    [Theory]
    [InlineData("parlaklığı azalt", "azalt", null)]
    [InlineData("ekran parlaklığını 40 yap", null, "40")]
    [InlineData("ekranı biraz aydınlat", "artir", null)]
    public void ChangesBrightness(string sentence, string? direction, string? value)
    {
        var command = QuickIntents.Match(sentence);
        Assert.Equal("sistem", command?.Tool);
        Assert.Equal("parlaklik", command!.Arguments["islem"]);
        Assert.Equal(direction, command.Arguments.GetValueOrDefault("yon"));
        Assert.Equal(value, command.Arguments.GetValueOrDefault("deger"));
    }

    [Theory]
    [InlineData("pilim ne durumda")]
    [InlineData("şarjım kaç")]
    [InlineData("pil durumu")]
    public void AnswersBatteryQuestions(string sentence)
    {
        var command = QuickIntents.Match(sentence);
        Assert.Equal("sistem", command?.Tool);
        Assert.Equal("pil", command!.Arguments["islem"]);
    }

    [Fact]
    public void ToolNamesAreNotSpoken() =>
        Assert.Equal("Onaylıyor musun?", SpokenText.Clean("masaustu_kontrol Onaylıyor musun?"));

    [Fact]
    public void ReadsTheBatteryOrSaysThereIsNone() =>
        Assert.Matches("^(Pil yüzde|Bu bilgisayarda pil yok|Pil durumunu okuyamadım)", Friday.Infrastructure.SystemControl.Battery());

    [Theory]
    [InlineData("bu hafta kaç kere markete gittim", "hafta", "market")]
    [InlineData("kaç kez eczaneye gittim", "ay", "eczane")]
    public void CountsVisitsFromExpenses(string sentence, string period, string kind)
    {
        var command = QuickIntents.Match(sentence);
        Assert.Equal("harcama", command?.Tool);
        Assert.Equal(period, command!.Arguments["donem"]);
        Assert.Equal(kind, command.Arguments["kategori"]);
    }

    [Fact]
    public void TimersAreMarkedAndSurviveARestart()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "friday-timers-" + Guid.NewGuid().ToString("N"));
        try
        {
            var file = Path.Combine(folder, "reminders.json");
            var now = new DateTime(2026, 11, 28, 21, 0, 0);
            var store = new ReminderStore(file);
            store.Add(now.AddMinutes(10), "", now, timer: true);
            store.Add(now.AddHours(2), "Mert'i ara", now);
            var reloaded = new ReminderStore(file).Upcoming;
            Assert.True(reloaded.Single(item => item.Text.Length == 0).IsTimer);
            Assert.False(reloaded.Single(item => item.Text == "Mert'i ara").IsTimer);
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, true);
            }
        }
    }

    [Theory]
    [InlineData("yarın için 3 iş planla")]
    [InlineData("yarını planla")]
    [InlineData("yarın için plan yap")]
    public void PlansForTomorrowWithTomorrowsAgenda(string sentence)
    {
        var command = QuickIntents.Match(sentence);
        Assert.Equal("takvim", command?.Tool);
        Assert.Equal("yarin", command!.Arguments["gun"]);
    }

    [Theory]
    [InlineData("çalışma modu rutinine spotify'ı ekle", "çalışma modu", "spotify")]
    [InlineData("günaydın rutinime haberler.com.tr'yi ekle", "günaydın", "haberler.com.tr")]
    public void AddsAStepToARoutine(string sentence, string routine, string step)
    {
        var command = QuickIntents.Match(sentence);
        Assert.Equal("rutin_adim", command?.Tool);
        Assert.Equal(routine, command!.Arguments["ad"]);
        Assert.Equal(step, command.Arguments["metin"], ignoreCase: true);
    }

    [Theory]
    [InlineData("bugün kaç bardak su içtim", "su_durum")]
    [InlineData("su içtim", "su")]
    public void AskingAboutWaterDoesNotCountAGlass(string sentence, string action)
    {
        var command = QuickIntents.Match(sentence);
        Assert.Equal("ritim", command?.Tool);
        Assert.Equal(action, command!.Arguments["islem"]);
    }

    [Theory]
    [InlineData("hayır 10'da", "10'da")]
    [InlineData("Hayır, saat 11'de", "11'de")]
    [InlineData("yok yarın 9'da olsun", "yarın 9'da")]
    public void CorrectsTheTimeJustSet(string sentence, string when)
    {
        var command = QuickIntents.Match(sentence);
        Assert.Equal("hatirlatici", command?.Tool);
        Assert.Equal("duzelt", command!.Arguments["islem"]);
        Assert.Equal(when, command.Arguments["zaman"]);
    }

    [Theory]
    [InlineData("onu iptal et")]
    [InlineData("vazgeçtim")]
    [InlineData("boş ver")]
    public void CancelsWhatWasJustDone(string sentence)
    {
        var command = QuickIntents.Match(sentence);
        Assert.Equal("geri_al", command?.Tool);
        Assert.Equal("yeni", command!.Arguments["islem"]);
    }

    [Theory]
    [InlineData("yanlış, 60 liraydı", "60")]
    [InlineData("hayır 75,5 lira", "75.5")]
    public void CorrectsTheAmountJustSaved(string sentence, string amount)
    {
        var command = QuickIntents.Match(sentence);
        Assert.Equal("harcama", command?.Tool);
        Assert.Equal("duzelt", command!.Arguments["islem"]);
        Assert.Equal(amount, command.Arguments["tutar"]);
    }

    [Fact]
    public void ChangesAnExpenseAmount()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "friday-expenses-" + Guid.NewGuid().ToString("N"));
        try
        {
            var book = new ExpenseBook(Path.Combine(folder, "expenses.json"));
            var now = new DateTime(2026, 11, 28, 12, 0, 0);
            book.Add(150, "market", now);
            var coffee = book.Add(80, "kahve", now.AddMinutes(1));
            Assert.Equal(coffee.Id, book.Newest()?.Id);
            Assert.Equal(60, book.SetAmount(coffee.Id, 60)?.Amount);
            Assert.Equal(60, book.Newest()?.Amount);
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, true);
            }
        }
    }

    [Fact]
    public void UpdatingWithoutAToolIsAClaim() => Assert.True(AgentPlan.ClaimsAction("Harcamanı 60 lira olarak güncelledim."));

    [Theory]
    [InlineData("annemi aramayı hatırlat", "annemi aramayı")]
    [InlineData("faturayı ödemeyi unutma", "faturayı ödemeyi")]
    public void AsksWhenAReminderHasNoTime(string sentence, string what)
    {
        var command = QuickIntents.Match(sentence);
        Assert.Equal("hatirlatici", command?.Tool);
        Assert.Equal("sor", command!.Arguments["islem"]);
        Assert.Equal(what, command.Arguments["metin"]);
    }

    [Theory]
    [InlineData("bunu unutma")]
    [InlineData("yarın annemi aramayı hatırlat")]
    public void ATimeOrAPronounIsNotAnUntimedReminder(string sentence) =>
        Assert.NotEqual("sor", QuickIntents.Match(sentence)?.Arguments.GetValueOrDefault("islem"));

    [Fact]
    public void ADownloadedFileIsNotReadingHistory() =>
        Assert.NotEqual("okuduklarim", QuickIntents.Match("geçen hafta indirdiğim pdf'i bul")?.Tool);

    [Fact]
    public void DeletesWhatWasJustTalkedAbout()
    {
        Assert.Equal("sil", FollowUp.PronounDelete("onu sil", QuickIntents.Match("son notumu oku")!)?.Arguments["islem"]);
        var reminder = FollowUp.PronounDelete("bunu sil", QuickIntents.Match("yarın 9'da toplantıyı hatırlat")!);
        Assert.Equal(("hatirlatici", "son"), (reminder?.Tool, reminder?.Arguments["metin"]));
        var item = FollowUp.PronounDelete("onu çıkar", QuickIntents.Match("market listesine peynir ekle")!);
        Assert.Equal(("liste", "cikar", "peynir"), (item?.Tool, item?.Arguments["islem"], item?.Arguments["oge"]));
        Assert.Null(FollowUp.PronounDelete("onu sil", QuickIntents.Match("dolar kaç lira")!));
        Assert.Null(FollowUp.PronounDelete("onu iptal et", QuickIntents.Match("son notumu oku")!));
    }

    [Fact]
    public void ABarePronounDeleteAsksWhat() => Assert.Equal("belirsiz_sil", QuickIntents.Match("onu sil")?.Tool);

    [Fact]
    public void MarksTheHabitJustAdded()
    {
        var done = FollowUp.DoneJustNow("bugün yaptım", QuickIntents.Match("kitap okuma alışkanlığı ekle")!);
        Assert.Equal(("aliskanlik", "yaptim", "kitap okuma"), (done?.Tool, done?.Arguments["islem"], done?.Arguments["ad"]));
        Assert.Null(FollowUp.DoneJustNow("bugün yaptım", QuickIntents.Match("dolar kaç lira")!));
    }

    [Theory]
    [InlineData("hayır onu değil")]
    [InlineData("yanlış oldu")]
    public void NotThatOneUndoesTheLastChange(string sentence) => Assert.Equal("geri_al", QuickIntents.Match(sentence)?.Tool);

    [Fact]
    public void FocusForAFewMinutes() => Assert.Equal("25", QuickIntents.Match("25 dakika odaklan")?.Arguments["dakika"]);

    [Theory]
    [InlineData("yarından sonra", "2026-12-01 09:00")]
    [InlineData("pazartesi sabahı", "2026-11-30 09:00")]
    [InlineData("cuma akşamı 7'de", "2026-12-04 19:00")]
    [InlineData("haftasonu", "2026-12-05 10:00")]
    [InlineData("yarın 12:öğlen 00", "2026-11-30 12:00")]
    [InlineData("9 aralık 20:akşam 00", "2026-12-09 20:00")]
    [InlineData("yarın 3:öğleden sonra 30", "2026-11-30 15:30")]
    public void ReadsMoreDayPhrases(string phrase, string expected) =>
        Assert.Equal(DateTime.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), TurkishTime.Parse(phrase, new DateTime(2026, 11, 29, 16, 0, 0)));

    [Fact]
    public void RemindsMonthlyOnADayOfTheMonth()
    {
        Assert.Equal(("aylik", "ayın 1'inde"), RepeatRule.FromPhrase("her ayın 1'inde"));
        var command = QuickIntents.Match("her ayın 1'inde kirayı hatırlat");
        Assert.Equal("hatirlatici", command?.Tool);
        Assert.Equal("kirayı", command!.Arguments["metin"]);
    }

    [Fact]
    public void TheDayAfterTomorrowIsATime() => Assert.Equal("ekle", QuickIntents.Match("yarından sonra dişçiyi hatırlat")?.Arguments["islem"]);
}
