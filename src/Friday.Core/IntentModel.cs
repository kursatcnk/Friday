using System.Buffers.Binary;
using System.Globalization;
using System.Text;

namespace Friday.Core;

/// <summary>
/// Friday'in kendi eğitilmiş niyet modeli: bir cümleden hangi aracın gerektiğini tahmin eder.
/// Gemma 4 12B öğretmen olarak ~11.500 etiketli Türkçe cümle üretti (bilgi damıtma); training/intent/train.py bu veriyle
/// fastText tarzı bir sinir ağı ve TF-IDF + lojistik regresyon eğitip ayrı üretilmiş test cümlelerinde karşılaştırdı.
/// Testte daha iyi çıkan lojistik regresyon int8'e nicemlenerek burada çalışır: karakter 3/4/5-gramları, sözcükler ve
/// sözcük ikilileri 32.768 kovaya hash'lenir (FNV-1a), (1 + log sayı) × idf ağırlıkları L2 ile normalize edilir, her
/// etiket için doğrusal skor ve softmax hesaplanır. GPU gerektirmez; bir tahmin ~0,1 ms. Hesap train.py ile birebir aynıdır.
/// </summary>
public sealed class IntentModel
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    private readonly int _buckets;
    private readonly float[] _idf;
    private readonly float[] _scale;
    private readonly float[] _bias;
    private readonly sbyte[] _weights;

    private IntentModel(int buckets, string[] labels, float[] idf, float[] scale, float[] bias, sbyte[] weights)
    {
        (_buckets, Labels, _idf, _scale, _bias, _weights) = (buckets, labels, idf, scale, bias, weights);
    }

    /// <summary>Modelin bildiği etiketler: araç adları ve araç gerektirmeyen sohbet için "yok".</summary>
    public IReadOnlyList<string> Labels { get; }

    /// <summary>Araç gerektirmeyen sohbet etiketi.</summary>
    public const string NoTool = "yok";

    /// <summary>Model dosyasını okur (Models/intent.bin); dosya yoksa ya da bozuksa null.</summary>
    public static IntentModel? TryLoad(string path)
    {
        try
        {
            return File.Exists(path) ? Load(File.ReadAllBytes(path)) : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException)
        {
            return null;
        }
    }

    public static IntentModel Load(byte[] data)
    {
        if (data.Length < 12 || Encoding.ASCII.GetString(data, 0, 4) != "FIL1")
        {
            throw new InvalidDataException("Niyet modeli dosyası tanınmadı.");
        }

        var at = 4;
        int Int()
        {
            var value = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(at));
            at += 4;
            return value;
        }

        float[] Floats(int count)
        {
            var values = new float[count];
            for (var index = 0; index < count; index++, at += 4)
            {
                values[index] = BinaryPrimitives.ReadSingleLittleEndian(data.AsSpan(at));
            }

            return values;
        }

        var (buckets, classes) = (Int(), Int());
        var labels = new string[classes];
        for (var index = 0; index < classes; index++)
        {
            var length = Int();
            labels[index] = Encoding.UTF8.GetString(data, at, length);
            at += length;
        }

        var idf = Floats(buckets);
        var scale = Floats(classes);
        var bias = Floats(classes);
        var weights = new sbyte[classes * buckets];
        if (at + weights.Length != data.Length)
        {
            throw new InvalidDataException("Niyet modeli dosyasının boyu beklenenden farklı.");
        }

        Buffer.BlockCopy(data, at, weights, 0, weights.Length);
        return new IntentModel(buckets, labels, idf, scale, bias, weights);
    }

    /// <summary>Etiketler, olasılığa göre büyükten küçüğe.</summary>
    public IReadOnlyList<(string Label, float Probability)> Predict(string text)
    {
        var counts = new SortedDictionary<int, int>();
        var ids = Features(text, _buckets);
        if (ids.Count == 0)
        {
            ids.Add(0);
        }

        foreach (var id in ids)
        {
            counts[id] = counts.GetValueOrDefault(id) + 1;
        }

        var buckets = counts.Keys.ToArray();
        var values = counts.Select(pair => (1 + Math.Log(pair.Value)) * _idf[pair.Key]).ToArray();
        var norm = Math.Sqrt(values.Sum(value => value * value));
        var logits = new double[Labels.Count];
        var max = double.MinValue;
        for (var label = 0; label < logits.Length; label++)
        {
            var row = label * _buckets;
            var sum = 0.0;
            for (var index = 0; index < buckets.Length; index++)
            {
                sum += _weights[row + buckets[index]] * values[index];
            }

            logits[label] = (sum / norm * _scale[label]) + _bias[label];
            max = Math.Max(max, logits[label]);
        }

        var exp = logits.Select(logit => Math.Exp(logit - max)).ToArray();
        var total = exp.Sum();
        return [.. Enumerable.Range(0, logits.Length).Select(label => (Labels[label], (float)(exp[label] / total))).OrderByDescending(pair => pair.Item2)];
    }

    /// <summary>Küçük harf (Türkçe), harf ve rakam dışı her şey boşluk, tek boşluk.</summary>
    public static string Normalize(string text)
    {
        var lower = text.ToLower(Turkish);
        var builder = new StringBuilder(lower.Length);
        foreach (var character in lower)
        {
            builder.Append(char.IsLetterOrDigit(character) ? character : ' ');
        }

        return string.Join(' ', builder.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>Karakter 3/4/5-gramları, sözcükler ve sözcük ikililerinin kova numaraları (FNV-1a).</summary>
    public static List<int> Features(string text, int buckets)
    {
        var normalized = Normalize(text);
        var ids = new List<int>();
        if (normalized.Length == 0)
        {
            return ids;
        }

        var padded = $" {normalized} ";
        foreach (var size in (int[])[3, 4, 5])
        {
            for (var start = 0; start + size <= padded.Length; start++)
            {
                ids.Add(Bucket(string.Concat("c", padded.AsSpan(start, size)), buckets));
            }
        }

        var words = normalized.Split(' ');
        ids.AddRange(words.Select(word => Bucket("w" + word, buckets)));
        for (var index = 0; index + 1 < words.Length; index++)
        {
            ids.Add(Bucket($"b{words[index]} {words[index + 1]}", buckets));
        }

        return ids;
    }

    private static int Bucket(string gram, int buckets)
    {
        var hash = 0x811C9DC5u;
        foreach (var value in Encoding.UTF8.GetBytes(gram))
        {
            hash = unchecked((hash ^ value) * 0x01000193u);
        }

        return (int)(hash % (uint)buckets);
    }
}
