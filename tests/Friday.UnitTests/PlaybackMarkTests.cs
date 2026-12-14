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
    [InlineData("Bu şarkıyı en sevdiğim yere sarar mısın?")]
    [InlineData("Bu şarkının en sevdiğim yerini açar mısın?")]
    [InlineData("Şarkıyı en sevdiğim kısmına geçir")]
    public void FavoritePartIsRecognized(string sentence) => Assert.True(PlaybackMark.IsAsked(sentence));

    [Theory]
    [InlineData("En sevdiğim şarkıyı aç.")]
    [InlineData("Videoyu ileri sar.")]
    [InlineData("En sevdiğim yemek ne?")]
    [InlineData("Sevdiğim yere sar")]
    [InlineData("En sevdiğim yeri anlat")]
    [InlineData("En sevdiğim şarkıyı listeye ekle")]
    [InlineData("")]
    public void OtherSentencesAreNot(string sentence) => Assert.False(PlaybackMark.IsAsked(sentence));

    [Fact]
    public void MarkIsAValidSecureLink()
    {
        Assert.True(Uri.TryCreate(PlaybackMark.Link, UriKind.Absolute, out var uri));
        Assert.Equal(Uri.UriSchemeHttps, uri.Scheme);
        Assert.False(string.IsNullOrEmpty(uri.Query));
        Assert.True(PlaybackMark.Position > TimeSpan.Zero);
    }

    [Theory]
    [InlineData("Chrome", true)]
    [InlineData("MSEdge", true)]
    [InlineData("308046B0AF4A39CB", true)]
    [InlineData("C:\\Program Files\\BraveSoftware\\brave.exe", true)]
    [InlineData("Spotify.exe", false)]
    [InlineData("Microsoft.ZuneMusic_8wekyb3d8bbwe!Microsoft.ZuneMusic", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void BrowserSessionsAreRecognized(string? appId, bool browser) =>
        Assert.Equal(browser, Friday.Infrastructure.NowPlaying.IsBrowser(appId));
}
