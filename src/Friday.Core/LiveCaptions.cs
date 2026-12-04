using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Friday.Core;

/// <summary>Canlı altyazının dinlediği ses.</summary>
public enum CaptionSource
{
    /// <summary>Bilgisayardan çıkan ses (video, ders, toplantı); hoparlöre giden sesin kopyası.</summary>
    System,

    /// <summary>Mikrofon: kullanıcının ya da odadakilerin konuşması.</summary>
    Microphone
}

/// <summary>Altyazının çevirisi.</summary>
public enum CaptionTranslation
{
    None,

    /// <summary>Türkçe olmayan konuşma Türkçeye çevrilir; Türkçe konuşma olduğu gibi kalır.</summary>
    ToTurkish,

    /// <summary>İngilizce olmayan konuşma İngilizceye çevrilir.</summary>
    ToEnglish,

    /// <summary>Tercüman: Türkçe konuşma karşı tarafın diline, diğerleri Türkçeye çevrilip sesli söylenir.</summary>
    Interpret
}

/// <summary>Altyazının bir satırı: duyulan söz, dili ve (geldiyse) çevirisi.</summary>
public sealed record CaptionLine(int Id, DateTime At, string Text, string Language, string Translation)
{
    /// <summary>Çevirisi bekleniyor mu (çeviri gelince satır güncellenir)?</summary>
    public bool Pending { get; init; }
}

/// <summary>
/// Gelen sesi Whisper'a verilecek parçalara böler. Konuşma bitip yarım saniye susulunca parça kesilir; susulmadan uzayan
/// konuşmada (ders, müzikli video) en çok <see cref="MaxSeconds"/> saniyede, son iki saniyenin en sessiz yerinden kesilir,
/// böylece bir sözcük ortadan bölünmez. Hiç konuşma olmayan ses atılır; kaydedilmez.
/// </summary>
public sealed class CaptionSegmenter(int sampleRate = 16_000, double silenceToCut = CaptionSegmenter.SilenceToCut)
{
    public const double MaxSeconds = 7;

    private const double WindowSeconds = 0.03;
    /// <summary>Altyazıda bu kadar susulunca parça kesilir (sn).</summary>
    public const double SilenceToCut = 0.55;

    /// <summary>Tercümanda daha uzun beklenir: konuşan cümle ortasında düşünürken söz ikiye bölünüp ayrı çevrilmesin.</summary>
    public const double ConversationSilenceToCut = 0.9;
    private const double MinSpeechSeconds = 0.35;
    private const double PreRollSeconds = 0.3;

    private readonly List<float> _buffer = [];
    private readonly int _window = Math.Max(1, (int)(sampleRate * WindowSeconds));
    private float _noise = 0.004f;
    private int _speechSamples;
    private int _silenceRun;
    private int _pendingStart;

    /// <summary>Yeni sesi ekler; bir ya da daha çok parça hazır olduysa onları döndürür.</summary>
    public IReadOnlyList<float[]> Push(ReadOnlySpan<float> samples)
    {
        var ready = new List<float[]>();
        foreach (var sample in samples)
        {
            _buffer.Add(sample);
            if (_buffer.Count - _pendingStart >= _window)
            {
                Measure(_pendingStart, _window);
                _pendingStart += _window;
                if (Cut() is { } chunk)
                {
                    ready.Add(chunk);
                }
            }
        }

        return ready;
    }

    /// <summary>Durdurulurken: içinde konuşma olan yarım parça varsa onu da verir.</summary>
    public float[]? Flush()
    {
        var chunk = _speechSamples >= sampleRate * MinSpeechSeconds ? _buffer.ToArray() : null;
        Reset(0);
        return chunk;
    }

    private void Measure(int start, int count)
    {
        double sum = 0;
        for (var index = start; index < start + count; index++)
        {
            sum += _buffer[index] * _buffer[index];
        }

        var level = (float)Math.Sqrt(sum / count);
        var speech = level > Math.Max(0.008f, _noise * 3);
        if (speech)
        {
            _speechSamples += count;
            _silenceRun = 0;
        }
        else
        {
            _silenceRun += count;
            // Ortam gürültüsü yavaşça izlenir: fanlı bir odada ya da cızırtılı bir kayıtta eşik kendiliğinden yükselir.
            _noise = (_noise * 0.95f) + (level * 0.05f);
        }
    }

    private float[]? Cut()
    {
        var length = _buffer.Count;
        var hasSpeech = _speechSamples >= sampleRate * MinSpeechSeconds;

        // Konuşma bitti: sondaki uzun sessizliğin çoğu atılır.
        if (hasSpeech && _silenceRun >= sampleRate * silenceToCut)
        {
            var end = Math.Max(1, length - _silenceRun + (int)(sampleRate * 0.15));
            var chunk = _buffer.GetRange(0, Math.Min(end, length)).ToArray();
            Reset(length);
            return chunk;
        }

        if (length >= sampleRate * MaxSeconds)
        {
            if (!hasSpeech)
            {
                Reset(length - (int)(sampleRate * PreRollSeconds));
                return null;
            }

            var cut = QuietestPoint(length - (sampleRate * 2), length);
            var chunk = _buffer.GetRange(0, cut).ToArray();
            Reset(cut);
            return chunk;
        }

        // Uzun süre yalnızca sessizlik: tampon büyümesin, konuşmanın başı kaçmasın diye kısa bir ön kısım tutulur.
        if (!hasSpeech && _speechSamples == 0 && length >= sampleRate * 2)
        {
            Reset(length - (int)(sampleRate * PreRollSeconds));
        }

        return null;
    }

    /// <summary>Aralıktaki en sessiz pencerenin ortası.</summary>
    private int QuietestPoint(int from, int to)
    {
        var best = to;
        var lowest = double.MaxValue;
        for (var start = Math.Max(0, from); start + _window <= to; start += _window)
        {
            double sum = 0;
            for (var index = start; index < start + _window; index++)
            {
                sum += Math.Abs(_buffer[index]);
            }

            if (sum < lowest)
            {
                lowest = sum;
                best = start + (_window / 2);
            }
        }

        return Math.Clamp(best, 1, to);
    }

    /// <summary>Tamponun ilk <paramref name="consumed"/> örneğini atar ve sayaçları kalan sese göre baştan kurar.</summary>
    private void Reset(int consumed)
    {
        consumed = Math.Clamp(consumed, 0, _buffer.Count);
        _buffer.RemoveRange(0, consumed);
        _speechSamples = 0;
        _silenceRun = 0;
        _pendingStart = 0;
        while (_buffer.Count - _pendingStart >= _window)
        {
            Measure(_pendingStart, _window);
            _pendingStart += _window;
        }
    }
}

/// <summary>
/// Herhangi bir örnekleme hızındaki çok kanallı sesi Whisper'ın istediği 16 kHz tek kanala indirir. Her çıkış örneği,
/// karşılık gelen giriş aralığının ortalamasıdır (kutu süzgeci): 48 kHz'den indirirken konuşma bozulmaz. Arabellekler
/// arasında kalan yarım aralık saklanır.
/// </summary>
public sealed class AudioResampler(int inputRate, int channels, int outputRate = 16_000)
{
    private readonly double _step = (double)inputRate / outputRate;
    private double _position;
    private double _sum;
    private int _count;

    public float[] Process(ReadOnlySpan<float> interleaved)
    {
        var frames = interleaved.Length / Math.Max(1, channels);
        var output = new List<float>((int)(frames / _step) + 2);
        for (var frame = 0; frame < frames; frame++)
        {
            float mono = 0;
            for (var channel = 0; channel < channels; channel++)
            {
                mono += interleaved[(frame * channels) + channel];
            }

            _sum += mono / channels;
            _count++;
            _position += 1;
            if (_position >= _step)
            {
                output.Add((float)(_sum / _count));
                _position -= _step;
                _sum = 0;
                _count = 0;
            }
        }

        return [.. output];
    }
}

/// <summary>Whisper'ın çıktısını altyazıya hazırlar ve çeviri yönüne karar verir.</summary>
public static partial class CaptionText
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>
    /// Whisper sessizlikte ya da müzikte eğitim verisindeki video sonlarını "duyar": "Altyazı M.K.", "İzlediğiniz için
    /// teşekkürler", "Thanks for watching". Satırın tamamı bunlardan biriyse altyazıya yazılmaz.
    /// </summary>
    private static readonly string[] Phantoms =
    [
        "altyazı m.k", "altyazı mk", "alt yazı m.k", "abone olmayı unutmayın", "izlediğiniz için teşekkür",
        "izlediğiniz için teşekkürler", "beğenmeyi unutmayın", "thanks for watching", "thank you for watching",
        "please subscribe", "subtitles by", "you", "sesli betimleme", "müzik", "music", "altyazı",
    ];

    /// <summary>Köşeli/yuvarlak parantez içindeki ses notlarını ("[Müzik]", "(alkış)") ve nota işaretlerini atar; boş ya da hayalet satırsa "" döner.</summary>
    public static string Clean(string text)
    {
        var clean = SoundNote().Replace(text, " ");
        clean = clean.Replace('♪', ' ').Replace('♫', ' ');
        clean = Spaces().Replace(clean, " ").Trim().Trim('-', '–', '—', ' ');
        if (clean.Length == 0 || !clean.Any(char.IsLetterOrDigit))
        {
            return "";
        }

        var key = clean.ToLower(Turkish).Trim('.', '!', '?', ',', ' ', '…');
        return Phantoms.Any(phantom => key == phantom || (key.Length < 40 && key.StartsWith(phantom + " ", StringComparison.Ordinal) && phantom.Length > 6))
            ? ""
            : clean;
    }

    /// <summary>Satır hangi dile çevrilecek ("tr", "en"); çevrilmeyecekse null. Dili bilinmeyen ses çevrilmeye çalışılır.</summary>
    public static string? Target(CaptionTranslation mode, string detected, string partner = "en")
    {
        var language = detected.Trim().ToLowerInvariant();
        return mode switch
        {
            CaptionTranslation.Interpret => Interpreting.Target(language, partner),
            CaptionTranslation.ToTurkish when language != "tr" => "tr",
            CaptionTranslation.ToEnglish when language != "en" => "en",
            _ => null
        };
    }

    /// <summary>Çeviri için dil modeline verilen yönerge. Önceki satır yalnızca bağlam içindir (yarım cümleler doğru çevrilsin).</summary>
    public static string TranslationPrompt(string target) => target == "en"
        ? "You translate live subtitles. Translate the user's line into natural, short English. Output only the translation of the " +
          "LINE, one line, no quotes, no notes. Keep names and numbers exactly. The CONTEXT is the previous line; do not translate it."
        : "Canlı altyazı çeviriyorsun. Kullanıcının SATIR olarak verdiği konuşmayı doğal ve kısa Türkçeye çevir. Yalnızca SATIR'ın " +
          "çevirisini tek satır yaz; tırnak, açıklama, not yok. Adları ve sayıları aynen koru. BAĞLAM bir önceki satırdır, onu çevirme.";

    /// <summary>Çeviri isteğinin kullanıcı kısmı.</summary>
    public static string TranslationInput(string line, string previous) =>
        previous.Trim().Length > 0 ? $"BAĞLAM: {previous.Trim()}\nSATIR: {line.Trim()}" : $"SATIR: {line.Trim()}";

    /// <summary>Modelin cevabından tek satırlık çeviriyi alır ("SATIR:" önekini, tırnakları atar).</summary>
    public static string TranslationOutput(string answer)
    {
        var line = answer.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault(part => !part.StartsWith("BAĞLAM", StringComparison.OrdinalIgnoreCase) && !part.StartsWith("CONTEXT", StringComparison.OrdinalIgnoreCase)) ?? "";
        line = LinePrefix().Replace(line, "");
        return line.Trim().Trim('"', '“', '”', '\'').Trim();
    }

    /// <summary>Ekrana sığacak kadarı: uzun satırın sonu (söylenen en son kısım), sözcük ortasından kesilmeden.</summary>
    public static string Tail(string text, int maxCharacters)
    {
        var flat = Spaces().Replace(text, " ").Trim();
        if (flat.Length <= maxCharacters)
        {
            return flat;
        }

        var cut = flat[^maxCharacters..];
        var space = cut.IndexOf(' ', StringComparison.Ordinal);
        return "…" + (space is > 0 and < 25 ? cut[(space + 1)..] : cut);
    }

    /// <summary>Dil kodunun Türkçe adı (durum satırı ve döküm için).</summary>
    public static string LanguageName(string code) => code.Trim().ToLowerInvariant() switch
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
        "zh" => "Çince",
        "" => "bilinmeyen dil",
        var other => other
    };

    [GeneratedRegex(@"\[[^\]]{0,40}\]|\([^)]{0,40}\)|\*[^*]{0,40}\*")]
    private static partial Regex SoundNote();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"^(?:SATIR|LINE|ÇEVİRİ|TRANSLATION)\s*:\s*", RegexOptions.IgnoreCase)]
    private static partial Regex LinePrefix();
}

/// <summary>
/// Bir altyazı oturumunun dökümü; yalnızca bellekte tutulur. Kullanıcı "altyazıyı kaydet" demedikçe diske yazılmaz,
/// yeni oturum başlayınca silinir.
/// </summary>
public sealed class CaptionTranscript
{
    public const int MaxLines = 600;

    private readonly object _gate = new();
    private readonly List<CaptionLine> _lines = [];
    private int _nextId = 1;

    public DateTime StartedAt { get; private set; } = DateTime.Now;

    public IReadOnlyList<CaptionLine> Lines
    {
        get
        {
            lock (_gate)
            {
                return [.. _lines];
            }
        }
    }

    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _lines.Count;
            }
        }
    }

    public void Clear(DateTime now)
    {
        lock (_gate)
        {
            _lines.Clear();
            StartedAt = now;
        }
    }

    /// <summary>Yeni satır ekler; Whisper'ın takılıp aynı satırı tekrar etmesi eklenmez (null).</summary>
    public CaptionLine? Add(string text, string language, DateTime at, bool pending)
    {
        lock (_gate)
        {
            if (_lines.Count > 0 && string.Equals(Key(_lines[^1].Text), Key(text), StringComparison.Ordinal))
            {
                return null;
            }

            var line = new CaptionLine(_nextId++, at, text, language, "") { Pending = pending };
            _lines.Add(line);
            if (_lines.Count > MaxLines)
            {
                _lines.RemoveAt(0);
            }

            return line;
        }
    }

    /// <summary>Satırın çevirisini yazar; satır artık yoksa null.</summary>
    public CaptionLine? Translate(int id, string translation)
    {
        lock (_gate)
        {
            var index = _lines.FindIndex(line => line.Id == id);
            if (index < 0)
            {
                return null;
            }

            _lines[index] = _lines[index] with { Translation = translation, Pending = false };
            return _lines[index];
        }
    }

    /// <summary>Verilen satırdan önceki satırın metni (çeviriye bağlam).</summary>
    public string Before(int id)
    {
        lock (_gate)
        {
            var index = _lines.FindIndex(line => line.Id == id);
            return index > 0 ? _lines[index - 1].Text : "";
        }
    }

    /// <summary>Kaydedilecek düz metin: saat, söz ve altında çevirisi.</summary>
    public string ToText(string title)
    {
        var lines = Lines;
        var text = new StringBuilder();
        text.AppendLine(title);
        text.AppendLine(new string('=', Math.Min(60, title.Length)));
        text.AppendLine();
        foreach (var line in lines)
        {
            text.Append('[').Append(line.At.ToString("HH:mm:ss", CultureInfo.InvariantCulture)).Append("] ").AppendLine(line.Text);
            if (line.Translation.Length > 0)
            {
                text.Append("           → ").AppendLine(line.Translation);
            }
        }

        return text.ToString();
    }

    private static string Key(string text) =>
        new([.. text.ToLowerInvariant().Where(char.IsLetterOrDigit)]);
}
