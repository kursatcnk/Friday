using Friday.Core;

namespace Friday.UnitTests;

/// <summary>Sesli okuma: cümlelere bölme, bloklar ve komutlar.</summary>
public class ReadAloudTests
{
    [Fact]
    public void SplitsAndDropsPageNumbers()
    {
        var sentences = ReadAloud.Sentences("Yenilenebilir enerji hızla büyüdü. Kurulu güç yüzde 27'ye ulaştı!\n\n3\n\nYatırımlar sürüyor.");
        Assert.Equal(["Yenilenebilir enerji hızla büyüdü.", "Kurulu güç yüzde 27'ye ulaştı!", "Yatırımlar sürüyor."], sentences);
    }

    [Fact]
    public void BlocksStayAroundAMinute()
    {
        var sentences = Enumerable.Repeat("Bu cümle yaklaşık elli harf uzunluğunda bir örnek cümledir.", 40).ToList();
        var first = ReadAloud.Block(sentences, 0);
        Assert.InRange(first.Sum(sentence => sentence.Length), 1, ReadAloud.BlockCharacters);
        Assert.Equal(sentences.Count - first.Count, sentences.Count - ReadAloud.Block(sentences, 0).Count);
        Assert.NotEmpty(ReadAloud.Block(sentences, first.Count));
    }

    [Theory]
    [InlineData("bu makaleyi bana oku", "basla")]
    [InlineData("bu sayfayı sesli oku", "basla")]
    [InlineData("okumaya devam", "devam")]
    public void Commands(string sentence, string action) => Assert.Equal(action, QuickIntents.Match(sentence)?.Arguments.GetValueOrDefault("islem"));

    [Theory]
    [InlineData("son notumu oku")]
    [InlineData("devam et")]
    public void OthersKeepTheirMeaning(string sentence) => Assert.NotEqual("sesli_oku", QuickIntents.Match(sentence)?.Tool);
}
