using Friday.Core;

namespace Friday.UnitTests;

/// <summary>Devam dinlemesinde duyulanın soru sayılıp sayılmayacağı (canlı kayıttaki örneklerle).</summary>
public sealed class FollowUpFilterTests
{
    [Theory]
    [InlineData("Hey Friday.")]
    [InlineData("hey friday")]
    [InlineData("Friday?")]
    [InlineData("  Hey, Fraiday! ")]
    [InlineData("Merhaba Friday.")]
    public void WakePhraseAloneIsNotAQuestion(string heard) => Assert.True(FollowUpFilter.IsWakeOnly(heard));

    [Theory]
    [InlineData("Hey Friday, saat kaç?")]
    [InlineData("Friday nasılsın")]
    [InlineData("Nasılsın?")]
    public void QuestionsAreKept(string heard) => Assert.False(FollowUpFilter.IsWakeOnly(heard));

    [Theory]
    [InlineData("Sald.")]
    [InlineData("Hmm.")]
    [InlineData("...")]
    [InlineData("Ah")]
    public void StrayWordsAreNoise(string heard) => Assert.True(FollowUpFilter.IsStray(heard));

    [Theory]
    [InlineData("Evet.")]
    [InlineData("Hayır")]
    [InlineData("Tamam!")]
    [InlineData("İyiyim, sağ ol.")]
    [InlineData("Teşekkürler")]
    [InlineData("5")]
    [InlineData("Nasılsın?")]
    public void RealRepliesAreKept(string heard) => Assert.False(FollowUpFilter.IsStray(heard));
}
