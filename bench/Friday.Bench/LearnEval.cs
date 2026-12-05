using System.Diagnostics;
using System.Globalization;
using Friday.Core;
using Friday.Infrastructure;

namespace Friday.Bench;

/// <summary>
/// Kendi kendine öğrenmenin ölçümü (dil modeli gerekmez): insan cümlelerinin yarısı "Friday'in kaçırdığı söyleyişler"
/// gibi modele öğretilir, diğer yarısında ve 2.506 cümlelik genel testte önce/sonra başarısı karşılaştırılır. Birkaç ayar
/// denenir; genel test düşmeden insan cümleleri yükseliyorsa ince ayar işe yarıyor demektir.
/// Kullanım: --learn-eval training/intent/data
/// </summary>
internal static class LearnEval
{
    public static int Run(string folder)
    {
        if (ToolRouter.Learned is not { } model)
        {
            Console.WriteLine("Niyet modeli bulunamadı (Models/intent.bin).");
            return 1;
        }

        var replay = IntentLearning.ReadExamples(Directory.GetFiles(folder, "egitim-*.jsonl"));
        var test = IntentLearning.ReadExamples([Path.Combine(folder, "test.jsonl")]);
        var human = IntentLearning.ReadExamples([Path.Combine(folder, "insan.jsonl")]);
        var fresh = human.Where((_, index) => index % 2 == 0).ToList();
        var held = human.Where((_, index) => index % 2 == 1).ToList();
        Console.WriteLine($"Tekrar verisi {replay.Count}, genel test {test.Count}, öğretilen {fresh.Count}, ayrı tutulan {held.Count} cümle.");

        static string Rate(IntentScore score) =>
            string.Create(CultureInfo.InvariantCulture, $"top1 {score.Top1Rate:P1} top3 {score.Top3Rate:P1}");

        var generalBefore = IntentTrainer.Evaluate(model, test);
        var heldBefore = IntentTrainer.Evaluate(model, held);
        var freshBefore = IntentTrainer.Evaluate(model, fresh);
        Console.WriteLine($"Önce   genel {Rate(generalBefore)} | ayrı {Rate(heldBefore)} | öğretilen {Rate(freshBefore)}");

        foreach (var (rate, anchor, epochs, sample) in ((double, double, int, int)[])
                 [(0.8, 0.01, 4, 4000), (0.4, 0.02, 4, 4000), (1.6, 0.01, 4, 4000), (0.8, 0.01, 4, 8000)])
        {
            var clock = Stopwatch.StartNew();
            var options = new IntentTrainingOptions { Rate = rate, Anchor = anchor, Epochs = epochs };
            var tuned = IntentTrainer.FineTune(model, fresh, IntentLearning.Sample(replay, sample, 7), options);
            var seconds = clock.Elapsed.TotalSeconds;
            var general = IntentTrainer.Evaluate(tuned, test);
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"hız {rate} bağ {anchor} tur {epochs} örnek {sample}: genel {Rate(general)} | ayrı {Rate(IntentTrainer.Evaluate(tuned, held))} | öğretilen {Rate(IntentTrainer.Evaluate(tuned, fresh))} | {seconds:0.0} sn"));
        }

        return 0;
    }

    /// <summary>
    /// Gerçek bir öğrenme turu (geçici klasörde; kullanıcı verisine dokunmaz): Friday'in kendi Ollama'sı 11435'te açılır,
    /// birkaç dolaylı söyleyiş sıraya konur, Gemma benzerlerini üretir, model ince ayarlanır ve devreye alma kararı yazılır.
    /// </summary>
    public static async Task<int> RunLiveAsync()
    {
        (string Text, string Tool)[] missed =
        [
            ("çay demleniyor, yedi dakika sonra beni bir dürt", "zamanlayici"),
            ("dün akşamki dönerle kola 260 tutmuştu, onu da yaz", "harcama"),
            ("geçen sefer bana hangi diziyi önermiştin", "gecmis"),
            ("şu açık sözleşmede fesih maddesi ne diyor", "onumdeki")
        ];
        var folder = Path.Combine(Path.GetTempPath(), "friday-learn-live-" + DateTime.Now.ToString("HHmmss", CultureInfo.InvariantCulture));
        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        using var server = new OllamaServer(FridayPaths.Resolve(), http);
        var settings = new FridaySettings();
        await server.EnsureRunningAsync(11435, CancellationToken.None);
        await server.EnsureTextModelAsync(settings.OllamaModel, settings.TextModelSource(), CancellationToken.None);
        var chat = new OllamaChatClient(http, server);
        var store = new IntentLearning(Path.Combine(folder, "learning"));
        var models = Path.Combine(AppContext.BaseDirectory, "Models");
        IntentModel? current = ToolRouter.Learned;
        var learner = new IntentLearner(store, models, (system, user, token) => chat.CompleteAsync(settings.OllamaModel, system, user, null, null, token))
        {
            Current = () => current,
            Deploy = model => current = model
        };
        foreach (var (text, tool) in missed)
        {
            var top = string.Join(", ", current!.Predict(text).Take(3).Select(pair => pair.Label));
            Console.WriteLine($"\"{text}\" → {tool} (model şimdi: {top})");
            store.Observe(text, tool, "ölçüm", DateTime.Now);
        }

        var clock = Stopwatch.StartNew();
        var run = await learner.LearnAsync(spoken: false, CancellationToken.None);
        Console.WriteLine($"Durum: {learner.Status} ({clock.Elapsed.TotalSeconds:0} sn)");
        if (run is null)
        {
            return 1;
        }

        foreach (var phrase in store.Phrases.Where(phrase => !phrase.Original))
        {
            Console.WriteLine($"  {(phrase.HeldOut ? "[ayrı]" : "      ")} {phrase.Label,-12} {phrase.Text}");
        }

        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"v{run.Version}: {(run.Deployed ? "devreye girdi" : "girmedi: " + run.Note)} | genel top1 {run.GeneralTop1Before:P1} → {run.GeneralTop1After:P1}, "
            + $"top3 {run.GeneralTop3Before:P1} → {run.GeneralTop3After:P1} | ayrı tutulan ({run.OwnTotal}) {run.OwnBefore:P0} → {run.OwnAfter:P0} | eğitim {run.Seconds} sn"));
        foreach (var (text, tool) in missed)
        {
            Console.WriteLine($"  sonra \"{text}\" → {string.Join(", ", current!.Predict(text).Take(3).Select(pair => pair.Label))}");
        }

        return 0;
    }
}
