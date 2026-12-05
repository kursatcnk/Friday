using Friday.Core;

namespace Friday.UnitTests;

/// <summary>Fısıltı algılama (bkz. Whispering): perdeli konuşma oranına bakılır, ses yüksekliğine değil.</summary>
public sealed class WhisperingTests
{
    private const int Rate = 16_000;

    /// <summary>Konuşmaya benzer: hece hece açılıp kapanan bir ses; perdeli (harmonikli) ya da gürültü (fısıltı).</summary>
    private static float[] Speech(bool voiced, float level, int seconds = 2)
    {
        var random = new Random(7);
        var audio = new float[Rate * seconds];
        for (var index = 0; index < audio.Length; index++)
        {
            var syllable = (index / (Rate / 5)) % 2 == 0 ? 1f : 0.02f;
            var time = index / (double)Rate;
            var source = voiced
                ? Math.Sin(2 * Math.PI * 140 * time) + (0.5 * Math.Sin(2 * Math.PI * 280 * time)) + (0.3 * Math.Sin(2 * Math.PI * 420 * time))
                : (random.NextDouble() * 2) - 1;
            audio[index] = (float)(source * syllable * level) + (float)((random.NextDouble() - 0.5) * 0.0005);
        }

        return audio;
    }

    [Theory]
    [InlineData(0.5f)]
    [InlineData(0.02f)]
    public void NormalSpeechIsNotAWhisperAtAnyLevel(float level) => Assert.False(Whispering.Detect(Speech(voiced: true, level)));

    [Theory]
    [InlineData(0.5f)]
    [InlineData(0.02f)]
    public void BreathyNoiseIsAWhisperAtAnyLevel(float level) => Assert.True(Whispering.Detect(Speech(voiced: false, level)));

    [Fact]
    public void SilenceOrAShortClipDecidesNothing()
    {
        Assert.Null(Whispering.VoicedShare(new float[Rate]));
        Assert.Null(Whispering.VoicedShare(new float[100]));
        Assert.False(Whispering.Detect(new float[Rate]));
    }
}
