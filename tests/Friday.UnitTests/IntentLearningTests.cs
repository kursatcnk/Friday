using System.Text;
using Friday.Core;
using Friday.Infrastructure;

namespace Friday.UnitTests;

/// <summary>Küçük, sıfır ağırlıklı bir niyet modeli (testler için): her etiket eşit olasılıklı başlar.</summary>
internal static class TinyIntentModel
{
    /// <param name="chat">Sohbet etiketinin ("yok", ilk etiket) sabit terimi: büyükse model araçları kaçırır.</param>
    public static byte[] Bytes(IReadOnlyList<string> labels, int buckets = 4096, Func<int, sbyte>? weight = null, float chat = 0)
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(Encoding.ASCII.GetBytes("FIL1"));
            writer.Write(buckets);
            writer.Write(labels.Count);
            foreach (var label in labels)
            {
                var bytes = Encoding.UTF8.GetBytes(label);
                writer.Write(bytes.Length);
                writer.Write(bytes);
            }

            for (var index = 0; index < buckets; index++)
            {
                writer.Write(1f);
            }

            for (var index = 0; index < labels.Count; index++)
            {
                writer.Write(0.02f);
            }

            for (var index = 0; index < labels.Count; index++)
            {
                writer.Write(index == 0 ? chat : 0f);
            }

            for (var index = 0; index < labels.Count * buckets; index++)
            {
                writer.Write(weight?.Invoke(index) ?? 0);
            }
        }

        return stream.ToArray();
    }

    public static IntentModel Model(params string[] labels) => IntentModel.Load(Bytes(labels));
}

public class IntentTrainerTests
{
    [Fact]
    public void SavesTheModelInItsOwnFileFormat()
    {
        var bytes = TinyIntentModel.Bytes(["yok", "zamanlayici", "hatirla"], 512, index => (sbyte)((index * 37 % 255) - 127));
        var model = IntentModel.Load(bytes);
        Assert.Equal(bytes, model.ToBytes());
    }

    [Fact]
    public void RequantizingTheSameWeightsKeepsThePredictions()
    {
        var model = IntentModel.Load(TinyIntentModel.Bytes(["yok", "zamanlayici", "hatirla"], 512, index => (sbyte)((index * 37 % 255) - 127)));
        var (weights, bias) = model.Dense();
        var copy = model.With(model.Labels, weights, bias);
        foreach (var text in (string[])["on dakika sonra haber ver", "laktoza toleransım düşük", "nasılsın"])
        {
            var before = model.Predict(text);
            var after = copy.Predict(text);
            Assert.Equal(before[0].Label, after[0].Label);
            Assert.Equal(before[0].Probability, after[0].Probability, 0.01);
        }
    }

    [Fact]
    public void VectorIsNormalized()
    {
        var model = TinyIntentModel.Model("yok", "zamanlayici");
        var (buckets, values) = model.Vector("makarnayı ocağa koydum, on dakika sonra haber ver");
        Assert.Equal(buckets.Length, values.Length);
        Assert.Equal(1, Math.Sqrt(values.Sum(value => value * value)), 6);
        Assert.Equal(buckets.Order(), buckets);
    }

    [Fact]
    public void FineTuningTeachesAMissedPhrasingAndItsVariants()
    {
        var model = TinyIntentModel.Model("yok", "zamanlayici", "hatirla");
        IntentExample[] fresh =
        [
            new("makarnayı ocağa koydum, on dakika sonra haber ver", "zamanlayici"),
            new("çay demlendi mi, beş dakika sonra söyler misin", "zamanlayici"),
            new("laktoza toleransım düşük, aklında olsun", "hatirla"),
            new("fıstığa alerjim var, bunu unutma", "hatirla")
        ];
        IntentExample[] replay = [new("nasılsın bugün", "yok"), new("bana bir fıkra anlat", "yok"), new("teşekkür ederim dostum", "yok")];

        var tuned = IntentTrainer.FineTune(model, fresh, replay);

        Assert.Equal(fresh.Length + replay.Length, IntentTrainer.Evaluate(tuned, [.. fresh, .. replay]).Top1);
        Assert.Equal("zamanlayici", tuned.Predict("makarna ocakta, on dakika sonra haber verir misin")[0].Label);
        Assert.Equal("hatirla", tuned.Predict("laktoza karşı toleransım düşük, aklında tut")[0].Label);
        Assert.Equal("yok", model.Labels[0]);
    }

    [Fact]
    public void FineTuningCanOpenANewTool()
    {
        var model = TinyIntentModel.Model("yok", "zamanlayici");
        IntentExample[] fresh =
        [
            new("spotify açılınca sesi otuz yap", "otomasyon"),
            new("discord kapanınca odak modunu aç", "otomasyon"),
            new("on dakika sonra haber ver", "zamanlayici")
        ];

        var tuned = IntentTrainer.FineTune(model, fresh, [new IntentExample("nasılsın", "yok")]);

        Assert.Contains("otomasyon", tuned.Labels);
        Assert.Equal("otomasyon", tuned.Predict("spotify açılınca sesi otuz yap")[0].Label);
        Assert.Equal(tuned.ToBytes(), IntentModel.Load(tuned.ToBytes()).ToBytes());
    }

    [Fact]
    public void EvaluateCountsTopOneAndTopThree()
    {
        var model = TinyIntentModel.Model("yok", "a", "b", "c");
        // Sıfır ağırlıklı modelde sıralama etiket sırasıdır: yok, a, b, c.
        var score = IntentTrainer.Evaluate(model, [new("bir iki", "yok"), new("üç dört", "b"), new("beş altı", "c"), new("yedi sekiz", "bilinmeyen")]);
        Assert.Equal(new IntentScore(4, 1, 2), score);
        Assert.Equal(0.25, score.Top1Rate);
        Assert.Equal(0.5, score.Top3Rate);
    }

    /// <summary>
    /// Gerçek model ve gerçek veri (program klasöründe varsa): insan cümlelerinin yarısı öğretilince genel testte araç bulma
    /// düşmez, öğretilenler ilk tahminde bulunur.
    /// </summary>
    [Fact]
    public void RealModelLearnsWithoutForgetting()
    {
        var models = Path.Combine(AppContext.BaseDirectory, "Models");
        var data = Path.Combine(models, "intent-data");
        if (IntentModel.TryLoad(Path.Combine(models, "intent.bin")) is not { } model || !File.Exists(Path.Combine(data, "test.jsonl")))
        {
            return;
        }

        var test = IntentLearning.ReadExamples([Path.Combine(data, "test.jsonl")]);
        var replay = IntentLearning.Sample(IntentLearning.ReadExamples(Directory.GetFiles(data, "egitim-*.jsonl")), 1500, 1);
        IntentExample[] fresh =
        [
            new("hafızana yaz, laktoza toleransım düşük", "hatirla"),
            new("yarım saat sonra süt almaya gideceğim, hatırlat", "zamanlayici"),
            new("steam'de güncellenmesi gereken oyunlarım var mı", "ekrana_bak")
        ];

        var tuned = IntentTrainer.FineTune(model, fresh.Where(example => model.Labels.Contains(example.Label)).ToList(), replay);

        var before = IntentTrainer.Evaluate(model, test);
        var after = IntentTrainer.Evaluate(tuned, test);
        Assert.True(after.Top3Rate >= before.Top3Rate - 0.005, $"genel test {before.Top3Rate:P1} → {after.Top3Rate:P1}");
        foreach (var example in fresh.Where(example => model.Labels.Contains(example.Label)))
        {
            Assert.Contains(example.Label, tuned.Predict(example.Text).Take(3).Select(pair => pair.Label));
        }
    }
}

public sealed class IntentLearningStoreTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    private IntentLearning Store() => new(Path.Combine(_temp.Path, "learning"));

    private static readonly DateTime Now = new(2026, 12, 5, 15, 0, 0);

    [Fact]
    public void QueuesEachMissedPhrasingOnce()
    {
        var store = Store();
        Assert.True(store.Observe("makarnayı ocağa koydum, on dakika sonra haber ver", "zamanlayici", "kaçırdı", Now));
        Assert.False(store.Observe("Makarnayı ocağa koydum; on dakika sonra haber ver!", "zamanlayici", "kaçırdı", Now));
        Assert.False(store.Observe("selam", "zamanlayici", "kaçırdı", Now));
        Assert.False(store.Observe("nasılsın bugün", IntentModel.NoTool, "kaçırdı", Now));
        Assert.False(store.Observe(new string('a', 120) + " " + new string('b', 120), "web_ara", "kaçırdı", Now));
        Assert.Single(Store().Pending);
    }

    [Fact]
    public void AComplaintKeepsAPhrasingFromBeingLearned()
    {
        var store = Store();
        store.Observe("yarın saat 3'te süt almaya gideceğim", "zamanlayici", "kaçırdı", Now);
        Assert.True(store.Reject("Yarın saat 3'te süt almaya gideceğim."));
        Assert.Empty(store.Pending);
        Assert.False(store.Observe("yarın saat 3'te süt almaya gideceğim", "hatirlatici", "kaçırdı", Now));
        Assert.Equal(LearningStates.Rejected, Assert.Single(store.Candidates).State);
    }

    [Fact]
    public void ADeployedRunStoresTheModelAndMarksPhrasingsLearned()
    {
        var store = Store();
        store.Observe("makarnayı ocağa koydum, on dakika sonra haber ver", "zamanlayici", "kaçırdı", Now);
        store.Observe("laktoza toleransım düşük, aklında olsun", "hatirla", "kaçırdı", Now);
        var first = store.Pending[0];
        var phrases = IntentLearning.Split(first, ["a b c d e", "f g h i j", "k l m n o", "p r s t u"], 1);
        store.Record(new LearningRun { Version = 1, At = Now, Base = "taban", NewPhrasings = 1, Deployed = true, OwnTotal = 1 }, [first], phrases, [1, 2, 3]);

        var reopened = Store();
        Assert.Equal(1, reopened.Live("taban")?.Version);
        Assert.Null(reopened.Live("başka"));
        Assert.Equal([1, 2, 3], File.ReadAllBytes(reopened.ModelPath(1)));
        Assert.Equal("laktoza toleransım düşük, aklında olsun", Assert.Single(reopened.Pending).Text);
        Assert.Equal(1, reopened.Candidates.Single(candidate => candidate.State == LearningStates.Learned).Version);
        Assert.Equal(5, reopened.Phrases.Count);
        Assert.Equal(2, reopened.NextVersion);
    }

    [Fact]
    public void AHiddenPhrasingIsStillLearnedAndStaysHidden()
    {
        var store = Store();
        store.Observe("masa üstündeki ödev pdf'ini açar mısın", "dosya_bul", "kaçırdı", Now);
        // Beyin sayfasında gösterilmesin: kayıtta işaretlenir, söyleyiş silinmez.
        var file = Path.Combine(_temp.Path, "learning", "candidates.json");
        var list = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(file))!.AsArray();
        list[0]!["Hidden"] = true;
        File.WriteAllText(file, list.ToJsonString());

        var reopened = Store();
        var hidden = Assert.Single(reopened.Pending);
        Assert.True(hidden.Hidden);
        Assert.True(reopened.IsHidden("Masa üstündeki ödev PDF'ini açar mısın?"));
        Assert.False(reopened.IsHidden("makarnayı ocağa koydum, on dakika sonra haber ver"));

        var phrases = IntentLearning.Split(hidden, ["a b c d e", "f g h i j", "k l m n o", "p r s t u"], 1);
        reopened.Record(new LearningRun { Version = 1, At = Now, Base = "taban", NewPhrasings = 1, Deployed = true, OwnTotal = 1 }, [hidden], phrases, [1]);

        var learned = Store();
        Assert.Empty(learned.Pending);
        Assert.Contains(learned.Phrases, phrase => phrase.Original && phrase.Text == hidden.Text);
        Assert.True(learned.IsHidden(hidden.Text));
    }

    [Fact]
    public void ARejectedRunLeavesPhrasingsWaiting()
    {
        var store = Store();
        store.Observe("makarnayı ocağa koydum, on dakika sonra haber ver", "zamanlayici", "kaçırdı", Now);
        store.Record(new LearningRun { Version = 1, At = Now, Deployed = false, Note = "genel testte araç bulma düştü" }, store.Pending, [], [9]);

        Assert.Single(store.Pending);
        Assert.Empty(store.Phrases);
        Assert.False(File.Exists(store.ModelPath(1)));
        Assert.Null(store.Live(""));
    }

    [Fact]
    public void KeepsOnlyTheLatestModels()
    {
        var store = Store();
        for (var version = 1; version <= 6; version++)
        {
            store.Record(new LearningRun { Version = version, At = Now.AddHours(version), Deployed = true }, [], [], [(byte)version]);
        }

        var kept = Directory.GetFiles(Path.Combine(_temp.Path, "learning", "models")).Select(Path.GetFileName).Order().ToList();
        Assert.Equal(["intent-v3.bin", "intent-v4.bin", "intent-v5.bin", "intent-v6.bin"], kept);
    }

    [Fact]
    public void SummarizesTheWeek()
    {
        var store = Store();
        store.Record(new LearningRun { Version = 1, At = Now.AddDays(-9), NewPhrasings = 7, Deployed = true, OwnTotal = 4, OwnBefore = 0.2, OwnAfter = 0.5 }, [], [], [1]);
        store.Record(new LearningRun { Version = 2, At = Now.AddDays(-3), NewPhrasings = 4, Deployed = true, OwnTotal = 8, OwnBefore = 0.5, OwnAfter = 0.75, WeekStart = 0.4 }, [], [], [2]);
        store.Record(new LearningRun { Version = 3, At = Now.AddDays(-1), NewPhrasings = 3, Deployed = false, OwnTotal = 9, OwnBefore = 0.74, OwnAfter = 0.8, WeekStart = 0.42, Note = "x" }, [], [], null);
        store.Record(new LearningRun { Version = 4, At = Now.AddHours(-2), NewPhrasings = 1, Deployed = true, OwnTotal = 10, OwnBefore = 0.74, OwnAfter = 0.79, WeekStart = 0.41 }, [], [], [4]);
        store.Observe("şu tablodaki rakamları not et", "ekran_metni", "kaçırdı", Now);

        var summary = store.Summary(Now, "");
        Assert.Equal(5, summary.WeekPhrasings);
        Assert.Equal(1, summary.Pending);
        Assert.Equal("Bu hafta 5 yeni söyleyiş öğrendim, araç bulma %41 → %79.", summary.Headline());
        Assert.Equal(4, summary.Live?.Version);
    }

    [Fact]
    public void SaysSoWhenNothingWasLearned()
    {
        Assert.StartsWith("Bu hafta öğrenecek bir şey çıkmadı", new LearningSummary(0, null, null, 0, null, null).Headline(), StringComparison.Ordinal);
        Assert.StartsWith("Bu hafta henüz bir şey öğrenmedim; sırada 3 söyleyiş", new LearningSummary(0, null, null, 3, null, null).Headline(), StringComparison.Ordinal);
    }

    [Fact]
    public void TheGateNeverLetsAWorseModelIn()
    {
        var general = new IntentScore(1000, 520, 740);
        var own = new IntentScore(10, 5, 6);
        Assert.Null(IntentLearning.Gate(general, new IntentScore(1000, 521, 741), own, new IntentScore(10, 8, 9)));
        Assert.Contains("araç bulma düştü", IntentLearning.Gate(general, new IntentScore(1000, 530, 739), own, new IntentScore(10, 9, 10)));
        Assert.Contains("ilk tahmin düştü", IntentLearning.Gate(general, new IntentScore(1000, 515, 745), own, new IntentScore(10, 9, 10)));
        Assert.Null(IntentLearning.Gate(general, new IntentScore(1000, 518, 740), own, new IntentScore(10, 6, 6)));
        Assert.Contains("iyileşme yok", IntentLearning.Gate(general, general, own, own));
        Assert.Contains("ayrı söyleyiş yok", IntentLearning.Gate(general, general, new IntentScore(0, 0, 0), new IntentScore(0, 0, 0)));
    }

    [Fact]
    public void ReadsParaphrasesFromTheModelReply()
    {
        const string reply = """
            İşte farklı söyleyişler:
            1. Makarna ocakta, on dakika sonra bana haber verir misin?
            2) "On dakika sonra makarnaya bakmamı hatırlat."
            - On dakika sonra makarnaya bakmamı hatırlat
            • makarnayı ocağa koydum, on dakika sonra haber ver
            * Tamam
            3. Ocaktaki makarna için on dakikalık bir uyarı kurar mısın?
            """;
        var paraphrases = IntentLearning.ParseParaphrases(reply, "Makarnayı ocağa koydum, on dakika sonra haber ver.");
        Assert.Equal(
        [
            "Makarna ocakta, on dakika sonra bana haber verir misin?",
            "On dakika sonra makarnaya bakmamı hatırlat.",
            "Ocaktaki makarna için on dakikalık bir uyarı kurar mısın?"
        ], paraphrases);
    }

    [Fact]
    public void HoldsOutEveryFourthParaphraseButNeverTheUsersOwnSentence()
    {
        var candidate = new LearningCandidate("asıl cümle burada", "zamanlayici", Now, "kaçırdı");
        var phrases = IntentLearning.Split(candidate, ["b1 x", "b2 x", "b3 x", "b4 x", "b5 x", "b6 x", "b7 x", "b8 x"], 3);
        Assert.Equal(9, phrases.Count);
        Assert.True(phrases[0] is { Original: true, HeldOut: false, Version: 3 });
        Assert.Equal(["b4 x", "b8 x"], phrases.Where(phrase => phrase.HeldOut).Select(phrase => phrase.Text));
    }
}

public class LearningSentenceTests
{
    [Theory]
    [InlineData("kendini eğit", "egit")]
    [InlineData("Friday, kendini eğit", "egit")]
    [InlineData("hadi kendini geliştir", "egit")]
    [InlineData("şimdi öğren", "egit")]
    [InlineData("kaçırdıklarını öğren", "egit")]
    [InlineData("Hey Friday, kendi kendine neler öğrendin?", "durum")]
    [InlineData("öğrenme durumun ne", "durum")]
    [InlineData("kendi kendine öğrenme nasıl", "durum")]
    public void UnderstandsLearningRequests(string sentence, string action)
    {
        var command = QuickIntents.Match(sentence);
        Assert.NotNull(command);
        Assert.Equal("ogrenme", command.Tool);
        Assert.Equal(action, command.Arguments["islem"]);
    }

    [Theory]
    [InlineData("bugün okulda ne öğrendin")]
    [InlineData("bu hafta ne öğrendin")]
    [InlineData("çocuğa yüzmeyi öğret")]
    [InlineData("kendini tanıt")]
    public void LeavesOtherSentencesAlone(string sentence) =>
        Assert.NotEqual("ogrenme", QuickIntents.Match(sentence)?.Tool);
}

public sealed class IntentLearnerTests : IDisposable
{
    // Sıfır ağırlıklı başlangıçta sıralama: yok (sabit terimi büyük), hava, muzik, takvim… Asıl araçlar ilk üçte değil.
    // "alerji" uydurma bir araçtır: hatirla gibi her soruda giden çekirdek araçlar öğrenilmez.
    private static readonly string[] Labels = ["yok", "hava", "muzik", "takvim", "zamanlayici", "alerji"];

    private readonly TempDirectory _temp = new();
    private readonly string _models;
    private IntentModel _current = IntentModel.Load(TinyIntentModel.Bytes(Labels, chat: 2));

    public IntentLearnerTests()
    {
        _models = Path.Combine(_temp.Path, "Models");
        Directory.CreateDirectory(Path.Combine(_models, "intent-data"));
        File.WriteAllBytes(Path.Combine(_models, "intent.bin"), TinyIntentModel.Bytes(Labels, chat: 2));
        File.WriteAllLines(Path.Combine(_models, "intent-data", "egitim-a.jsonl"),
        [
            """{"text": "nasılsın bugün", "label": "yok"}""",
            """{"text": "bana bir fıkra anlat", "label": "yok"}""",
            """{"text": "beş dakika sonra çayı söyle", "label": "zamanlayici"}""",
            """{"text": "fıstığa alerjim var bunu unutma", "label": "alerji"}"""
        ]);
        File.WriteAllLines(Path.Combine(_models, "intent-data", "test.jsonl"),
        [
            """{"text": "naber nasıl gidiyor", "label": "yok"}""",
            """{"text": "on dakika sonra makarnaya bakmamı söyle", "label": "zamanlayici"}""",
            """{"text": "laktoz dokunuyor bana bunu aklında tut", "label": "alerji"}"""
        ]);
    }

    public void Dispose() => _temp.Dispose();

    private IntentLearner Learner(Func<string, string, CancellationToken, Task<string>>? complete) =>
        new(new IntentLearning(Path.Combine(_temp.Path, "learning")), _models, complete)
        {
            Current = () => _current,
            Deploy = model => _current = model
        };

    private static Task<string> Paraphrases(string system, string user, CancellationToken cancellationToken) =>
        Task.FromResult(user.Contains("makarna", StringComparison.Ordinal)
            ? """
              makarna ocakta, on dakika sonra haber ver
              on dakika sonra makarnaya bakmamı söyle
              makarnayı on dakika sonra kontrol etmemi hatırlat
              on dakika sonra makarna için uyar
              ocaktaki makarnayı on dakikaya unutma
              makarna on dakika sonra pişer, haber ver
              """
            : """
              laktoza toleransım az, aklında olsun
              laktoz bana dokunuyor, bunu unutma
              süt ürünlerine toleransım düşük, aklında tut
              laktoza dayanıksızım, bunu bil
              laktoz konusunda hassasım, aklında olsun
              laktoz tolere edemiyorum, hafızana yaz
              """);

    [Fact]
    public void QueuesOnlyWhatTheModelMissed()
    {
        var learner = Learner(Paraphrases);
        Assert.True(learner.Observe("makarnayı ocağa koydum, on dakika sonra haber ver", "zamanlayici"));
        Assert.False(learner.Observe("şu sayfada ne yazıyor", ToolRouter.Core[0]));
        Assert.Single(learner.Store.Pending);
    }

    [Fact]
    public async Task LearnsParaphrasesAndDeploysABetterModel()
    {
        var learner = Learner(Paraphrases);
        string? said = null;
        learner.Finished += (_, message) => said = message;
        learner.Observe("makarnayı ocağa koydum, on dakika sonra haber ver", "zamanlayici");
        learner.Observe("laktoza toleransım düşük, aklında olsun", "alerji");
        var before = _current;

        var run = await learner.LearnAsync(spoken: true, CancellationToken.None);

        Assert.NotNull(run);
        Assert.True(run.Deployed, run.Note);
        Assert.NotSame(before, _current);
        Assert.Equal(2, run.NewPhrasings);
        Assert.Equal(12, run.Paraphrases);
        Assert.True(run.OwnAfter > run.OwnBefore);
        Assert.Equal(1, learner.Store.Live(learner.BaseStamp)?.Version);
        Assert.Empty(learner.Store.Pending);
        Assert.StartsWith("Öğrendim: 2 yeni söyleyiş, 12 benzer cümle.", said, StringComparison.Ordinal);
        Assert.Equal("zamanlayici", _current.Predict("makarnayı ocağa koydum, on dakika sonra haber ver")[0].Label);
        Assert.Contains("Bu hafta 2 yeni söyleyiş öğrendim.", learner.Describe(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task WaitsWhenGemmaCannotBeReached()
    {
        var learner = Learner((_, _, _) => throw new HttpRequestException("bağlantı yok"));
        learner.Observe("makarnayı ocağa koydum, on dakika sonra haber ver", "zamanlayici");
        var before = _current;

        Assert.Null(await learner.LearnAsync(spoken: false, CancellationToken.None));

        Assert.Same(before, _current);
        Assert.Single(learner.Store.Pending);
        Assert.Empty(learner.Store.Runs);
        Assert.StartsWith("Gemma'ya ulaşamadım", learner.Status, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SaysWhenThereIsNothingToLearn()
    {
        var learner = Learner(Paraphrases);
        Assert.Null(await learner.LearnAsync(spoken: false, CancellationToken.None));
        Assert.Equal("Öğrenecek yeni söyleyiş yok.", learner.Status);
    }

    [Fact]
    public void ImportsRetriedTurnsFromTheIssueLog()
    {
        var issues = new IssueLog(Path.Combine(_temp.Path, "issues.jsonl"));
        issues.Record(new Issue(DateTime.Now, "Hafızana yaz, laktoza toleransım düşük.", "Tamam", "hatirla", 1.2, "araçsız iddia, yinelendi"));
        issues.Record(new Issue(DateTime.Now, "Yarım saat sonra süt almaya gideceğim. Hatırlat.", "Tamam", "zamanlayici, hatirla", 2.3, "araçlar yetmedi, yinelendi"));
        issues.Record(new Issue(DateTime.Now, "Fıstığa alerjim var, bunu bil.", "Bunu yapamam", "alerji", 3.1, "yapamam dedi, yinelendi"));
        issues.Record(new Issue(DateTime.Now, "teşekkür ederim dostum", "Rica ederim", "", 9.8, "yavaş (9.8 sn)"));
        issues.Record(new Issue(DateTime.Now, "bunu hatırla lütfen", "Tamam", "hatirla", 0, "kullanıcı: \"olmadı\""));
        var learner = Learner(Paraphrases);
        learner.IssuesFile = issues.File;

        Assert.Equal(2, learner.ImportIssues());
        Assert.Equal(0, learner.ImportIssues());
        Assert.Equal(["zamanlayici", "alerji"], learner.Store.Pending.Select(candidate => candidate.Label));
        Assert.All(learner.Store.Pending, candidate => Assert.Equal("sorun kaydı", candidate.Source));
    }
}
