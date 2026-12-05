namespace Friday.Core;

/// <summary>
/// Fısıltı algılama: fısıltıda ses telleri titreşmez, konuşmanın neredeyse hiçbir anı perdeli (periyodik) değildir. Ses
/// yüksekliğine bakılmaz (mikrofon kazancı ve SteelSeries Sonar gibi otomatik seviye ayarı onu bozar); konuşma olan
/// çerçevelerin kaçında perde bulunduğuna bakılır. Normal konuşmada bu oran %66–100 ölçüldü; fısıltıda çok daha düşüktür.
/// Fısıldayan kullanıcıya Friday kısık sesle cevap verir (gece, kütüphane, uyuyan biri).
/// </summary>
public static class Whispering
{
    private const int Frame = 480; // 30 ms, 16 kHz

    /// <summary>Kaydın fısıltı olup olmadığı; çok kısa ya da sessiz kayıtta false.</summary>
    public static bool Detect(ReadOnlySpan<float> audio, int sampleRate = 16_000) => VoicedShare(audio, sampleRate) is { } share && share < Threshold;

    /// <summary>Bu orandan az perdeli konuşma fısıltı sayılır (ölçüm: normal konuşma %66–100).</summary>
    public const double Threshold = 0.25;

    /// <summary>Konuşma çerçevelerinden perdeli olanların oranı; değerlendirmeye yetecek konuşma yoksa null.</summary>
    public static double? VoicedShare(ReadOnlySpan<float> audio, int sampleRate = 16_000)
    {
        var frames = audio.Length / Frame;
        if (frames < 10)
        {
            return null;
        }

        // Konuşma çerçevesi: kaydın en gürültülü çerçevelerinin enerjisine göre (göreli eşik, kazançtan bağımsız).
        var energies = new double[frames];
        for (var index = 0; index < frames; index++)
        {
            energies[index] = Energy(audio.Slice(index * Frame, Frame));
        }

        var sorted = energies.Order().ToArray();
        var loud = sorted[(int)(frames * 0.9)];
        var floor = sorted[(int)(frames * 0.1)];
        if (loud < 1e-7 || loud < floor * 4)
        {
            return null;
        }

        var threshold = Math.Max(floor * 3, loud * 0.1);
        var minLag = sampleRate / 400;
        var maxLag = sampleRate / 70;
        int speech = 0, voiced = 0;
        for (var index = 0; index < frames; index++)
        {
            if (energies[index] < threshold)
            {
                continue;
            }

            speech++;
            if (Periodicity(audio.Slice(index * Frame, Frame), minLag, maxLag) > 0.5)
            {
                voiced++;
            }
        }

        return speech < 8 ? null : (double)voiced / speech;
    }

    private static double Energy(ReadOnlySpan<float> frame)
    {
        double sum = 0;
        foreach (var sample in frame)
        {
            sum += sample * sample;
        }

        return sum / frame.Length;
    }

    /// <summary>Normalleştirilmiş özilinti tepe değeri (0–1): perdeli seste yüksek, fısıltı ve gürültüde düşük.</summary>
    private static double Periodicity(ReadOnlySpan<float> frame, int minLag, int maxLag)
    {
        var best = 0.0;
        for (var lag = minLag; lag <= Math.Min(maxLag, frame.Length / 2); lag++)
        {
            double cross = 0, first = 0, second = 0;
            for (var index = 0; index + lag < frame.Length; index++)
            {
                cross += frame[index] * frame[index + lag];
                first += frame[index] * frame[index];
                second += frame[index + lag] * frame[index + lag];
            }

            if (first > 0 && second > 0)
            {
                best = Math.Max(best, cross / Math.Sqrt(first * second));
            }
        }

        return best;
    }
}
