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
