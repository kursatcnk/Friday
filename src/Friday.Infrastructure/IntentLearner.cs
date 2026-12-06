using System.Security.Cryptography;
using Friday.Core;

namespace Friday.Infrastructure;

/// <summary>
/// Kendi kendine öğrenen Friday. Niyet modeli bir isteğin aracını kaçırıp dil modeli sonunda doğru aracı bulduğunda
/// (ya da sorun kaydında "yinelendi" diye görünen bir turda) o söyleyiş sıraya girer. Kullanıcı 10 dakika boşta kalınca
/// (ya da "kendini eğit" deyince): Gemma her söyleyişten benzer cümleler üretir, model bunlarla C# içinde ince ayarlanır
/// (<see cref="IntentTrainer"/>), 2.506 cümlelik ayrı testte ve ayrı tutulan söyleyişlerde eskisiyle karşılaştırılır.
/// Yalnızca genel testte kötüleşmeyen ve kullanıcının söyleyişlerinde iyileşen model devreye girer
/// (<see cref="IntentLearning.Gate"/>); kullanıcı bir cevaptan yakınırsa o söyleyiş öğrenilmez. Hiçbir şey dışarı çıkmaz.
/// </summary>
public sealed class IntentLearner : IDisposable
{
    /// <summary>Eski eğitim verisinden her turda karıştırılan cümle sayısı (unutmayı önler).</summary>
    public const int ReplaySample = 4000;

    /// <summary>Bir turda en çok kaç söyleyiş işlenir (Gemma her biri için birkaç saniye çalışır).</summary>
    public const int BatchLimit = 30;

    /// <summary>Bir söyleyişten istenen benzer cümle sayısı.</summary>
    public const int ParaphraseCount = 8;

    public static readonly TimeSpan IdleNeeded = TimeSpan.FromMinutes(10);

    /// <summary>Kendiliğinden denemeler arasındaki en kısa süre (devreye girmeyen tur hemen tekrarlanmasın).</summary>
    public static readonly TimeSpan RetryAfter = TimeSpan.FromHours(3);

    private static readonly string[] RetriedReasons = ["yinelendi", "yetmedi", "araçsız iddia"];

    private readonly Func<string, string, CancellationToken, Task<string>>? _complete;
    private readonly string _models;
    private readonly SemaphoreSlim _running = new(1, 1);
    private Timer? _timer;
    private DateTime _lastAttempt = DateTime.MinValue;
    private string? _baseStamp;

    /// <param name="store">Öğrenme kaydı (data\learning).</param>
    /// <param name="models">Program klasöründeki Models: intent.bin ve intent-data\ (eğitim ve test cümleleri).</param>
    /// <param name="complete">Gemma'ya tek soru (sistem, kullanıcı); null ise benzer cümle üretilemez ve öğrenme yapılmaz.</param>
    public IntentLearner(IntentLearning store, string models, Func<string, string, CancellationToken, Task<string>>? complete)
    {
        Store = store;
        _models = models;
        _complete = complete;
    }

    public IntentLearning Store { get; }

    /// <summary>Şu an kullanılan niyet modeli (testte ve ölçümde başka bir model verilebilir).</summary>
    public Func<IntentModel?> Current { get; init; } = () => ToolRouter.Learned;

    /// <summary>Devreye alınan modeli araç seçimine verir.</summary>
    public Action<IntentModel> Deploy { get; init; } = model => ToolRouter.Learned = model;

    /// <summary>Saat (sunum geçmişi eski tarihli turlar yazar).</summary>
    public Func<DateTime> Clock { get; init; } = () => DateTime.Now;

    /// <summary>Sorun kaydı (issues.jsonl); "yinelendi" turları da öğrenilecekler arasına alınır.</summary>
    public string? IssuesFile { get; set; }

    /// <summary>Kendiliğinden öğrenmeye başlanabilir mi (kullanıcı boşta, Friday boşta)?</summary>
    public Func<bool>? MayRun { get; set; }

    public bool Busy { get; private set; }

    /// <summary>Şu an ne yapıldığı ya da son turun sonucu (Beyin sayfası).</summary>
    public string Status { get; private set; } = "";

    public event EventHandler? Changed;

    /// <summary>Sesle istenen tur bitti; söylenecek sonuç.</summary>
    public event EventHandler<string>? Finished;

    /// <summary>Program klasöründeki temel modelin parmak izi; program güncellenip model değişirse eski öğrenilmişler kullanılmaz.</summary>
    public string BaseStamp => _baseStamp ??= Stamp(Path.Combine(_models, "intent.bin"));

    private string DataFolder => Path.Combine(_models, "intent-data");

    /// <summary>Daha önce devreye girmiş model varsa onu kullanır (açılışta bir kez).</summary>
    public void Activate()
    {
        if (Store.Live(BaseStamp) is { } run && IntentModel.TryLoad(Store.ModelPath(run.Version)) is { } model)
        {
            Deploy(model);
            FridayLog.Info($"Öğrenilmiş niyet modeli devrede: v{run.Version}");
        }
    }

    public void Start() => _timer ??= new Timer(_ => _ = TickAsync(), null, TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(5));

    /// <summary>
    /// Dil modelinin bir turda kullandığı araç: niyet modeli bunu önermediyse söyleyiş sıraya girer. Her turda gelen
    /// çekirdek araçlar (zaten hep gönderilir) öğrenilmez.
    /// </summary>
    public bool Observe(string question, string tool, string source = "kaçırdı")
    {
        if (ToolRouter.Core.Contains(tool) || Current() is not { } model
            || ToolRouter.Pick(model.Predict(question), ToolRouter.LearnedLimit, ToolRouter.LearnedThreshold, ToolRouter.LearnedConfidence).Contains(tool))
        {
            return false;
        }

        return Store.Observe(question, tool, source, Clock());
    }

    /// <summary>Kullanıcı cevaptan yakındı: o söyleyiş yanlış araçla öğrenilmesin.</summary>
    public bool Reject(string question) => Store.Reject(question);

    /// <summary>Sorun kaydında araç sonunda bulunmuş "yinelendi" turları sıraya alınır (daha önce görülenler atlanır).</summary>
    public int ImportIssues()
    {
        if (IssuesFile is not { } file)
        {
            return 0;
        }

        var added = 0;
        foreach (var issue in new IssueLog(file).All())
        {
            var tool = issue.Tools.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
            if (tool is not null && RetriedReasons.Any(reason => issue.Reason.Contains(reason, StringComparison.Ordinal))
                && !issue.Reason.StartsWith("kullanıcı", StringComparison.Ordinal) && Observe(issue.Question, tool, "sorun kaydı"))
            {
                added++;
            }
        }

        return added;
    }

    /// <summary>Konuşmada okunacak durum: bu hafta ne öğrenildi, sırada ne var.</summary>
    public string Describe()
    {
        var summary = Store.Summary(Clock(), BaseStamp);
        if (Busy)
        {
            return $"Şu an öğreniyorum: {Status}";
        }

        var text = summary.WeekPhrasings == 0
            ? "Bu hafta henüz yeni bir söyleyiş öğrenmedim."
            : $"Bu hafta {summary.WeekPhrasings} yeni söyleyiş öğrendim."
              + (summary is { WeekBefore: { } before, WeekAfter: { } after }
                  ? $" Senin söyleyişlerinde araç bulma önce yüzde {Whole(before)}, şimdi yüzde {Whole(after)}."
                  : "");
        if (summary.Pending > 0)
        {
            text += $" Sırada {summary.Pending} söyleyiş var; boşta kalınca öğrenirim ya da \"kendini eğit\" de.";
        }

        if (summary.Last is { Deployed: false, Note.Length: > 0 } last)
        {
            text += $" Son denemede yeni modeli devreye almadım: {last.Note}.";
        }

        return text;
    }

    /// <summary>
    /// Bir eğitim turu: sıradakiler için benzer cümleler, ince ayar, ölçüm, karar. Zaten çalışıyorsa ya da öğrenecek bir
    /// şey yoksa null döner.
    /// </summary>
    /// <param name="spoken">Sesle istendi: bitince sonuç söylenir.</param>
    public async Task<LearningRun?> LearnAsync(bool spoken, CancellationToken cancellationToken)
    {
        if (!await _running.WaitAsync(0, cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

        try
        {
            _lastAttempt = DateTime.Now;
            Busy = true;
            ImportIssues();
            var pending = Store.Pending.Take(BatchLimit).ToList();
            if (pending.Count == 0)
            {
                return Done(null, "Öğrenecek yeni söyleyiş yok.", spoken);
            }

            if (Current() is not { } current)
            {
                return Done(null, "Niyet modeli bulunamadı; öğrenemiyorum.", spoken);
            }

            if (_complete is null)
            {
                return Done(null, "Benzer cümle üretecek dil modeli yok; öğrenme bekliyor.", spoken);
            }

            var version = Store.NextVersion;
            var fresh = new List<LearnedPhrase>();
            var produced = 0;
            for (var index = 0; index < pending.Count; index++)
            {
                SetStatus($"Gemma benzer söyleyişler üretiyor ({index + 1}/{pending.Count})");
                var paraphrases = await ParaphraseAsync(pending[index], cancellationToken).ConfigureAwait(false);
                if (paraphrases is null)
                {
                    return Done(null, "Gemma'ya ulaşamadım; söyleyişler sırada, sonra yeniden denerim.", spoken);
                }

                produced += paraphrases.Count;
                fresh.AddRange(IntentLearning.Split(pending[index], paraphrases, version));
            }

            SetStatus("Model ince ayarlanıyor ve 2.506 cümlelik testte ölçülüyor");
            var (run, model) = await Task.Run(() => Train(current, version, pending.Count, produced, fresh, cancellationToken), cancellationToken)
                .ConfigureAwait(false);
            Store.Record(run, pending, fresh, run.Deployed ? model.ToBytes() : null);
            if (run.Deployed)
            {
                Deploy(model);
            }

            FridayLog.Info($"Öğrenme turu v{run.Version}: {(run.Deployed ? "devreye girdi" : "devreye girmedi, " + run.Note)}; "
                           + $"genel top-1 {IntentLearning.Rate(run.GeneralTop1Before)} → {IntentLearning.Rate(run.GeneralTop1After)}, "
                           + $"kendi söyleyişler {IntentLearning.Rate(run.OwnBefore)} → {IntentLearning.Rate(run.OwnAfter)}");
            return Done(run, Outcome(run), spoken);
        }
        catch (OperationCanceledException)
        {
            return Done(null, "Öğrenme yarıda kaldı.", spoken: false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            FridayLog.Warn("Öğrenme turu yapılamadı: " + exception.Message);
            return Done(null, "Öğrenme turu yapılamadı: " + exception.Message, spoken);
        }
        finally
        {
            Busy = false;
            _running.Release();
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Turun sonucu, söylenecek biçimde.</summary>
    public static string Outcome(LearningRun run) => run.Deployed
        ? $"Öğrendim: {run.NewPhrasings} yeni söyleyiş, {run.Paraphrases} benzer cümle. Senin söyleyişlerinde araç bulma önce yüzde {Whole(run.OwnBefore)}, "
          + $"şimdi yüzde {Whole(run.OwnAfter)}; genel testte gerileme yok. Yeni model devrede."
        : $"Yeni modeli devreye almadım: {run.Note}. Söyleyişler sırada kalıyor; daha fazla veriyle yeniden denerim.";

    private (LearningRun Run, IntentModel Model) Train(IntentModel current, int version, int phrasings, int produced, IReadOnlyList<LearnedPhrase> fresh,
        CancellationToken cancellationToken)
    {
        var started = Clock();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var phrases = Store.Phrases.Concat(fresh).ToList();
        var training = phrases.Where(phrase => !phrase.HeldOut).Select(phrase => new IntentExample(phrase.Text, phrase.Label)).ToList();
        var own = phrases.Where(phrase => phrase.HeldOut).Select(phrase => new IntentExample(phrase.Text, phrase.Label)).ToList();
        var replay = IntentLearning.Sample(IntentLearning.ReadExamples(Directory.Exists(DataFolder) ? Directory.GetFiles(DataFolder, "egitim-*.jsonl") : []),
            ReplaySample, version);
        var test = IntentLearning.ReadExamples([Path.Combine(DataFolder, "test.jsonl")]);
        if (test.Count == 0)
        {
            throw new InvalidDataException("Genel test cümleleri (Models\\intent-data\\test.jsonl) bulunamadı.");
        }

        var tuned = IntentTrainer.FineTune(current, training, replay, cancellation: cancellationToken);
        var generalBefore = IntentTrainer.Evaluate(current, test);
        var generalAfter = IntentTrainer.Evaluate(tuned, test);
        var ownBefore = IntentTrainer.Evaluate(current, own);
        var ownAfter = IntentTrainer.Evaluate(tuned, own);
        var weekStart = WeekStartModel(started) is { } start ? IntentTrainer.Evaluate(start, own) : ownBefore;
        var note = IntentLearning.Gate(generalBefore, generalAfter, ownBefore, ownAfter);
        var run = new LearningRun
        {
            Version = version,
            At = started,
            Base = BaseStamp,
            NewPhrasings = phrasings,
            Paraphrases = produced,
            GeneralTop1Before = generalBefore.Top1Rate,
            GeneralTop1After = generalAfter.Top1Rate,
            GeneralTop3Before = generalBefore.Top3Rate,
            GeneralTop3After = generalAfter.Top3Rate,
            OwnBefore = ownBefore.Top3Rate,
            OwnAfter = ownAfter.Top3Rate,
            WeekStart = weekStart.Top3Rate,
            OwnTotal = own.Count,
            Deployed = note is null,
            Note = note ?? "",
            Seconds = Math.Round(clock.Elapsed.TotalSeconds, 1)
        };
        return (run, tuned);
    }

    /// <summary>Bir hafta önce kullanılan model: o tarihten önce devreye giren son model, yoksa temel model.</summary>
    private IntentModel? WeekStartModel(DateTime now)
    {
        var before = Store.Runs.LastOrDefault(run => run.Deployed && run.Base == BaseStamp && run.At <= now.AddDays(-7));
        return before is not null && IntentModel.TryLoad(Store.ModelPath(before.Version)) is { } model
            ? model
            : IntentModel.TryLoad(Path.Combine(_models, "intent.bin"));
    }

    /// <summary>Gemma'dan benzer söyleyişler; dil modeline ulaşılamazsa null.</summary>
    private async Task<IReadOnlyList<string>?> ParaphraseAsync(LearningCandidate candidate, CancellationToken cancellationToken)
    {
        const string system = """
            Türkçe bir kullanıcının bir sesli asistana söylediği cümleyi yeniden yazıyorsun. Aynı isteği, aynı amacı ve aynı
            ayrıntıları koruyarak, farklı sözcüklerle ve farklı cümle yapılarıyla yeniden söyle: kimi kısa, kimi dolaylı, kimi
            günlük konuşma dilinde olsun. Yeni bilgi ekleme, isteği değiştirme, asistana hitap etme. Her satıra yalnızca bir
            cümle yaz; numara, açıklama ya da başlık ekleme.
            """;
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(90));
            var reply = await _complete!(system, $"Cümle: {candidate.Text}\nBu istek \"{candidate.Label}\" aracıyla yapılır.\n{ParaphraseCount} farklı söyleyiş yaz.",
                timeout.Token).ConfigureAwait(false);
            return IntentLearning.ParseParaphrases(reply, candidate.Text, ParaphraseCount);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or InvalidOperationException
                                              && !cancellationToken.IsCancellationRequested)
        {
            FridayLog.Warn("Benzer söyleyiş üretilemedi: " + exception.Message);
            return null;
        }
    }

    private async Task TickAsync()
    {
        try
        {
            if (Busy || DateTime.Now - _lastAttempt < RetryAfter || MayRun?.Invoke() != true)
            {
                return;
            }

            ImportIssues();
            if (Store.Pending.Count == 0 || await SystemProbe.CpuBusyAsync(TimeSpan.FromSeconds(2), CancellationToken.None).ConfigureAwait(false) > 0.5)
            {
                return;
            }

            await LearnAsync(spoken: false, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            FridayLog.Warn("Öğrenme zamanlayıcısı: " + exception.Message);
        }
    }

    private LearningRun? Done(LearningRun? run, string status, bool spoken)
    {
        Status = status;
        if (spoken)
        {
            Finished?.Invoke(this, status);
        }

        return run;
    }

    private void SetStatus(string status)
    {
        Status = status;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private static string Whole(double rate) => Math.Round(rate * 100).ToString(System.Globalization.CultureInfo.InvariantCulture);

    private static string Stamp(string file)
    {
        try
        {
            return File.Exists(file) ? Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file)))[..12] : "";
        }
        catch (IOException)
        {
            return "";
        }
    }

    public void Dispose()
    {
        _timer?.Dispose();
        _running.Dispose();
    }
}
