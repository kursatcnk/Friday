using Friday.Core;

namespace Friday.UnitTests;

/// <summary>Kronometre: başlar, duraklar, sürer, tur alır, sıfırlanır ve yeniden açılışta kaldığı yerden devam eder.</summary>
public class ChronometerTests
{
    private static readonly DateTime Start = new(2026, 11, 27, 10, 0, 0);

    [Fact]
    public void PausesResumesAndTakesLaps()
    {
        var watch = new Chronometer();
        Assert.False(watch.HasTime(Start));
        Assert.True(watch.Start(Start));
        Assert.False(watch.Start(Start.AddSeconds(5)));

        var first = watch.Lap(Start.AddSeconds(65));
        Assert.Equal(new ChronometerLap(1, TimeSpan.FromSeconds(65), TimeSpan.FromSeconds(65)), first);

        Assert.True(watch.Pause(Start.AddSeconds(90)));
        // Duraklatılmışken süre ilerlemez.
        Assert.Equal(TimeSpan.FromSeconds(90), watch.Elapsed(Start.AddMinutes(10)));
        watch.Start(Start.AddMinutes(10));
        Assert.Equal(TimeSpan.FromSeconds(120), watch.Elapsed(Start.AddMinutes(10).AddSeconds(30)));

        var second = watch.Lap(Start.AddMinutes(10).AddSeconds(30));
        Assert.Equal(new ChronometerLap(2, TimeSpan.FromSeconds(55), TimeSpan.FromSeconds(120)), second);
        Assert.Equal(2, watch.Laps.Count);

        watch.Reset();
        Assert.False(watch.Running);
        Assert.Empty(watch.Laps);
        Assert.Null(watch.Lap(Start.AddMinutes(20)));
    }

    [Fact]
    public void KeepsCountingAcrossARestart()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "friday-chrono-" + Guid.NewGuid().ToString("N"));
        try
        {
            var file = Path.Combine(folder, "chronometer.json");
            var watch = new Chronometer(file);
            watch.Start(Start);
            watch.Lap(Start.AddSeconds(30));

            var reopened = new Chronometer(file);
            Assert.True(reopened.Running);
            Assert.Equal(TimeSpan.FromMinutes(2), reopened.Elapsed(Start.AddMinutes(2)));
            Assert.Single(reopened.Laps);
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
    [InlineData("kronometreyi başlat", "baslat")]
    [InlineData("süre tut", "baslat")]
    [InlineData("kronometreyi duraklat", "durdur")]
    [InlineData("kronometreye devam et", "devam")]
    [InlineData("tur", "tur")]
    [InlineData("tur at", "tur")]
    [InlineData("kronometreyi sıfırla", "sifirla")]
    [InlineData("kronometre kaç oldu", "durum")]
    public void UnderstandsStopwatchCommands(string sentence, string action)
    {
        var command = QuickIntents.Match(sentence);
        Assert.Equal("kronometre", command?.Tool);
        Assert.Equal(action, command!.Arguments["islem"]);
    }

    [Fact]
    public void ShowsOnlyShortLivedRemindersAsCountdowns()
    {
        var now = Start;
        Reminder[] reminders =
        [
            new("a", now.AddMinutes(10), "çay", now.AddMinutes(-5)),
            new("b", now.AddDays(1), "dişçi", now.AddDays(-2)),
            new("c", now.AddHours(2), "toplantı", now.AddDays(-3)),
            new("d", now.AddMinutes(3), "", now.AddMinutes(-1)),
            new("e", now.AddMinutes(30), "su iç", now.AddMinutes(-1)) { Repeat = "gunluk" },
        ];
        Assert.Equal(["d", "a"], Countdowns.Active(reminders, now).Select(item => item.Id));
    }

    [Theory]
    [InlineData("5 dakikalık kronometre başlat", "5")]
    [InlineData("10 dakikalık geri sayım kur", "10")]
    [InlineData("otuz saniyelik sayaç başlat", "0.5")]
    [InlineData("30 saniyelik kronometre başlat", "0.5")]
    [InlineData("30 saniyelik kronometre başladı.", "0.5")]
    [InlineData("30 saniyelik kronometre", "0.5")]
    [InlineData("kronometreyi 30 saniyeye kur", "0.5")]
    [InlineData("kronometre 2 dakika başlat", "2")]
    public void ADurationMakesItATimer(string sentence, string minutes)
    {
        var command = QuickIntents.Match(sentence);
        Assert.Equal("zamanlayici", command?.Tool);
        Assert.Equal(minutes, command!.Arguments["dakika"]);
    }

    [Theory]
    [InlineData("kronometre başladı mı")]
    [InlineData("kronometre başlat")]
    public void WithoutADurationItStaysAStopwatchOrQuestion(string sentence) => Assert.NotEqual("zamanlayici", QuickIntents.Match(sentence)?.Tool);

    /// <summary>Whisper fiilin sonunu yuttuğunda da ("başlat" → "başladı", "durdur" → "durdu") komut anlaşılır.</summary>
    [Theory]
    [InlineData("Kronometreyi başladı.", "baslat")]
    [InlineData("kronometreyi başlar", "baslat")]
    [InlineData("Kronometreyi durdu.", "durdur")]
    public void AClippedVerbIsStillACommand(string sentence, string action)
    {
        var command = QuickIntents.Match(sentence);
        Assert.Equal("kronometre", command?.Tool);
        Assert.Equal(action, command!.Arguments["islem"]);
    }

    [Theory]
    [InlineData("30 saniyelik kronometre başlar", "0.5")]
    public void AClippedVerbStillStartsTheTimer(string sentence, string minutes) => Assert.Equal(minutes, QuickIntents.Match(sentence)?.Arguments["dakika"]);

    [Theory]
    [InlineData("kronometreyi otuz saniye çalıştırır mısın", "0.5")]
    [InlineData("on beş dakika kronometre tutar mısın", "15")]
    [InlineData("bana 45 saniye say", "0.75")]
    public void TheModelsStopwatchBecomesATimerWhenADurationWasSaid(string request, string minutes)
    {
        var call = new ToolCall("kronometre", new Dictionary<string, string> { ["islem"] = "baslat" });
        var timer = ToolRetarget.AsCountdown(call, request);
        Assert.Equal("zamanlayici", timer?.Name);
        Assert.Equal(minutes, timer!.Arguments["dakika"]);
    }

    [Fact]
    public void TheStopwatchStaysWhenNoDurationWasSaid()
    {
        Assert.Null(ToolRetarget.AsCountdown(new ToolCall("kronometre", new Dictionary<string, string> { ["islem"] = "baslat" }), "kronometreyi başlat"));
        Assert.Null(ToolRetarget.AsCountdown(new ToolCall("kronometre", new Dictionary<string, string> { ["islem"] = "durdur" }), "30 saniye sonra durdur"));
    }

    [Fact]
    public void AFinishedTimerShowsWhatItWasFor()
    {
        var start = new DateTime(2026, 12, 7, 19, 6, 49);
        var plain = CountdownAlert.For(new Reminder("a", start.AddSeconds(30), "", start) { IsTimer = true });
        Assert.Equal("Süre doldu", plain.Title);
        Assert.Equal("30 saniye doldu · 19:07", plain.Detail);
        Assert.Equal("Çay", CountdownAlert.For(new Reminder("b", start.AddMinutes(7), "çay", start) { IsTimer = true }).Title);
        // "Beş dakika sonra çayı hatırlat": sesli duyurudaki gibi.
        Assert.Equal("Çayı unutma", CountdownAlert.For(new Reminder("c", start.AddMinutes(5), "çayı", start) { IsTimer = true }).Title);
    }

    [Theory]
    [InlineData("Bu evrağı kapsamlı şekilde incelemeni istiyorum ve bana ne yapmam gerektiğini kısaca anlatmanı istiyorum.")]
    [InlineData("bu ödevi incele, ne yapmam gerekiyor")]
    [InlineData("açtığım pdf ne diyor")]
    public void ADocumentReviewReadsTheDocument(string sentence) => Assert.Equal("onumdeki", QuickIntents.Match(sentence)?.Tool);
}
