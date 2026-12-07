using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Friday.Core;

/// <summary>Öğrenilecek bir söyleyiş: niyet modelinin kaçırdığı, sonunda doğru aracın bulunduğu istek.</summary>
public sealed record LearningCandidate(string Text, string Label, DateTime At, string Source)
{
    /// <summary>Sırada, öğrenildi ya da kullanıcı yakınınca bırakıldı.</summary>
    public string State { get; init; } = LearningStates.Pending;

    /// <summary>Hangi eğitim turunda öğrenildi.</summary>
    public int? Version { get; init; }

    /// <summary>Beyin sayfasında gösterilmez; söyleyiş silinmez, öğrenmeye girmeye devam eder.</summary>
    public bool Hidden { get; init; }
}

public static class LearningStates
{
    public const string Pending = "sirada";
    public const string Learned = "ogrenildi";
    public const string Rejected = "birakildi";
}

/// <summary>Eğitime giren cümle: kullanıcının kendi söyleyişi ya da Gemma'nın ondan ürettiği benzeri.</summary>
/// <param name="HeldOut">Eğitime girmez; yalnızca öğrenmenin işe yarayıp yaramadığını ölçmek için ayrılır.</param>
public sealed record LearnedPhrase(string Text, string Label, bool Original, bool HeldOut, int Version);

/// <summary>Bir eğitim turunun sonucu; devreye girmediyse nedeni <see cref="Note"/>'ta.</summary>
public sealed record LearningRun
{
    public int Version { get; init; }

    public DateTime At { get; init; }

    /// <summary>Modelin hangi temel modelden (program klasöründeki intent.bin) türediği; program güncellenince eskiler kullanılmaz.</summary>
    public string Base { get; init; } = "";

    /// <summary>Bu turda öğrenilen yeni söyleyiş (kullanıcının kendi cümleleri).</summary>
    public int NewPhrasings { get; init; }

    /// <summary>Gemma'nın ürettiği benzer cümleler.</summary>
    public int Paraphrases { get; init; }

    public double GeneralTop1Before { get; init; }

    public double GeneralTop1After { get; init; }

    public double GeneralTop3Before { get; init; }

    public double GeneralTop3After { get; init; }

    /// <summary>Ayrı tutulan söyleyişlerde araç bulma (doğru araç ilk üçte), eski modelle.</summary>
    public double OwnBefore { get; init; }

    public double OwnAfter { get; init; }

    /// <summary>Aynı cümlelerde haftanın başındaki modelin araç bulması ("bu hafta %74 → %79").</summary>
    public double WeekStart { get; init; }

    public int OwnTotal { get; init; }

    public bool Deployed { get; init; }

    public string Note { get; init; } = "";

    public double Seconds { get; init; }

    /// <summary>Bu turdan sonra kullanılan modelin araç bulması (devreye girmediyse eskisi).</summary>
    public double OwnLive => Deployed ? OwnAfter : OwnBefore;

    public double GeneralLive => Deployed ? GeneralTop3After : GeneralTop3Before;
}

/// <summary>Öğrenme sayfasının özeti.</summary>
public sealed record LearningSummary(int WeekPhrasings, double? WeekBefore, double? WeekAfter, int Pending, LearningRun? Last, LearningRun? Live)
{
    /// <summary>"Bu hafta 12 yeni söyleyiş öğrendim, araç bulma %74 → %79."</summary>
    public string Headline()
    {
        if (WeekPhrasings == 0)
        {
            return Pending > 0
                ? $"Bu hafta henüz bir şey öğrenmedim; sırada {Pending} söyleyiş var, boşta kalınca çalışırım."
                : "Bu hafta öğrenecek bir şey çıkmadı; kaçırdığım her istek burada birikir ve boşta kalınca öğrenirim.";
        }

        var gain = WeekBefore is { } before && WeekAfter is { } after
            ? $", araç bulma {Percent(before)} → {Percent(after)}"
            : "";
        return $"Bu hafta {WeekPhrasings} yeni söyleyiş öğrendim{gain}.";
    }

    public static string Percent(double rate) => "%" + Math.Round(rate * 100).ToString(CultureInfo.InvariantCulture);
}

/// <summary>
/// Kendi kendine öğrenen Friday'in kaydı (data\learning): niyet modelinin kaçırdığı istekler (sıradakiler), öğrenilen
/// söyleyişler, eğitim turları ve devreye giren modeller (models\intent-v{N}.bin). Hesap <see cref="IntentTrainer"/>'da,
/// boşta çalıştırma ve Gemma ile benzer cümle üretme Infrastructure'daki IntentLearner'da.
/// </summary>
public sealed partial class IntentLearning
{
    /// <summary>Sırada tutulacak en çok söyleyiş.</summary>
    public const int PendingLimit = 300;

    /// <summary>Saklanan en çok model dosyası (eskileri silinir).</summary>
    public const int KeptModels = 4;

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private readonly string _folder;
    private readonly object _gate = new();
    private readonly List<LearningCandidate> _candidates;
    private readonly List<LearnedPhrase> _phrases;
    private readonly List<LearningRun> _runs;

    public IntentLearning(string folder)
    {
        _folder = folder;
        _candidates = Read<LearningCandidate>("candidates.json");
        _phrases = Read<LearnedPhrase>("phrases.json");
        _runs = Read<LearningRun>("runs.json");
    }

    public event EventHandler? Changed;

    public string Folder => _folder;

    public IReadOnlyList<LearningCandidate> Candidates
    {
        get
        {
            lock (_gate)
            {
                return [.. _candidates];
            }
        }
    }

    public IReadOnlyList<LearningCandidate> Pending
    {
        get
        {
            lock (_gate)
            {
                return [.. _candidates.Where(candidate => candidate.State == LearningStates.Pending)];
            }
        }
    }

    /// <summary>Bu söyleyiş Beyin sayfasında gizlendi mi (öğrenildikten sonra da gizli kalır).</summary>
    public bool IsHidden(string text)
    {
        var key = Key(text);
        lock (_gate)
        {
            return _candidates.Any(candidate => candidate.Hidden && Key(candidate.Text) == key);
        }
    }

    public IReadOnlyList<LearnedPhrase> Phrases
    {
        get
        {
            lock (_gate)
            {
                return [.. _phrases];
            }
        }
    }

    public IReadOnlyList<LearningRun> Runs
    {
        get
        {
            lock (_gate)
            {
                return [.. _runs];
            }
        }
    }

    /// <summary>
    /// Kaçırılan bir isteği sıraya ekler. Aynı cümle daha önce görüldüyse (sırada, öğrenilmiş ya da bırakılmış) eklenmez;
    /// çok kısa ya da çok uzun cümleler ve etiketsizler alınmaz.
    /// </summary>
    /// <returns>Eklendiyse true.</returns>
    public bool Observe(string text, string label, string source, DateTime at)
    {
        text = text.ReplaceLineEndings(" ").Trim();
        var words = IntentModel.Normalize(text).Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;
        if (words < 2 || text.Length > 200 || label.Length == 0 || label == IntentModel.NoTool)
        {
            return false;
        }

        lock (_gate)
        {
            var key = Key(text);
            if (_candidates.Any(candidate => Key(candidate.Text) == key))
            {
                return false;
            }

            if (_candidates.Count(candidate => candidate.State == LearningStates.Pending) >= PendingLimit)
            {
                _candidates.Remove(_candidates.First(candidate => candidate.State == LearningStates.Pending));
            }

            _candidates.Add(new LearningCandidate(text, label, at, source));
            Save("candidates.json", _candidates);
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    /// <summary>Kullanıcı cevaptan yakındı: o cümle sıradaysa öğrenilmez (yanlış araç öğretilmesin).</summary>
    public bool Reject(string text)
    {
        lock (_gate)
        {
            var key = Key(text);
            var index = _candidates.FindLastIndex(candidate => candidate.State == LearningStates.Pending && Key(candidate.Text) == key);
            if (index < 0)
            {
                return false;
            }

            _candidates[index] = _candidates[index] with { State = LearningStates.Rejected };
            Save("candidates.json", _candidates);
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    /// <summary>Sıradaki eğitim turunun numarası.</summary>
    public int NextVersion
    {
        get
        {
            lock (_gate)
            {
                return _runs.Count == 0 ? 1 : _runs.Max(run => run.Version) + 1;
            }
        }
    }

    public string ModelPath(int version) => Path.Combine(_folder, "models", $"intent-v{version}.bin");

    /// <summary>Bu temel modelden türeyip devreye girmiş en son model; yoksa null.</summary>
    public LearningRun? Live(string baseStamp)
    {
        lock (_gate)
        {
            return _runs.LastOrDefault(run => run.Deployed && run.Base == baseStamp && File.Exists(ModelPath(run.Version)));
        }
    }

    /// <summary>
    /// Eğitim turunu kaydeder. Devreye girdiyse model dosyası yazılır, kullanılan söyleyişler "öğrenildi" olur ve eğitime
    /// giren cümleler eklenir; girmediyse söyleyişler sırada kalır (sonraki tur daha fazla veriyle yeniden dener).
    /// </summary>
    public void Record(LearningRun run, IReadOnlyCollection<LearningCandidate> used, IReadOnlyList<LearnedPhrase> phrases, byte[]? model)
    {
        lock (_gate)
        {
            if (run.Deployed && model is not null)
            {
                var path = ModelPath(run.Version);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllBytes(path, model);
                var keys = used.Select(candidate => Key(candidate.Text)).ToHashSet(StringComparer.Ordinal);
                for (var index = 0; index < _candidates.Count; index++)
                {
                    if (_candidates[index].State == LearningStates.Pending && keys.Contains(Key(_candidates[index].Text)))
                    {
                        _candidates[index] = _candidates[index] with { State = LearningStates.Learned, Version = run.Version };
                    }
                }

                _phrases.AddRange(phrases);
                Save("candidates.json", _candidates);
                Save("phrases.json", _phrases);
                Prune();
            }

            _runs.Add(run);
            Save("runs.json", _runs);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Son 7 günün özeti: öğrenilen söyleyiş sayısı ve haftanın başındaki modele göre araç bulma.</summary>
    public LearningSummary Summary(DateTime now, string baseStamp)
    {
        lock (_gate)
        {
            var week = _runs.Where(run => run.At > now.AddDays(-7)).ToList();
            var deployed = week.Where(run => run.Deployed).ToList();
            var last = week.LastOrDefault(run => run.OwnTotal > 0);
            return new LearningSummary(
                deployed.Sum(run => run.NewPhrasings),
                deployed.Count > 0 && last is not null ? last.WeekStart : null,
                deployed.Count > 0 && last is not null ? last.OwnLive : null,
                _candidates.Count(candidate => candidate.State == LearningStates.Pending),
                _runs.LastOrDefault(),
                _runs.LastOrDefault(run => run.Deployed && run.Base == baseStamp));
        }
    }

    /// <summary>
    /// Yeni model devreye girebilir mi? Genel testte araç bulma (top-3) hiç düşmemeli, ilk tahmin (top-1) en çok 0,3 puan
    /// oynayabilir ve ayrı tutulan söyleyişlerde açıkça iyileşmeli. Değilse nedeni döner.
    /// </summary>
    public static string? Gate(IntentScore generalBefore, IntentScore generalAfter, IntentScore ownBefore, IntentScore ownAfter)
    {
        if (generalAfter.Top3 < generalBefore.Top3)
        {
            return $"genel testte araç bulma düştü ({Rate(generalBefore.Top3Rate)} → {Rate(generalAfter.Top3Rate)})";
        }

        if (generalAfter.Top1Rate < generalBefore.Top1Rate - 0.003)
        {
            return $"genel testte ilk tahmin düştü ({Rate(generalBefore.Top1Rate)} → {Rate(generalAfter.Top1Rate)})";
        }

        if (ownAfter.Total == 0)
        {
            return "ölçecek ayrı söyleyiş yok";
        }

        return ownAfter.Top3 > ownBefore.Top3 || (ownAfter.Top3 == ownBefore.Top3 && ownAfter.Top1 > ownBefore.Top1)
            ? null
            : $"senin söyleyişlerinde iyileşme yok ({Rate(ownBefore.Top3Rate)} → {Rate(ownAfter.Top3Rate)})";
    }

    /// <summary>"%93,1" (bir ondalık).</summary>
    public static string Rate(double rate) => "%" + (rate * 100).ToString("0.0", CultureInfo.GetCultureInfo("tr-TR"));

    /// <summary>
    /// Bir söyleyişten üretilen benzer cümleler: her dördüncüsü ölçüm için ayrılır, kullanıcının kendi cümlesi her zaman
    /// eğitime girer.
    /// </summary>
    public static IReadOnlyList<LearnedPhrase> Split(LearningCandidate candidate, IReadOnlyList<string> paraphrases, int version)
    {
        var phrases = new List<LearnedPhrase> { new(candidate.Text, candidate.Label, Original: true, HeldOut: false, version) };
        phrases.AddRange(paraphrases.Select((text, index) => new LearnedPhrase(text, candidate.Label, Original: false, HeldOut: index % 4 == 3, version)));
        return phrases;
    }

    /// <summary>
    /// Dil modelinin cevabından benzer cümleler: numara, madde işareti ve tırnaklar atılır; asıl cümlenin aynısı, çok kısa ya
    /// da çok uzun olanlar ve tekrarlar alınmaz.
    /// </summary>
    public static IReadOnlyList<string> ParseParaphrases(string reply, string original, int limit = 8)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal) { Key(original) };
        var result = new List<string>();
        foreach (var raw in reply.ReplaceLineEndings("\n").Split('\n'))
        {
            var line = Bullet().Replace(raw.Trim(), "").Trim().Trim('"', '“', '”', '\'', '`', '*').Trim();
            var key = Key(line);
            if (line.Length < 8 || line.Length > 200 || line.EndsWith(':') || key.Split(' ').Length < 2 || !seen.Add(key))
            {
                continue;
            }

            result.Add(line);
            if (result.Count == limit)
            {
                break;
            }
        }

        return result;
    }

    /// <summary>{"text","label"} satırlarından cümleler (eğitim ve test verisi).</summary>
    public static List<IntentExample> ReadExamples(IEnumerable<string> files)
    {
        var examples = new List<IntentExample>();
        foreach (var file in files.Where(File.Exists))
        {
            foreach (var line in File.ReadLines(file))
            {
                if (line.Trim().Length == 0)
                {
                    continue;
                }

                try
                {
                    if (JsonNode.Parse(line) is { } node && node["text"]?.GetValue<string>() is { Length: > 0 } text
                        && node["label"]?.GetValue<string>() is { Length: > 0 } label)
                    {
                        examples.Add(new IntentExample(text, label));
                    }
                }
                catch (JsonException)
                {
                    // Bozuk satır atlanır.
                }
            }
        }

        return examples;
    }

    /// <summary>Etiketlere orantılı, tekrarlanabilir bir örneklem (eski verinin tekrarı için).</summary>
    public static List<IntentExample> Sample(IReadOnlyList<IntentExample> examples, int count, int seed)
    {
        if (examples.Count <= count)
        {
            return [.. examples];
        }

        var copy = examples.ToArray();
        new Random(seed).Shuffle(copy);
        return [.. copy.Take(count)];
    }

    /// <summary>Karşılaştırma anahtarı: niyet modelinin gördüğü biçim.</summary>
    public static string Key(string text) => IntentModel.Normalize(text);

    private void Prune()
    {
        // Yalnızca bu kaydın yazdığı model dosyaları silinir; en son devreye girenler kalır.
        var keep = _runs.Where(run => run.Deployed).Select(run => run.Version).OrderDescending().Take(KeptModels - 1).ToHashSet();
        foreach (var file in Directory.GetFiles(Path.Combine(_folder, "models"), "intent-v*.bin"))
        {
            var name = Path.GetFileNameWithoutExtension(file);
            if (int.TryParse(name.AsSpan("intent-v".Length), NumberStyles.Integer, CultureInfo.InvariantCulture, out var version)
                && !keep.Contains(version) && _runs.Any(run => run.Version == version))
            {
                File.Delete(file);
            }
        }
    }

    private List<T> Read<T>(string name)
    {
        var path = Path.Combine(_folder, name);
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize<List<T>>(File.ReadAllText(path), Options) ?? [] : [];
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    private void Save<T>(string name, List<T> items)
    {
        Directory.CreateDirectory(_folder);
        var path = Path.Combine(_folder, name);
        var temporary = path + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(items, Options));
        File.Move(temporary, path, overwrite: true);
    }

    [GeneratedRegex(@"^(\d+[\.\)\-:]|[-•*–])\s*")]
    private static partial Regex Bullet();
}
