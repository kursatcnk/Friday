using Friday.Core;

namespace Friday.UnitTests;

/// <summary>
/// Canlı altyazı: ses bölütleme, yeniden örnekleme, Whisper çıktısını temizleme, çeviri yönü, döküm ve sesli komutlar.
/// Gerçek ses aygıtı (bilgisayar sesi / mikrofon) testte açılmaz.
/// </summary>
public class LiveCaptionsTests
{
    private const int Rate = 16_000;

    private static float[] Tone(double seconds, float amplitude = 0.2f) =>
        [.. Enumerable.Range(0, (int)(Rate * seconds)).Select(index => amplitude * (float)Math.Sin(index * 2 * Math.PI * 220 / Rate))];

    private static float[] Silence(double seconds) => new float[(int)(Rate * seconds)];

    [Fact]
    public void CutsWhenSpeechEnds()
    {
        var segmenter = new CaptionSegmenter();
        Assert.Empty(segmenter.Push(Silence(0.5)));
        Assert.Empty(segmenter.Push(Tone(1.5)));
        var chunk = Assert.Single(segmenter.Push(Silence(0.8)));
        Assert.InRange(chunk.Length, Rate * 1.5, Rate * 2.6);
    }

    [Fact]
    public void InterpreterWaitsLongerSoSentencesStayWhole()
    {
        // "Go straight… and turn left": cümle ortasındaki 0,7 sn'lik duraklama altyazıyı böler, tercümanı bölmez.
        var captions = new CaptionSegmenter();
        var interpreter = new CaptionSegmenter(silenceToCut: CaptionSegmenter.ConversationSilenceToCut);
        var said = Tone(1.2).Concat(Silence(0.7)).Concat(Tone(1.2)).Concat(Silence(1.2)).ToArray();
        Assert.Equal(2, captions.Push(said).Count);
        var whole = Assert.Single(interpreter.Push(said));
        Assert.True(whole.Length >= Rate * 3.0);
    }

    [Fact]
    public void IgnoresSilenceAndClicks()
    {
        var segmenter = new CaptionSegmenter();
        Assert.Empty(segmenter.Push(Silence(10)));
        Assert.Empty(segmenter.Push(Tone(0.1)));
        Assert.Empty(segmenter.Push(Silence(10)));
        Assert.Null(segmenter.Flush());
    }

    [Fact]
    public void LongSpeechIsCutBeforeMaxLength()
    {
        var segmenter = new CaptionSegmenter();
        var chunks = segmenter.Push(Tone(20)).ToList();
        Assert.True(chunks.Count >= 2);
        Assert.All(chunks, chunk => Assert.True(chunk.Length <= Rate * CaptionSegmenter.MaxSeconds));
        Assert.NotNull(segmenter.Flush());
    }

    [Fact]
    public void LongSpeechIsCutAtAPause()
    {
        var segmenter = new CaptionSegmenter();
        // 5,8 sn konuşma, 0,2 sn kısa duraklama (kesmeye yetmez), sonra yine konuşma: kesim duraklamada olmalı.
        var audio = Tone(5.8).Concat(Silence(0.2)).Concat(Tone(3)).ToArray();
        var first = segmenter.Push(audio)[0];
        Assert.InRange(first.Length, (int)(Rate * 5.8), (int)(Rate * 6.0));
    }

    [Fact]
    public void ResamplesStereo48kToMono16k()
    {
        var resampler = new AudioResampler(48_000, 2);
        var input = new float[48_000 * 2];
        Array.Fill(input, 0.5f);
        var output = resampler.Process(input);
        Assert.InRange(output.Length, 15_999, 16_001);
        Assert.All(output, sample => Assert.Equal(0.5f, sample, 3));
    }

    [Fact]
    public void ResamplesAcrossBuffers()
    {
        var resampler = new AudioResampler(44_100, 1);
        var total = 0;
        for (var index = 0; index < 10; index++)
        {
            total += resampler.Process(new float[4410]).Length;
        }

        Assert.InRange(total, 15_999, 16_001);
    }

    [Theory]
    [InlineData("[Müzik]", "")]
    [InlineData("(alkış) Merhaba arkadaşlar", "Merhaba arkadaşlar")]
    [InlineData("♪ ♪", "")]
    [InlineData("Altyazı M.K.", "")]
    [InlineData("Thanks for watching!", "")]
    [InlineData(" you", "")]
    [InlineData("İzlediğiniz için teşekkürler.", "")]
    [InlineData("So today we will talk about photosynthesis.", "So today we will talk about photosynthesis.")]
    [InlineData("Teşekkürler, şimdi ikinci konuya geçelim.", "Teşekkürler, şimdi ikinci konuya geçelim.")]
    public void CleansWhisperOutput(string raw, string expected) => Assert.Equal(expected, CaptionText.Clean(raw));

    [Theory]
    [InlineData(CaptionTranslation.ToTurkish, "en", "tr")]
    [InlineData(CaptionTranslation.ToTurkish, "de", "tr")]
    [InlineData(CaptionTranslation.ToTurkish, "tr", null)]
    [InlineData(CaptionTranslation.ToTurkish, "", "tr")]
    [InlineData(CaptionTranslation.ToEnglish, "tr", "en")]
    [InlineData(CaptionTranslation.ToEnglish, "en", null)]
    [InlineData(CaptionTranslation.None, "en", null)]
    public void DecidesTranslation(CaptionTranslation mode, string detected, string? target) =>
        Assert.Equal(target, CaptionText.Target(mode, detected));

    [Theory]
    [InlineData("SATIR: Bugün fotosentezi konuşacağız.", "Bugün fotosentezi konuşacağız.")]
    [InlineData("\"Bugün fotosentezi konuşacağız.\"", "Bugün fotosentezi konuşacağız.")]
    [InlineData("BAĞLAM: önceki\nSATIR: Sonraki cümle.", "Sonraki cümle.")]
    [InlineData("Line: We will start now.", "We will start now.")]
    public void ReadsTranslation(string answer, string expected) => Assert.Equal(expected, CaptionText.TranslationOutput(answer));

    [Fact]
    public void TranslationInputCarriesContext()
    {
        Assert.Equal("SATIR: hello", CaptionText.TranslationInput("hello", ""));
        Assert.Equal("BAĞLAM: so\nSATIR: hello", CaptionText.TranslationInput("hello", "so"));
    }

    [Fact]
    public void TailKeepsTheNewestWords()
    {
        var text = string.Join(' ', Enumerable.Repeat("kelime", 40)) + " son";
        var tail = CaptionText.Tail(text, 50);
        Assert.StartsWith("…", tail, StringComparison.Ordinal);
        Assert.EndsWith("son", tail, StringComparison.Ordinal);
        Assert.True(tail.Length <= 51);
        Assert.Equal("kısa", CaptionText.Tail("kısa", 50));
    }

    [Fact]
    public void TranscriptDropsRepeatsAndKeepsTranslations()
    {
        var transcript = new CaptionTranscript();
        var at = new DateTime(2026, 12, 2, 14, 5, 12);
        var first = transcript.Add("Hello everyone.", "en", at, pending: true)!;
        Assert.True(first.Pending);
        Assert.Null(transcript.Add("hello, everyone", "en", at, pending: true));
        var second = transcript.Add("Let's begin.", "en", at.AddSeconds(4), pending: true)!;
        Assert.Equal("Hello everyone.", transcript.Before(second.Id));
        var translated = transcript.Translate(first.Id, "Herkese merhaba.")!;
        Assert.False(translated.Pending);
        Assert.Equal(2, transcript.Count);
        var text = transcript.ToText("Canlı altyazı");
        Assert.Contains("[14:05:12] Hello everyone.", text, StringComparison.Ordinal);
        Assert.Contains("→ Herkese merhaba.", text, StringComparison.Ordinal);
        transcript.Clear(at);
        Assert.Equal(0, transcript.Count);
        Assert.Null(transcript.Translate(first.Id, "x"));
    }

    [Theory]
    [InlineData("canlı altyazı aç", "ac", "", "")]
    [InlineData("canlı altyazı", "ac", "", "")]
    [InlineData("Friday, bu videoya Türkçe altyazı aç", "ac", "", "turkce")]
    [InlineData("İngilizce videoya altyazı açar mısın", "ac", "", "")]
    [InlineData("konuşmamı İngilizce altyazıya çevir", "ac", "mikrofon", "ingilizce")]
    [InlineData("mikrofondan altyazı başlat", "ac", "mikrofon", "")]
    [InlineData("çevirmeden altyazı aç", "ac", "", "yok")]
    [InlineData("canlı çeviriyi aç", "ac", "", "turkce")]
    [InlineData("toplantıyı canlı çevir", "ac", "", "turkce")]
    [InlineData("altyazıyı kapat", "kapat", "", "")]
    [InlineData("canlı altyazıyı durdur", "kapat", "", "")]
    [InlineData("altyazıyı kaydet", "kaydet", "", "")]
    [InlineData("altyazı dökümünü not al", "kaydet", "", "")]
    public void RecognisesCaptionCommands(string sentence, string action, string source, string translation)
    {
        var command = QuickIntents.Match(sentence);
        Assert.Equal("canli_altyazi", command?.Tool);
        Assert.Equal(action, command!.Arguments["islem"]);
        Assert.Equal(source, command.Arguments.GetValueOrDefault("kaynak") ?? "");
        Assert.Equal(translation, command.Arguments.GetValueOrDefault("ceviri") ?? "");
    }

    [Theory]
    [InlineData("linguaflow ile altyazı aç")]
    [InlineData("youtube'da altyazı nasıl açılır")]
    [InlineData("altyazı ne demek")]
    [InlineData("bu sayfayı türkçeye çevir")]
    public void LeavesOtherRequestsAlone(string sentence) => Assert.NotEqual("canli_altyazi", QuickIntents.Match(sentence)?.Tool);
}
