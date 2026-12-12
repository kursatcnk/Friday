using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Friday.Core;
using Friday.Infrastructure;

namespace Friday.Bench;

/// <summary>
/// Konuşma tanıma ölçümü: Türkçe cümleler iki Piper sesiyle okutulur, temiz ve gürültülü (10 dB SNR) hâlleri Friday'in
/// Whisper'ına (GPU) verilir; kelime hata oranı (WER) Friday'in ipucuyla ve ipucusuz (altyazı modu) ayrı ayrı ölçülür.
/// Sentetik ses gerçek mikrofondan kolaydır; sayılar karşılaştırma içindir, mutlak doğruluk iddiası değildir.
/// Kullanım: --wer cumleler.jsonl  (satırlar {"text": "..."}; Friday'in D:\Friday\models içindeki modelleri kullanılır)
/// </summary>
internal static class WerEval
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    /// <param name="prompt">Verilirse "ipuculu" ölçüm bu ipucuyla yapılır (bkz. --hearing-prompt); yoksa varsayılan ipucu.</param>
    public static async Task<int> RunAsync(string file, string? prompt = null)
    {
        var sentences = File.ReadLines(file).Where(line => line.Trim().Length > 0).Select(line => JsonNode.Parse(line)!["text"]!.GetValue<string>()).ToList();
        var paths = new FridayPaths(@"D:\Friday");
        var settings = new FridaySettings();
        using var whisper = new WhisperTranscriber();
        whisper.Configure(paths.ResolveWhisperModel(settings.WhisperModelPath), settings);
        await whisper.EnsureLoadedAsync(CancellationToken.None);
        if (prompt is { Length: > 0 })
        {
            await whisper.SetPromptAsync(prompt);
        }
        Console.WriteLine($"Whisper: {whisper.RuntimeLabel} · ipucu: {whisper.Prompt}");

        var voices = Directory.GetFiles(paths.Models + @"\piper", "tr_TR-*.onnx").Order(StringComparer.Ordinal).ToList();
        var results = new JsonArray();
        var random = new Random(11);
        double audioSeconds = 0, workSeconds = 0;
        foreach (var voice in voices)
        {
            using var piper = new PiperSynthesizer(paths.PiperExe, voice, 1.0);
            var voiceName = Path.GetFileNameWithoutExtension(voice).Replace("tr_TR-", "", StringComparison.Ordinal);
            foreach (var noisy in (bool[])[false, true])
            {
                int hintErrors = 0, plainErrors = 0, words = 0, intentMisses = 0, repairedMisses = 0;
                foreach (var sentence in sentences)
                {
                    var pcm = await piper.SynthesizeAsync(sentence, CancellationToken.None);
                    var audio = Resample(pcm, piper.SampleRate);
                    if (noisy)
                    {
                        AddNoise(audio, random, snrDb: 10);
                    }

                    var reference = Words(sentence);
                    var clock = Stopwatch.StartNew();
                    var withHint = await whisper.TranscribeAsync(audio, CancellationToken.None);
                    workSeconds += clock.Elapsed.TotalSeconds;
                    audioSeconds += audio.Length / 16000.0;
                    var (plain, _) = await whisper.TranscribeCaptionAsync(audio, "tr", CancellationToken.None);
                    var hintMiss = Distance(reference, Words(withHint));
                    var plainMiss = Distance(reference, Words(plain));
                    if (hintMiss > plainMiss)
                    {
                        Console.WriteLine($"  ipucu bozdu: \"{sentence}\" → \"{withHint.Trim()}\" (ipucusuz: \"{plain.Trim()}\")");
                    }

                    // Yazıya dökülen cümle aynı hızlı komuta gidiyor mu? Gitmiyorsa sesle sorulduğunda başka bir iş yapılır
                    // (ör. "masal üstündeki pdf" dosya bulmaya değil modele gider).
                    var wanted = QuickIntents.Match(sentence)?.Tool ?? "model";
                    var heard = QuickIntents.Match(withHint.Trim())?.Tool ?? "model";
                    // Friday'in yaptığı gibi bilinen tanıma hataları onarılınca (bkz. HearingRepair).
                    var understood = HearingRepair.Understand(withHint.Trim(), text => QuickIntents.Match(text)).Command?.Tool ?? "model";
                    if (wanted != heard)
                    {
                        intentMisses++;
                        Console.WriteLine($"  niyet değişti ({voiceName}, {(noisy ? "gürültülü" : "temiz")}): \"{sentence}\" → \"{withHint.Trim()}\" ({wanted} → {heard}{(understood == wanted ? ", onarımla doğru" : "")})");
                    }

                    if (wanted != understood)
                    {
                        repairedMisses++;
                    }

                    hintErrors += hintMiss;
                    plainErrors += plainMiss;
                    words += reference.Length;
                }

                var row = new JsonObject
                {
                    ["ses"] = voiceName,
                    ["gurultu"] = noisy ? "10 dB" : "temiz",
                    ["kelime"] = words,
                    ["wer_ipuculu"] = Math.Round((double)hintErrors / words, 4),
                    ["wer_ipucusuz"] = Math.Round((double)plainErrors / words, 4),
                    ["niyet_kacan"] = intentMisses,
                    ["niyet_kacan_onarimla"] = repairedMisses,
                };
                results.Add(row);
                Console.WriteLine($"{voiceName,-12} {(noisy ? "gürültülü" : "temiz"),-10} WER ipuculu %{100.0 * hintErrors / words:0.0} · ipucusuz %{100.0 * plainErrors / words:0.0} ({words} kelime) · niyeti kaçan {intentMisses}/{sentences.Count}, onarımla {repairedMisses}");
            }
        }

        var summary = new JsonObject
        {
            ["calisma"] = whisper.RuntimeLabel,
            ["gercek_zaman_carpani"] = Math.Round(workSeconds / Math.Max(0.001, audioSeconds), 3),
            ["cumle"] = sentences.Count,
            ["sonuclar"] = results,
        };
        Console.WriteLine($"Gerçek zaman çarpanı: {workSeconds / audioSeconds:0.000} (1 sn ses {1000 * workSeconds / audioSeconds:0} ms'de yazıya dökülüyor)");
        Console.WriteLine("JSON " + summary.ToJsonString(new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
        return 0;
    }

    /// <summary>Küçük harf, noktalama yok; rakamlar Türkçe okunuşuna çevrilir ("25" ile "yirmi beş" aynı sayılır).</summary>
    internal static string[] Words(string text) =>
        IntentModel.Normalize(SpokenText.Clean(text)).Split(' ', StringSplitOptions.RemoveEmptyEntries);

    internal static int Distance(string[] reference, string[] hypothesis)
    {
        var previous = Enumerable.Range(0, hypothesis.Length + 1).ToArray();
        for (var i = 1; i <= reference.Length; i++)
        {
            var current = new int[hypothesis.Length + 1];
            current[0] = i;
            for (var j = 1; j <= hypothesis.Length; j++)
            {
                current[j] = Math.Min(Math.Min(previous[j] + 1, current[j - 1] + 1), previous[j - 1] + (reference[i - 1] == hypothesis[j - 1] ? 0 : 1));
            }

            previous = current;
        }

        return previous[hypothesis.Length];
    }

    private static float[] Resample(byte[] pcm, int rate)
    {
        var count = pcm.Length / 2;
        var source = new float[count];
        for (var index = 0; index < count; index++)
        {
            source[index] = BitConverter.ToInt16(pcm, index * 2) / 32768f;
        }

        var length = (int)((long)count * 16000 / rate);
        var output = new float[length + 8000];
        for (var index = 0; index < length; index++)
        {
            var position = index * (double)rate / 16000;
            var left = (int)position;
            var right = Math.Min(left + 1, count - 1);
            var fraction = (float)(position - left);
            output[index + 4000] = (source[left] * (1 - fraction)) + (source[right] * fraction);
        }

        return output;
    }

    private static void AddNoise(float[] audio, Random random, double snrDb)
    {
        var power = audio.Average(sample => (double)sample * sample);
        var noise = Math.Sqrt(power / Math.Pow(10, snrDb / 10)) * Math.Sqrt(3);
        for (var index = 0; index < audio.Length; index++)
        {
            audio[index] = Math.Clamp(audio[index] + (float)(((random.NextDouble() * 2) - 1) * noise), -1f, 1f);
        }
    }
}
