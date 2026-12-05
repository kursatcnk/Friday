namespace Friday.Core;

/// <summary>Etiketli bir cümle: "makarnayı ocağa koydum, on dakika sonra haber ver" → zamanlayici.</summary>
public sealed record IntentExample(string Text, string Label);

/// <summary>Bir modelin bir cümle kümesindeki başarısı: ilk tahmin doğru (top-1) ve doğru araç ilk üçte (top-3).</summary>
public sealed record IntentScore(int Total, int Top1, int Top3)
{
    public double Top1Rate => Total == 0 ? 0 : (double)Top1 / Total;

    public double Top3Rate => Total == 0 ? 0 : (double)Top3 / Total;
}

/// <summary>İnce ayarın ayarları; varsayılanlar gerçek model ve 2.506 cümlelik testle seçildi (bench --learn-eval).</summary>
public sealed record IntentTrainingOptions
{
    /// <summary>Verinin üzerinden kaç kez geçilir.</summary>
    public int Epochs { get; init; } = 4;

    /// <summary>Öğrenme hızı; her turda yarıya iner.</summary>
    public double Rate { get; init; } = 0.8;

    /// <summary>Ağırlıkları başlangıç modeline çeken L2 katsayısı: eski bilgi unutulmasın.</summary>
    public double Anchor { get; init; } = 0.01;

    /// <summary>Yeni öğrenilen cümlelerin kaç kopyası karıştırılır (eski veriye göre ağırlığı).</summary>
    public int FreshCopies { get; init; } = 3;

    public int Seed { get; init; } = 7;
}

/// <summary>
/// Friday'in kendi kendine öğrenmesinin hesabı: kullanılan niyet modeli (bkz. <see cref="IntentModel"/>) yeni cümlelerle
/// ince ayarlanır. Başlangıç noktası eski ağırlıklardır; yeni cümleler eski eğitim verisinden bir örneklemle karıştırılır
/// (unutmayı önleyen tekrar) ve ağırlıklar başlangıca bir L2 bağıyla çekilir. Softmax çapraz entropi, seyrek SGD; GPU ya da
/// Python gerekmez, birkaç bin cümle bir iki saniye sürer. Yeni araç (ör. "otomasyon") gerekirse yeni bir etiket satırı açılır.
/// </summary>
public static class IntentTrainer
{
    /// <summary>Top-1 ve top-3 başarısı; bilinmeyen etiketli cümleler yanlış sayılır.</summary>
    public static IntentScore Evaluate(IntentModel model, IEnumerable<IntentExample> examples)
    {
        var (total, top1, top3) = (0, 0, 0);
        foreach (var example in examples)
        {
            total++;
            var ranked = model.Predict(example.Text);
            if (ranked.Count > 0 && ranked[0].Label == example.Label)
            {
                top1++;
            }

            if (ranked.Take(3).Any(pair => pair.Label == example.Label))
            {
                top3++;
            }
        }

        return new IntentScore(total, top1, top3);
    }

    /// <summary>
    /// Modeli <paramref name="fresh"/> cümleleriyle ince ayarlar; <paramref name="replay"/> eski eğitim verisinden bir
    /// örneklemdir. Sonuç int8'e nicemlenmiş yeni bir modeldir; asıl model değişmez.
    /// </summary>
    public static IntentModel FineTune(IntentModel model, IReadOnlyList<IntentExample> fresh, IReadOnlyList<IntentExample> replay,
        IntentTrainingOptions? options = null, CancellationToken cancellation = default)
    {
        options ??= new IntentTrainingOptions();
        var buckets = model.Buckets;
        var labels = model.Labels.ToList();
        var known = labels.Count;
        foreach (var label in fresh.Concat(replay).Select(example => example.Label).Distinct(StringComparer.Ordinal))
        {
            if (!labels.Contains(label, StringComparer.Ordinal))
            {
                labels.Add(label);
            }
        }

        var index = labels.Select((label, at) => (label, at)).ToDictionary(pair => pair.label, pair => pair.at, StringComparer.Ordinal);
        var (dense, oldBias) = model.Dense();
        var weights = new float[labels.Count * buckets];
        Array.Copy(dense, weights, dense.Length);
        var anchor = (float[])weights.Clone();
        var bias = new float[labels.Count];
        Array.Copy(oldBias, bias, oldBias.Length);
        var floor = oldBias.Length == 0 ? 0f : oldBias.Min();
        for (var label = known; label < labels.Count; label++)
        {
            bias[label] = floor;
        }

        var samples = new List<(int[] Buckets, double[] Values, int Label)>();
        foreach (var example in fresh)
        {
            var (ids, values) = model.Vector(example.Text);
            for (var copy = 0; copy < Math.Max(1, options.FreshCopies); copy++)
            {
                samples.Add((ids, values, index[example.Label]));
            }
        }

        foreach (var example in replay)
        {
            var (ids, values) = model.Vector(example.Text);
            samples.Add((ids, values, index[example.Label]));
        }

        var random = new Random(options.Seed);
        var logits = new double[labels.Count];
        var rate = options.Rate;
        for (var epoch = 0; epoch < options.Epochs; epoch++, rate /= 2)
        {
            random.Shuffle(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(samples));
            foreach (var (ids, values, gold) in samples)
            {
                cancellation.ThrowIfCancellationRequested();
                var max = double.MinValue;
                for (var label = 0; label < labels.Count; label++)
                {
                    var row = label * buckets;
                    var sum = (double)bias[label];
                    for (var at = 0; at < ids.Length; at++)
                    {
                        sum += weights[row + ids[at]] * values[at];
                    }

                    logits[label] = sum;
                    max = Math.Max(max, sum);
                }

                var total = 0.0;
                for (var label = 0; label < labels.Count; label++)
                {
                    logits[label] = Math.Exp(logits[label] - max);
                    total += logits[label];
                }

                for (var label = 0; label < labels.Count; label++)
                {
                    var gradient = (logits[label] / total) - (label == gold ? 1 : 0);
                    if (Math.Abs(gradient) < 1e-4)
                    {
                        continue;
                    }

                    var row = label * buckets;
                    for (var at = 0; at < ids.Length; at++)
                    {
                        var cell = row + ids[at];
                        weights[cell] -= (float)(rate * ((gradient * values[at]) + (options.Anchor * (weights[cell] - anchor[cell]))));
                    }

                    // Eski etiketlerin önsel olasılıkları korunur; yalnızca yeni açılan etiketin sabit terimi öğrenilir.
                    if (label >= known)
                    {
                        bias[label] -= (float)(rate * gradient * 0.1);
                    }
                }
            }
        }

        return model.With(labels, weights, bias);
    }
}
