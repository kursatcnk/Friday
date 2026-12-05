using System.Globalization;
using System.Text.RegularExpressions;

namespace Friday.Core;

/// <summary>
/// Geri sar: bilgisayardan çıkan sesin (video, ders, toplantı) son iki dakikası yalnızca bellekte tutulur. "Videoda az
/// önce ne dedi?", "son bir dakikayı özetle", "kaçırdım, ne dedi?" denince o kısım yazıya dökülüp cevaplanır. Ses diske
/// yazılmaz, hiçbir yere gönderilmez; iki dakikadan eski ses kendiliğinden silinir.
/// </summary>
public static partial class Rewind
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>Bellekte tutulan en uzun süre.</summary>
    public const int MaxSeconds = 120;

    /// <summary>Süre söylenmezse geri sarılan kısım.</summary>
    public const int DefaultSeconds = 30;

    /// <summary>Soru bilgisayardan az önce duyulanı soruyorsa geri sarılacak saniye; değilse null.</summary>
    public static int? Asked(string question)
    {
        var text = Spaces().Replace(question.ToLower(Turkish), " ");
        var recent = Recent().IsMatch(text);
        var media = Media().IsMatch(text);
        if (!Said().IsMatch(text) || (!recent && !media) || Self().IsMatch(text))
        {
            return null;
        }

        if (Span().Match(text) is { Success: true } span)
        {
            var amount = span.Groups["n"].Success
                ? int.Parse(span.Groups["n"].Value, CultureInfo.InvariantCulture)
                : QuickIntents.ParseNumber(span.Groups["w"].Value) is { } word ? (int)word : 1;
            var seconds = span.Groups["u"].Value.StartsWith("dak", StringComparison.Ordinal) ? amount * 60 : amount;
            return Math.Clamp(seconds, 5, MaxSeconds);
        }

        return Whole().IsMatch(text) ? MaxSeconds : DefaultSeconds;
    }

    /// <summary>Bir ses parçasının ortalama gücü (RMS); konuşma yok mu diye bakmak için.</summary>
    public static double Loudness(ReadOnlySpan<float> samples)
    {
        if (samples.Length == 0)
        {
            return 0;
        }

        double sum = 0;
        foreach (var sample in samples)
        {
            sum += sample * sample;
        }

        return Math.Sqrt(sum / samples.Length);
    }

    /// <summary>Dökümün araca dönecek hali: kaç saniye, hangi dil ve duyulan sözler.</summary>
    public static string Result(int seconds, string language, string text) =>
        text.Trim().Length == 0
            ? $"[Konuşma yok] Son {seconds} saniyede bilgisayardan anlaşılır bir konuşma gelmedi (sessizlik, müzik ya da efekt olabilir); söylenen bir şey uydurma."
            : $"Bilgisayardan son {seconds} saniyede duyulan konuşma ({LanguageName(language)}): {text.Trim()}";

    private static string LanguageName(string code) => code switch
    {
        "tr" => "Türkçe",
        "en" => "İngilizce",
        "de" => "Almanca",
        "fr" => "Fransızca",
        "es" => "İspanyolca",
        "it" => "İtalyanca",
        "ru" => "Rusça",
        "ar" => "Arapça",
        "ja" => "Japonca",
        "ko" => "Korece",
        "" => "dil bilinmiyor",
        _ => code
    };

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"\b(?:az önce|demin|biraz önce|az evvel|şimdi|son \S+ (?:saniye|dakika)|kaçırdım|duyamadım|anlamadım|geri sar)")]
    private static partial Regex Recent();

    [GeneratedRegex(@"\b(?:video|dizi|film|ders|toplantı|konuşmacı|adam|kadın|hoca|spiker|sunucu|şarkı|yayın|podcast)\w*")]
    private static partial Regex Media();

    [GeneratedRegex(@"\b(?:ne ded|ne söyle|ne anlat|ne konuş|neden bahs|ne diyor|ne dedi|özetle|özetini|kısaca anlat|geri sar|çevir|türkçesi|ne demek istedi|dediğini|söylediğini|anlattığını)")]
    private static partial Regex Said();

    // "Az önce ne dedim?", "ben ne söyledim": kullanıcının kendi sözü sohbet geçmişindedir.
    [GeneratedRegex(@"\b(?:ne dedim|ne söyledim|ben ne|sen ne ded|ne dedin|ne söyledin)")]
    private static partial Regex Self();

    [GeneratedRegex(@"son (?:(?<n>\d+)|(?<w>\p{L}+)) ?(?<u>saniye|dakika|dk|sn)")]
    private static partial Regex Span();

    [GeneratedRegex(@"\b(?:son iki dakika|tamamını|hepsini|baştan)")]
    private static partial Regex Whole();
}

/// <summary>Son N saniyelik 16 kHz mono sesi tutan halka tampon. İş parçacığı güvenlidir.</summary>
public sealed class AudioRing(int capacity)
{
    private readonly float[] _buffer = new float[capacity];
    private readonly object _gate = new();
    private int _next;
    private int _count;

    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _count;
            }
        }
    }

    public void Write(ReadOnlySpan<float> samples)
    {
        lock (_gate)
        {
            if (samples.Length >= _buffer.Length)
            {
                samples[^_buffer.Length..].CopyTo(_buffer);
                _next = 0;
                _count = _buffer.Length;
                return;
            }

            var first = Math.Min(samples.Length, _buffer.Length - _next);
            samples[..first].CopyTo(_buffer.AsSpan(_next));
            samples[first..].CopyTo(_buffer);
            _next = (_next + samples.Length) % _buffer.Length;
            _count = Math.Min(_buffer.Length, _count + samples.Length);
        }
    }

    /// <summary>Sessizlik ekler (ses gelmeyen süre: loopback sessizken hiç veri vermez).</summary>
    public void WriteSilence(int samples)
    {
        var left = Math.Min(samples, _buffer.Length);
        Span<float> zeros = stackalloc float[4096];
        while (left > 0)
        {
            var part = Math.Min(left, zeros.Length);
            Write(zeros[..part]);
            left -= part;
        }
    }

    /// <summary>En yeni <paramref name="samples"/> örnek, eskiden yeniye.</summary>
    public float[] Last(int samples)
    {
        lock (_gate)
        {
            var take = Math.Min(samples, _count);
            var result = new float[take];
            var start = (_next - take + _buffer.Length) % _buffer.Length;
            var first = Math.Min(take, _buffer.Length - start);
            _buffer.AsSpan(start, first).CopyTo(result);
            _buffer.AsSpan(0, take - first).CopyTo(result.AsSpan(first));
            return result;
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            _next = 0;
            _count = 0;
        }
    }
}
