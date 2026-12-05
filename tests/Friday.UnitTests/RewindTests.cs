using Friday.Core;

namespace Friday.UnitTests;

/// <summary>Geri sar: bilgisayardan az önce duyulanı soran sözler ve son iki dakikayı tutan tampon (bkz. Rewind).</summary>
public sealed class RewindTests
{
    [Theory]
    [InlineData("Videoda az önce ne dedi?", 30)]
    [InlineData("Adam demin ne söyledi?", 30)]
    [InlineData("Kaçırdım, ne dedi?", 30)]
    [InlineData("Son 1 dakikayı özetle", 60)]
    [InlineData("son bir dakikada videoda ne anlattı", 60)]
    [InlineData("Videonun son 45 saniyesinde ne dedi", 45)]
    [InlineData("az önce söylediğini Türkçe çevir", 30)]
    [InlineData("Videoda ne anlatıyor, özetle", 30)]
    [InlineData("Son iki dakikada hoca ne anlattı?", 120)]
    public void HearsRewindRequests(string question, int seconds) => Assert.Equal(seconds, Rewind.Asked(question));

    [Theory]
    [InlineData("Az önce ne dedim?")]
    [InlineData("Sen ne dedin?")]
    [InlineData("Tekrar et")]
    [InlineData("Bu metni özetle")]
    [InlineData("Saat kaç?")]
    [InlineData("YouTube'da kedi videosu aç")]
    public void LeavesOtherRequestsAlone(string question) => Assert.Null(Rewind.Asked(question));

    [Theory]
    [InlineData("Videoda az önce ne dedi?")]
    [InlineData("Son 1 dakikayı özetle")]
    [InlineData("Kaçırdım, ne dedi?")]
    public void RewindRequestsAreNotQuickCommands(string question) => Assert.Null(QuickIntents.Match(question));

    [Fact]
    public void RingKeepsOnlyTheNewestSamples()
    {
        var ring = new AudioRing(5);
        ring.Write([1, 2, 3]);
        ring.Write([4, 5, 6, 7]);
        Assert.Equal([3f, 4, 5, 6, 7], ring.Last(10));
        Assert.Equal([6f, 7], ring.Last(2));
        ring.WriteSilence(2);
        Assert.Equal([5f, 6, 7, 0, 0], ring.Last(5));
    }

    [Fact]
    public void ReportsSilenceAndLanguage()
    {
        Assert.Contains("anlaşılır bir konuşma gelmedi", Rewind.Result(30, "en", " "));
        Assert.Equal("Bilgisayardan son 30 saniyede duyulan konuşma (İngilizce): Hello there.", Rewind.Result(30, "en", "Hello there."));
        Assert.True(Rewind.Loudness([0.5f, -0.5f]) > 0.4);
    }
}
