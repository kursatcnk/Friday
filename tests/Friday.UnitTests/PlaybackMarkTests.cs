using Friday.Core;

namespace Friday.UnitTests;

public sealed class PlaybackMarkTests
{
    [Theory]
    [InlineData("En sevdiğim yere sar.")]
    [InlineData("Friday, en sevdiğim kısma geç.")]
    [InlineData("Hey Friday en sevdiğim yere sar")]
    [InlineData("Şarkıyı en sevdiğim yere sarar mısın?")]
    [InlineData("En sevdiğim yeri aç.")]
    [InlineData("En sevdiğim kısmı çal Friday")]
    public void FavoritePartIsRecognized(string sentence) => Assert.True(PlaybackMark.IsAsked(sentence));

    [Theory]
    [InlineData("En sevdiğim şarkıyı aç.")]
    [InlineData("Videoyu ileri sar.")]
    [InlineData("En sevdiğim yemek ne?")]
    [InlineData("Sevdiğim yere sar")]
    [InlineData("")]
    public void OtherSentencesAreNot(string sentence) => Assert.False(PlaybackMark.IsAsked(sentence));

    [Fact]
    public void MarkIsAValidSecureLink()
    {
        Assert.True(Uri.TryCreate(PlaybackMark.Link, UriKind.Absolute, out var uri));
        Assert.Equal(Uri.UriSchemeHttps, uri.Scheme);
        Assert.False(string.IsNullOrEmpty(uri.Query));
    }
}
