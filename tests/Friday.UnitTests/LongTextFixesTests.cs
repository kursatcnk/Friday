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
