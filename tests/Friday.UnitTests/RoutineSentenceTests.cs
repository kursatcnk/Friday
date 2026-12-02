using Friday.Core;

namespace Friday.UnitTests;

/// <summary>Tek cümleden kurulan rutinler: zaman, adımlar ve anlaşılmayan cümlelerin rutin sayılmaması.</summary>
public class RoutineSentenceTests
{
    [Fact]
    public void MorningBriefingOnStart()
    {
        var plan = RoutineSentence.Parse("her sabah bilgisayarı açınca havayı, takvimi ve hatırlatmaları söyle");
        Assert.NotNull(plan);
        Assert.Equal("acilis", plan.Schedule);
        Assert.Equal(["ozet"], plan.Steps);
    }

    [Fact]
    public void WeekdayMorningWithApps()
    {
        var plan = RoutineSentence.Parse("hafta içi her gün 9'da Spotify'ı aç, sesi 30 yap ve günün özetini oku");
        Assert.NotNull(plan);
        Assert.Equal("09:00 haftaici", plan.Schedule);
        Assert.Equal(["uygulama:Spotify", "ses:30", "ozet"], plan.Steps);
        Assert.Equal("sabah rutini", plan.Name);
    }

    [Fact]
    public void EveningQuiet()
    {
        var plan = RoutineSentence.Parse("her akşam 10'da sessize al ve iyi geceler de");
        Assert.NotNull(plan);
        Assert.Equal("22:00 hergun", plan.Schedule);
        Assert.Equal(["sessiz:60", "soyle:İyi geceler"], plan.Steps);
    }

    [Fact]
    public void BackAtTheComputer() =>
        Assert.Equal("donus", RoutineSentence.Parse("bilgisayara dönünce hatırlatmaları söyle")?.Schedule);

    [Theory]
    [InlineData("her sabah 9'da vitaminimi içmeyi hatırlat")]
    [InlineData("her sabah bilgisayarı açınca bana bir fıkra uydur ve dünyayı kurtar")]
    [InlineData("yarın 9'da Spotify'ı aç")]
    public void NotARoutine(string sentence) => Assert.Null(RoutineSentence.Parse(sentence));

    [Fact]
    public void QuickPathCreatesIt() =>
        Assert.Equal("rutin_olustur", QuickIntents.Match("her sabah bilgisayarı açınca havayı, takvimi ve hatırlatmaları söyle")?.Tool);
}
