using Friday.Core;

namespace Friday.UnitTests;

/// <summary>"Dün öğleden sonra ne yapıyordum": zaman aralığı, saatlik kayıt ve yönlendirme.</summary>
public class TimelineTests
{
    private static readonly DateTime Now = new(2026, 11, 29, 16, 30, 0); // pazar

    [Theory]
    [InlineData("dün öğleden sonra", "2026-11-28 12:00", "2026-11-28 18:00", "dün öğleden sonra")]
    [InlineData("bu sabah", "2026-11-29 06:00", "2026-11-29 12:00", "bu sabah")]
    [InlineData("salı akşamı", "2026-11-24 18:00", "2026-11-24 23:00", "salı akşam")]
    [InlineData("bugün saat 3 civarında", "2026-11-29 14:00", "2026-11-29 16:00", "bugün saat 15.00 civarında")]
    [InlineData("dün akşam saat 8 gibi", "2026-11-28 19:00", "2026-11-28 21:00", "dün saat 20.00 civarında")]
    public void ParsesTimeWindows(string said, string from, string to, string spoken)
    {
        var window = TimeWindow.Parse(said, Now);
        Assert.NotNull(window);
        Assert.Equal(DateTime.Parse(from, System.Globalization.CultureInfo.InvariantCulture), window.From);
        Assert.Equal(DateTime.Parse(to, System.Globalization.CultureInfo.InvariantCulture), window.To);
        Assert.Equal(spoken, window.Spoken);
    }

    [Fact]
    public void AWindowStillGoingEndsNow()
    {
        var window = TimeWindow.Parse("bu öğleden sonra", Now);
        Assert.Equal(Now, window?.To);
    }

    [Theory]
    [InlineData("dün")]
    [InlineData("bu akşam")] // henüz gelmedi
    [InlineData("geçen yıl")]
    public void OnlyPastPartsOfADayAreWindows(string said) => Assert.Null(TimeWindow.Parse(said, Now));

    [Fact]
    public void SumsAppsByHour()
    {
        var log = new HourlyActivity();
        log.Add(new DateTime(2026, 11, 28, 13, 5, 0), "Visual Studio", 3000);
        log.Add(new DateTime(2026, 11, 28, 14, 10, 0), "Chrome", 600);
        log.Add(new DateTime(2026, 11, 28, 15, 0, 0), "Visual Studio", 1200);
        log.Add(new DateTime(2026, 11, 28, 20, 0, 0), "YouTube", 1800);
        var afternoon = log.Between(new DateTime(2026, 11, 28, 12, 0, 0), new DateTime(2026, 11, 28, 18, 0, 0));
        Assert.Equal(("Visual Studio", 4200), afternoon[0]);
        Assert.Equal(("Chrome", 600), afternoon[1]);
        Assert.Equal(2, afternoon.Count);
        Assert.Equal(afternoon, HourlyActivity.FromJson(log.ToJson()).Between(new DateTime(2026, 11, 28, 12, 0, 0), new DateTime(2026, 11, 28, 18, 0, 0)));
    }

    [Theory]
    [InlineData("dün öğleden sonra ne yapıyordum", "dün öğleden sonra")]
    [InlineData("dün akşam neye bakıyordum", "dün akşam")]
    [InlineData("dün saat 3 civarında hangi programdaydım", "dün saat 3 civarında")]
    public void AsksTheTimeline(string sentence, string when)
    {
        var command = QuickIntents.Match(sentence);
        Assert.Equal("zaman_tuneli", command?.Tool);
        Assert.Equal(when, command!.Arguments["zaman"]);
    }

    [Fact]
    public void AWholeDayIsStillTheDayStory() => Assert.Equal("o_gun", QuickIntents.Match("dün ne yaptım")?.Tool);
}
