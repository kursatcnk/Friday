using Friday.Core;

namespace Friday.UnitTests;

/// <summary>Spotify denince Spotify: eskiden "Spotify'da X şarkısını aç" YouTube'da video açıyordu.</summary>
public sealed class SpotifyIntentTests
{
    [Theory]
    [InlineData("Spotify'da Open Hearts şarkısını açar mısın?", "open hearts")]
    [InlineData("Open Hearts'ı Spotify'dan çal.", "open hearts")]
    [InlineData("Spotify'dan Tarkan çal", "tarkan")]
    [InlineData("Spotify üzerinden Blinding Lights açar mısın", "blinding lights")]
    [InlineData("Spotify üzerinden şarkı açar mısın?", "")]
    [InlineData("Spotify'dan müzik çal.", "")]
    [InlineData("Spotify'da bir şarkı aç", "")]
    public void SpotifyRequestsGoToSpotify(string sentence, string song)
    {
        var command = QuickIntents.Match(sentence);
        Assert.NotNull(command);
        Assert.Equal("spotify_cal", command.Tool);
        Assert.Equal(song, command.Arguments.TryGetValue("arama", out var value) ? value : "");
    }

    [Theory]
    [InlineData("YouTube'da Open Hearts aç", "video_ac")]
    [InlineData("Open Hearts şarkısını aç", "video_ac")]
    [InlineData("Spotify'ı aç", "uygulama_ac")]
    public void OtherRequestsKeepTheirPath(string sentence, string tool) =>
        Assert.Equal(tool, QuickIntents.Match(sentence)?.Tool);
}
