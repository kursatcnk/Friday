using Friday.Core;

namespace Friday.UnitTests;

/// <summary>Yapıştırılan metinler ve zor cümlelerle bench'te kaçan durumlar: tarihe göre kayma, saatini soran gündem sorusu.</summary>
public class LongTextFixesTests
{
    private static readonly DateTime Now = new(2026, 11, 30, 8, 45, 0);

    [Theory]
    [InlineData("10 Aralık bir gün önce akşam 8", 9, 20)]
    [InlineData("10 aralık'tan bir gün önce akşam 8'de", 9, 20)]
    [InlineData("10 Aralık iki gün sonra sabah 9", 12, 9)]
    public void ShiftsFromTheSaidDate(string phrase, int day, int hour) =>
        Assert.Equal(new DateTime(2026, 12, day, hour, 0, 0), TurkishTime.Parse(phrase, Now));

    [Fact]
    public void ShiftWithoutADateStaysRelativeToNow() =>
        Assert.Equal(Now.AddDays(2), TurkishTime.Parse("iki gün sonra", Now));

    [Theory]
    [InlineData("yarın saat kaçta dişçim vardı")]
    [InlineData("yarın dişçi kaçta")]
    [InlineData("yarın dişçi ne zaman")]
    public void AskingTheHourGetsTheAgenda(string question) =>
        Assert.Equal("Yarın", DayAgenda.Range(question, DateOnly.FromDateTime(Now))?.Label);
}

/// <summary>Birim fiyat orantısı kodla hesaplanır; para geçmeyen orantı bilmeceleri modele kalır.</summary>
public class UnitPriceTests
{
    [Theory]
    [InlineData("5 kalem 40 liraysa 8 kalem kaç lira eder", "64")]
    [InlineData("3 kilo elma 75 lira ise 5 kilo kaç lira", "125")]
    [InlineData("3 kilo elma 75 lira ise 5 kilo elma ne tutar", "125")]
    [InlineData("2 paket kahve 340 liraysa 3 paket kaç", "510")]
    public void ScalesThePrice(string question, string total) =>
        Assert.Contains($" {total} lira eder", SpokenMath.Answer(question), StringComparison.Ordinal);

    [Fact]
    public void TimeRiddleIsNotAPriceProportion() =>
        Assert.Null(SpokenMath.Answer("3 yumurtayı 5 dakikada haşlıyorsam 6 yumurta kaç dakikada haşlanır"));

    [Fact]
    public void QuickPathTakesIt() => Assert.Equal("hesap", QuickIntents.Match("5 kalem 40 liraysa 8 kalem kaç lira eder")?.Tool);
}

/// <summary>Mesajdaki tutarların toplamı kodla hesaplanır; harcama bildiren cümleler önce kaydedilsin diye hızlı yola alınmaz.</summary>
public class TotalTests
{
    private const string Bills = "Bu ayki faturalarım şöyle, toplam ne kadar ödüyorum? Elektrik 845 TL, doğalgaz 1.320 TL, su 310 TL, internet 450 TL, telefon 280 TL, aidat 1.500 TL.";

    [Fact]
    public void SumsTheBills() => Assert.StartsWith("Toplam 4.705 lira", SpokenMath.Answer(Bills), StringComparison.Ordinal);

    [Fact]
    public void SpendingSentencesAreNotAnsweredQuickly() =>
        Assert.Null(SpokenMath.Answer("kahveye 80 lira, markete 200 lira harcadım, toplam ne kadar"));

    [Fact]
    public void NoteNeedsTheUserToAskForATotal()
    {
        Assert.Contains("4.705", SpokenMath.TotalNote("toplam ne kadar ödüyorum", Bills), StringComparison.Ordinal);
        Assert.Equal("", SpokenMath.TotalNote("şu raporu özetle", "toplam ciro 245 milyon liraya, yatırım 30 milyon lira"));
    }

    [Theory]
    [InlineData("hatırlatıcıya ekle ve ne kadar para götürmem lazım söyle", true)]
    [InlineData("yarın 9'da dişçiyi hatırlat", false)]
    [InlineData("Ders programım bu, her ders için 10 dakika önce hatırlatma kur", true)]
    [InlineData("her sabah 8'de vitamin hatırlat", false)]
    public void SeesASecondQuestion(string request, bool asks) => Assert.Equal(asks, ConversationStyle.AsksAlso(request));
}

/// <summary>Yapıştırılan metinle istenen kaydın türü modele araç adıyla söylenir; "hatırlatayım mı" teklifi yapılmamış iş sayılır.</summary>
public class PastedRequestTests
{
    [Fact]
    public void NamesTheReminderTool()
    {
        var pasted = PastedText.Split("Arkadaşım şunu yazdı: \"Yarın akşam 7'de Kadıköy'de buluşalım mı, sana kitabını da getiririm, ayrıca Ali'nin " +
                                      "doğum günü hediyesi için de para toplayalım\" bunu hatırlatıcıya ekle");
        Assert.Contains("hatirlatici aracını kullan", pasted!.Note, StringComparison.Ordinal);
    }

    [Fact]
    public void OfferingToRemindIsNotDoingIt() =>
        Assert.True(AgentPlan.OffersInstead("Yarın 19:00'da buluşmayı hatırlatayım mı?", "bunu hatırlat"));
}

/// <summary>Açıkça hatırlatma istenmişken modelin eklediği zamanlı yapılacak işi hatırlatmaya çevrilir.</summary>
public class ToolRetargetTests
{
    private static readonly DateTime Now = new(2026, 11, 30, 9, 0, 0);

    private static ToolCall Todo(string text, string? when = null) => new("yapilacaklar",
        when is null ? new Dictionary<string, string> { ["islem"] = "ekle", ["metin"] = text }
                     : new Dictionary<string, string> { ["islem"] = "ekle", ["metin"] = text, ["zaman"] = when });

    [Fact]
    public void TimedTodoBecomesAReminder()
    {
        var call = Todo("Kadıköy'de buluşma", "yarın 19:00");
        var reminder = ToolRetarget.AsReminder(call, "bunu hatırlatıcıya ekle", [call], Now);
        Assert.Equal("hatirlatici", reminder?.Name);
        Assert.Equal("yarın 19:00", reminder!.Arguments["zaman"]);
    }

    [Fact]
    public void TimeInTheTextIsUsed()
    {
        var call = Todo("Yarın akşam 7'de Kadıköy'de buluşma");
        Assert.Equal("Yarın akşam 7'de Kadıköy'de buluşma", ToolRetarget.AsReminder(call, "bunu hatırlat", [call], Now)?.Arguments["zaman"]);
    }

    [Theory]
    [InlineData("bunu yapılacaklara ekle ve hatırlat")]
    [InlineData("bundan yapılacaklar listesi çıkar")]
    public void TodoRequestsStayTodos(string request)
    {
        var call = Todo("rapor yaz", "cuma");
        Assert.Null(ToolRetarget.AsReminder(call, request, [call], Now));
    }

    [Fact]
    public void UntimedTodoStays()
    {
        var call = Todo("kitabı getir");
        Assert.Null(ToolRetarget.AsReminder(call, "bunu hatırlat", [call], Now));
    }
}

/// <summary>Fiilden sonra söylenen zaman ve metin olarak yazılan "araç_işlem(...)" çağrısı.</summary>
public class TrailingTimeAndTextCallTests
{
    [Fact]
    public void MonthlyReminderWithTheDayAfterTheVerb()
    {
        var command = QuickIntents.Match("kira ödemesini her ay hatırlatsana ayın beşinde");
        Assert.Equal("hatirlatici", command?.Tool);
        Assert.Contains("5", command!.Arguments.GetValueOrDefault("zaman") ?? "", StringComparison.Ordinal);
    }

    [Fact]
    public void DayPartAfterTheVerb() =>
        Assert.Equal("hatirlatici", QuickIntents.Match("faturayı ödemeyi hatırlat yarın sabah")?.Tool);

    [Theory]
    [InlineData("bunu bana hatırlat lütfen")]
    [InlineData("annemi aramayı hatırlatır mısın, çok önemli")]
    public void NonTimeTailIsNotMoved(string sentence) => Assert.Null(QuickIntents.TimeAfterVerb(sentence));

    [Fact]
    public void ToolWithActionSuffix()
    {
        var call = TextToolCall.Parse("not_ekle(metin=\"Matematik hocası cuma kağıt istedi\")", new HashSet<string> { "not", "hatirlatici" });
        Assert.Equal("not", call?.Name);
        Assert.Equal("ekle", call!.Arguments["islem"]);
        Assert.Equal("Matematik hocası cuma kağıt istedi", call.Arguments["metin"]);
    }
}

/// <summary>İstenmeyen silme engellenir; hatırlatma zamanı kullanıcının söylediği gün, gün bölümü ve tekrarla tamamlanır.</summary>
public class CallRepairTests
{
    private static ToolCall Call(string name, params (string Key, string Value)[] arguments) =>
        new(name, arguments.ToDictionary(pair => pair.Key, pair => pair.Value));

    [Fact]
    public void NoTimerCancelForANotificationWish() =>
        Assert.True(ToolRetarget.UnaskedRemoval(Call("zamanlayici", ("islem", "<|\"|>iptal<|\"|>"), ("dakika", "210")), "bu akşam 9'dan sonra bildirim gelmesin"));

    [Theory]
    [InlineData("zamanlayıcıyı iptal et")]
    [InlineData("çayı demledim, sayacı durdur")]
    public void AskedCancelsPass(string request) =>
        Assert.False(ToolRetarget.UnaskedRemoval(Call("zamanlayici", ("islem", "iptal")), request));

    [Fact]
    public void DoneTodoMayBeRemoved() =>
        Assert.False(ToolRetarget.UnaskedRemoval(Call("yapilacaklar", ("islem", "sil"), ("metin", "fizik ödevi")), "fizik ödevini yaptım listeden kaldır"));

    [Theory]
    [InlineData("yarın erken kalkacağım, 6'da uyandır", "6'da", "yarın sabah 6'da")]
    [InlineData("pazartesiden itibaren her gün 7'de uyandır", "her pazartesi 7:00", "her gün sabah 7:00")]
    [InlineData("akşam 8'de annemi aramayı hatırlat", "8'de", "akşam 8'de")]
    public void AddsWhatTheUserSaid(string request, string model, string expected) =>
        Assert.Equal(expected, ToolRetarget.RepairTime(Call("hatirlatici", ("islem", "ekle"), ("metin", "x"), ("zaman", model)), request)?.Arguments["zaman"]);

    [Theory]
    [InlineData("30 dakika sonra çayı hatırlat, akşam olmadan", "30 dakika sonra")]
    [InlineData("yarın 9'da dişçiyi hatırlat", "yarın 9'da")]
    [InlineData("pazartesi 9'da matematik, salı 1'de fizik hatırlat", "pazartesi 09:00")]
    public void LeavesCompleteTimes(string request, string model) =>
        Assert.Null(ToolRetarget.RepairTime(Call("hatirlatici", ("islem", "ekle"), ("metin", "x"), ("zaman", model)), request));
}

/// <summary>"Yarın 3'teki hatırlatmayı iptal et": hatırlatma metniyle değil saatiyle bulunur.</summary>
public class ReminderCancelByTimeTests
{
    [Fact]
    public void CancelsTheReminderAtThatTime()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "friday-cancel-at-" + Guid.NewGuid().ToString("N"));
        try
        {
            var now = DateTime.Now;
            var store = new ReminderStore(Path.Combine(folder, "reminders.json"));
            store.Add(DateTime.Today.AddDays(1).AddHours(15), "süt almayı", now);
            store.Add(DateTime.Today.AddDays(1).AddHours(18), "spora gitmeyi", now);
            Assert.Equal(1, store.Cancel("yarın 3'teki"));
            Assert.Equal("spora gitmeyi", Assert.Single(store.Upcoming).Text);
            Assert.Equal(0, store.Cancel("yarın 5'teki"));
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }
}

/// <summary>Tekrarlı günler ve az önceki hatırlatmanın zamirle taşınması.</summary>
public class RepeatAndMoveTests
{
    [Fact]
    public void SecondDayKeepsTheRepeat() =>
        Assert.Equal("her perşembe 18:00'de", ToolRetarget.RepairTime(
            new ToolCall("hatirlatici", new Dictionary<string, string> { ["islem"] = "ekle", ["metin"] = "spor", ["zaman"] = "perşembe 18:00'de" }),
            "her salı ve perşembe 18:00'de spora gitmeyi hatırlat")?.Arguments["zaman"]);

    [Theory]
    [InlineData("onu 1 saat ileri al", "1 saat ileri")]
    [InlineData("bunu cumaya ertele", "cumaya")]
    public void MovesTheLastReminder(string text, string when)
    {
        var last = new QuickCommand("hatirlatici", new Dictionary<string, string> { ["islem"] = "ekle", ["metin"] = "süt almayı", ["zaman"] = "yarın 3'te" });
        var move = FollowUp.PronounMove(text, last);
        Assert.Equal("tasi", move?.Arguments["islem"]);
        Assert.Equal("süt almayı", move!.Arguments["metin"]);
        Assert.Equal(when, move.Arguments["zaman"]);
    }

    [Fact]
    public void OneHourForwardShifts()
    {
        var old = new DateTime(2026, 12, 1, 15, 0, 0);
        Assert.Equal(old.AddHours(1), TurkishTime.Shift(old, "1 saat ileri", new DateTime(2026, 11, 30, 9, 0, 0)));
    }
}

/// <summary>Tek zaman alanına yazılmış birden çok zaman ayrı hatırlatmalardır.</summary>
public class SeveralTimesTests
{
    private static readonly DateTime Now = new(2026, 11, 30, 9, 30, 0);

    [Fact]
    public void SplitsMedicineTimes() =>
        Assert.Equal(["her sabah 9", "her öğlen 1", "her akşam 9"], ToolRetarget.SeveralTimes("her sabah 9, her öğlen 1, her akşam 9", Now));

    [Theory]
    [InlineData("yarın 9'da")]
    [InlineData("her pazartesi 10:30'da")]
    [InlineData("sabah ve akşam")]
    public void SingleTimesStay(string when) => Assert.Null(ToolRetarget.SeveralTimes(when, Now));

    [Fact]
    public void WeekdayInsideALongerWordIsNotARepeat() =>
        Assert.Null(ToolRetarget.RepairTime(new ToolCall("hatirlatici", new Dictionary<string, string> { ["islem"] = "ekle", ["metin"] = "x", ["zaman"] = "her pazartesiden itibaren 07:00" }),
            "pazartesiden itibaren her gün 7'de uyandır")?.Arguments["zaman"]?.Contains("günden", StringComparison.Ordinal) is true ? "bad" : null);
}

/// <summary>Birden çok tutar, öncelik süresi ve "da" bağlacı.</summary>
public class FifthBatchTests
{
    [Fact]
    public void TwoExpensesInOneSentence()
    {
        var whole = QuickIntents.Match("bugün markete 150, kahveye 60 lira harcadım");
        var parts = CompoundCommand.Split("bugün markete 150, kahveye 60 lira harcadım", whole, text => QuickIntents.Match(text));
        Assert.NotNull(parts);
        Assert.Equal(["150", "60"], parts.Select(part => part.Command.Arguments["tutar"]));
    }

    [Fact]
    public void LeadTimeIsNotATimer() => Assert.NotEqual("zamanlayici", QuickIntents.Match("bir saat önce hatırlat")?.Tool);

    [Fact]
    public void LeadTimeJoinsTheEventBefore()
    {
        Assert.True(FollowUp.IsLeadOnly("bir saat önce hatırlat"));
        var joined = QuickIntents.Match("yarın 10'da toplantı var, bir saat önce hatırlat");
        Assert.Equal("hatirlatici", joined?.Tool);
    }

    [Fact]
    public void CommandBeforeTheTimerIsSplit()
    {
        const string Sentence = "matematik ödevimi yapılacaklara ekle, sonra da 1 saat sonra hatırlat";
        var parts = CompoundCommand.Split(Sentence, QuickIntents.Match(Sentence), text => QuickIntents.Match(text));
        Assert.NotNull(parts);
        Assert.Contains(parts, part => part.Command.Tool is "yapilacak" or "yapilacaklar");
        Assert.Contains(parts, part => part.Command.Tool is "zamanlayici" or "hatirlatici");
    }

    [Fact]
    public void EveningTooKeepsTheHour()
    {
        const string Sentence = "yarın sabah 8'de koşuya çıkacağım, akşam da 7'de yüzmeye, ikisini de hatırlat";
        var parts = CompoundCommand.Split(Sentence, QuickIntents.Match(Sentence), text => QuickIntents.Match(text));
        Assert.NotNull(parts);
        Assert.Contains(parts, part => part.Command.Arguments.GetValueOrDefault("zaman") is { } when && when.Contains('7', StringComparison.Ordinal));
        Assert.DoesNotContain(parts, part => (part.Command.Arguments.GetValueOrDefault("metin") ?? "").StartsWith("da ", StringComparison.Ordinal));
    }
}

/// <summary>Birimsiz tutar düzeltmesi yalnızca harcamadan sonra.</summary>
public class AmountFixTests
{
    [Fact]
    public void FixesTheLastExpense()
    {
        var last = new QuickCommand("harcama", new Dictionary<string, string> { ["islem"] = "ekle", ["tutar"] = "80", ["aciklama"] = "kahveye" });
        Assert.Equal("60", FollowUp.AmountFix("yanlış, 60'tı", last)?.Arguments["tutar"]);
    }

    [Fact]
    public void NotAfterAReminder()
    {
        var last = new QuickCommand("hatirlatici", new Dictionary<string, string> { ["islem"] = "ekle", ["zaman"] = "yarın 9'da", ["metin"] = "x" });
        Assert.Null(FollowUp.AmountFix("hayır, 10'du", last));
    }
}

/// <summary>Ses isteklerinin gündelik söylenişleri hızlı yoldan gider; modelde gizli düşünmeye takılıyordu.</summary>
public class VolumePhrasingTests
{
    [Theory]
    [InlineData("ses biraz fazla, kıs şunu", "ses_kis")]
    [InlineData("ses çok yüksek kıs biraz", "ses_kis")]
    [InlineData("kıs şunu", "ses_kis")]
    [InlineData("ses az geldi, aç şunu", "ses_ac")]
    public void Volume(string sentence, string command) => Assert.Equal(command, QuickIntents.Match(sentence)?.Arguments.GetValueOrDefault("komut"));
}

/// <summary>Kimin hangi özelliği olduğu belli bilgiler hızlı yoldan hafızaya yazılır.</summary>
public class KeepFactTests
{
    [Theory]
    [InlineData("annemin doğum günü 12 mart, aklında olsun", "annemin doğum günü 12 mart")]
    [InlineData("Mert'in doğum gününün 5 Ağustos olduğunu unutma", "Mert'in doğum günü 5 Ağustos")]
    [InlineData("Ela'nın yeni öğretmeninin adı Selin Hanım, bunu aklında tut", "Ela'nın yeni öğretmeninin adı Selin Hanım")]
    // Kendisi ya da yakını hakkında bilgi (sunumda: dil modeli bunda 13 sn gizlice düşünüyordu).
    [InlineData("Laktoz toleransım düşük, aklında olsun.", "laktoz toleransım düşük")]
    [InlineData("laktoza karşı toleransım düşük, aklında tut", "laktoza karşı toleransım düşük")]
    [InlineData("annem diyabet hastası, bunu aklında tut", "annem diyabet hastası")]
    [InlineData("kahveyi şekersiz içerim, hafızana kaydet", "kahveyi şekersiz içerim")]
    [InlineData("fıstık alerjim var, bilgin olsun", "fıstık alerjim var")]
    public void Keeps(string sentence, string fact)
    {
        var command = QuickIntents.Match(sentence);
        Assert.Equal("hatirla", command?.Tool);
        Assert.Equal(fact, command!.Arguments["bilgi"], ignoreCase: true);
    }

    [Theory]
    [InlineData("yarın annemi aramayı unutma")]
    [InlineData("yarın toplantı var, aklında olsun")]
    [InlineData("yarın toplantım var, aklında olsun")]
    [InlineData("cuma günü sunumum var, aklında olsun")]
    [InlineData("Ela'nın formunu imzalamam lazım, aklında olsun")]
    [InlineData("annemi aramam gerekiyor, aklında tut")]
    [InlineData("akşam annemi arayacağım, unutma")]
    public void TasksAreNotFacts(string sentence) => Assert.NotEqual("hatirla", QuickIntents.Match(sentence)?.Tool);
}

/// <summary>"Bu akşam 9'dan sonra bildirim gelmesin": ileri bir saatten başlayan rahatsız etme.</summary>
public class ScheduledQuietTests
{
    [Theory]
    [InlineData("bu akşam 9'dan sonra bildirim gelmesin", "bu akşam 9")]
    [InlineData("gece 11'den sonra beni rahatsız etme", "gece 11")]
    public void QuickPathTakesTheStart(string sentence, string start)
    {
        var command = QuickIntents.Match(sentence);
        Assert.Equal("rahatsiz_etme", command?.Tool);
        Assert.Equal(start, command!.Arguments["baslangic"]);
    }

    [Fact]
    public void ClaimingToMuteIsHeld() => Assert.True(AgentPlan.ClaimsAction("Sessize alma özelliğini aktif ediyorum."));
}

/// <summary>Zamanlanmış sessizliğin başlangıç sözleri saate çevrilebilmeli.</summary>
public class QuietStartParseTests
{
    [Theory]
    [InlineData("bu akşam 9", 21)]
    [InlineData("gece 11", 23)]
    public void ParsesTheStart(string start, int hour) =>
        Assert.Equal(hour, TurkishTime.Parse(start, new DateTime(2026, 11, 30, 10, 0, 0))?.Hour);
}

/// <summary>İstenmeyen ayar ve kayıt değişiklikleri engellenir.</summary>
public class UnaskedChangeTests
{
    private static ToolCall Call(string name, params (string Key, string Value)[] arguments) =>
        new(name, arguments.ToDictionary(pair => pair.Key, pair => pair.Value));

    [Fact]
    public void GiftQuestionDoesNotSetTheBudget() =>
        Assert.True(ToolRetarget.UnaskedRemoval(Call("harcama", ("islem", "butce"), ("tutar", "1000")), "annemin doğum gününe ne alsam, bütçem 1000 lira"));

    [Theory]
    [InlineData("aylık bütçem 5000 lira olsun")]
    [InlineData("bütçeyi 4000'e çek")]
    public void AskedBudgetPasses(string request) =>
        Assert.False(ToolRetarget.UnaskedRemoval(Call("harcama", ("islem", "butce"), ("tutar", "5000")), request));

    [Fact]
    public void SumQuestionDoesNotMarkHabits() =>
        Assert.True(ToolRetarget.UnaskedRemoval(Call("aliskanlik", ("islem", "yaptim"), ("ad", "bu hafta 3 gün spora")),
            "bu hafta 3 gün spora gittim, her seferinde 45 dakika koştum, toplam kaç saat koşmuşum"));
}

/// <summary>Son cümlenin komutu birden çok cümleli mesajın tamamını yutmaz.</summary>
public class LastSentenceSwallowTests
{
    [Fact]
    public void ReminderBeforeTheListIsKept()
    {
        const string Message = "Annem yarın öğlen 12'de geliyor, ondan önce evi toplamam lazım, 11'de hatırlat. Bir de market listesine çay ve şeker ekle.";
        var parts = CompoundCommand.Split(Message, QuickIntents.Match(Message), text => QuickIntents.Match(text));
        Assert.NotNull(parts);
        Assert.Contains(parts, part => part.Command.Tool == "liste");
        Assert.Contains(parts, part => part.Command.Tool is "hatirlatici" || part.Command.Tool == CompoundCommand.ForModel.Tool);
    }
}

/// <summary>"Dişçi yarın değil perşembe": söylenen zaman düzeltmesi hatırlatma taşımasıdır.</summary>
public class NotThenButThisTests
{
    [Theory]
    [InlineData("ben hep yanlış söylüyorum, dişçi yarın değil perşembe", "dişçi", "perşembe")]
    [InlineData("toplantı 3'te değil 4'te", "toplantı", "4'te")]
    public void MovesTheReminder(string sentence, string what, string when)
    {
        var command = QuickIntents.Match(sentence);
        Assert.Equal("tasi", command?.Arguments.GetValueOrDefault("islem"));
        Assert.Equal(what, command!.Arguments["metin"]);
        Assert.Equal(when, command.Arguments["zaman"]);
    }

    [Fact]
    public void PlainNegationIsNot() => Assert.NotEqual("hatirlatici", QuickIntents.Match("bu kitap güzel değil")?.Tool);
}

/// <summary>"Bunu not al" az önceki cevabı not eder.</summary>
public class PronounNoteTests
{
    [Theory]
    [InlineData("bunu not al", true)]
    [InlineData("şunu notlarıma ekle", true)]
    [InlineData("bunu kaydet", true)]
    [InlineData("süt almayı not al", false)]
    public void Recognises(string text, bool expected) => Assert.Equal(expected, FollowUp.IsPronounNote(text));
}

/// <summary>Süre-oran bilmeceleri düşünülerek cevaplanır.</summary>
public class RateRiddleTests
{
    [Theory]
    [InlineData("3 yumurtayı 5 dakikada haşlıyorsam 6 yumurta kaç dakikada haşlanır", true)]
    [InlineData("5 makine 5 ürünü 5 dakikada yapıyorsa 100 makine 100 ürünü kaç dakikada yapar", true)]
    [InlineData("makarna için 9 dakika tut", false)]
    [InlineData("1450 lira hesabı 4 kişi bölüşürsek kişi başı kaç", false)]
    public void Detects(string question, bool riddle) => Assert.Equal(riddle, AgentPlan.RateRiddle(question));
}

/// <summary>"1 hafta sonra hatırlat": süre sözündeki "sonra" bağlaç değildir; hafta da bir süre birimidir.</summary>
public class WeekLaterTests
{
    [Fact]
    public void WeekIsADuration()
    {
        var now = new DateTime(2026, 11, 30, 11, 0, 0);
        Assert.Equal(now.AddDays(7), TurkishTime.Parse("1 hafta sonra", now));
    }

    [Fact]
    public void DurationThenIsNotASplit()
    {
        const string Sentence = "raporu yapılacaklara ekle ve 1 hafta sonra hatırlat";
        var parts = CompoundCommand.Split(Sentence, QuickIntents.Match(Sentence), text => QuickIntents.Match(text));
        Assert.DoesNotContain(parts ?? [], part => part.Text.Trim() == "hatırlat");
    }
}

/// <summary>"1 hafta sonra hatırlat" saat 1 sanılmaz; "listeye dahil ettim" bir iddiadır.</summary>
public class WeekReminderAndClaimTests
{
    [Fact]
    public void OneWeekLaterIsNotOneOClock() =>
        Assert.NotEqual("1", QuickIntents.Match("1 hafta sonra hatırlat")?.Arguments.GetValueOrDefault("zaman"));

    [Fact]
    public void IncludedIsAClaim() => Assert.True(AgentPlan.ClaimsAction("Market listesine ekmek ve deterjanı dahil ettim."));
}

/// <summary>Aynı mesajda içerik + "bunu kaydet (ve … hatırlat)"; geçen haftanın harcaması.</summary>
public class InlineSaveTests
{
    private static readonly DateTime Now = new(2026, 11, 30, 11, 0, 0);

    [Fact]
    public void SavesTheTextAndRemindsWithIt()
    {
        var commands = FollowUp.InlineSave("toplantı notu: müşteri yeni logo istiyor, bütçe 15 bin, teslim 2 hafta. bunu kaydet ve 1 hafta sonra hatırlat", Now);
        Assert.NotNull(commands);
        Assert.Equal("not", commands[0].Tool);
        Assert.Equal("toplantı notu: müşteri yeni logo istiyor, bütçe 15 bin, teslim 2 hafta", commands[0].Arguments["metin"]);
        Assert.Equal("1 hafta sonra", commands[1].Arguments["zaman"]);
    }

    [Fact]
    public void JustSaving() =>
        Assert.Single(FollowUp.InlineSave("Ayşe'nin yeni adresi Moda caddesi 12 numara. Bunu not al", Now)!);

    [Fact]
    public void UnknownRestGoesTheUsualWay() =>
        Assert.Null(FollowUp.InlineSave("Ayşe'nin yeni adresi Moda caddesi 12 numara. Bunu kaydet ve Ayşe'ye mesaj at", Now));

    [Fact]
    public void LastWeek()
    {
        var (from, to, label) = ExpenseBook.Period("gecen_hafta", Now);
        Assert.Equal(new DateTime(2026, 11, 23), from);
        Assert.Equal(new DateTime(2026, 11, 30), to);
        Assert.Equal("Geçen hafta", label);
    }
}

/// <summary>Açık e-posta taslağı istekleri hızlı yoldan taslak aracına gider.</summary>
public class EmailQuickTests
{
    [Fact]
    public void LongFormalDraft()
    {
        var command = QuickIntents.Match("patronum Ahmet Bey'e yarın izin istediğimi, projenin son durumunu ve dönünce yapacaklarımı anlatan uzun ve resmi bir e-posta taslağı hazırla");
        Assert.Equal("eposta_taslagi", command?.Tool);
        Assert.Equal("patronum Ahmet Bey", command!.Arguments["alici"]);
        Assert.Contains("izin istediğimi", command.Arguments["istek"], StringComparison.Ordinal);
    }

    [Fact]
    public void ShortRequest() => Assert.Equal("eposta_taslagi", QuickIntents.Match("hocama izin isteyen bir mail yaz")?.Tool);
}
