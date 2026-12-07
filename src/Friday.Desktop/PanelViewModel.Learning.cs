using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Friday.Core;

namespace Friday.Desktop;

/// <summary>Öğrenme listesinde bir söyleyiş: kullanıcının cümlesi, öğretilen araç ve durumu.</summary>
public sealed record LearningItemView(string Text, string Tool, string State, bool IsPending);

/// <summary>
/// Beyin sayfasının "Kendi kendine öğrenme" bölümü: bu hafta kaç söyleyiş öğrenildi, araç bulma nereden nereye çıktı,
/// turların grafiği, sıradaki ve öğrenilen söyleyişler, son turun kararı ve "Şimdi öğren" düğmesi.
/// </summary>
public sealed partial class PanelViewModel
{
    public ObservableCollection<LearningItemView> LearningItems { get; } = [];

    [ObservableProperty]
    private bool _hasLearning;

    [ObservableProperty]
    private string _learningHeadline = "";

    [ObservableProperty]
    private string _learningStatus = "";

    [ObservableProperty]
    private string _learningNote = "";

    [ObservableProperty]
    private IReadOnlyList<LearningPoint> _learningPoints = [];

    [ObservableProperty]
    private bool _hasLearningChart;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(LearnNowCommand))]
    private bool _canLearnNow;

    partial void OnIsBrainChanged(bool value)
    {
        if (value)
        {
            RefreshLearning();
        }
    }

    /// <summary>Öğrenme kaydı ya da servisin durumu değişti; Beyin sayfası açıksa bölüm yenilenir.</summary>
    public void RefreshLearning()
    {
        if (_actions.Learner is not { } learner)
        {
            HasLearning = false;
            return;
        }

        if (!IsBrain)
        {
            return;
        }

        HasLearning = true;
        var now = DateTime.Now;
        var store = learner.Store;
        var summary = store.Summary(now, learner.BaseStamp);
        LearningHeadline = summary.Headline();

        var runs = store.Runs.Where(run => run.OwnTotal > 0).TakeLast(12).ToList();
        var points = new List<LearningPoint>();
        if (runs.Count > 0)
        {
            points.Add(new LearningPoint("başta", runs[0].OwnBefore, runs[0].GeneralTop3Before, true));
            points.AddRange(runs.Select(run => new LearningPoint($"v{run.Version}", run.OwnLive, run.GeneralLive, run.Deployed)));
        }

        LearningPoints = points;
        HasLearningChart = points.Count > 1;

        var model = summary.Live is { } live
            ? $"Kullanılan model v{live.Version}: genel testte ilk tahmin {IntentLearning.Rate(live.GeneralTop1After)}, doğru araç ilk üçte {IntentLearning.Rate(live.GeneralTop3After)}"
            : "Kullanılan model: ilk eğitilen, henüz ince ayar yok";
        LearningStatus = learner.Busy
            ? learner.Status + "…"
            : $"{model} · sırada {summary.Pending} söyleyiş";
        LearningNote = summary.Last switch
        {
            null => "Doğru aracı geç bulduğum her istek sıraya girer; 10 dakika boşta kalınca öğrenirim.",
            { Deployed: false } last => $"Son tur (v{last.Version}, {ClipKinds.Ago(last.At, now)}) devreye girmedi: {last.Note}.",
            var last => $"Son tur (v{last.Version}, {ClipKinds.Ago(last.At, now)}): {last.NewPhrasings} söyleyiş, {last.Paraphrases} benzer cümle; "
                        + $"senin söyleyişlerinde {IntentLearning.Rate(last.OwnBefore)} → {IntentLearning.Rate(last.OwnAfter)}."
        };

        // Gizlenen söyleyişler sırada kalır ve öğrenilir; yalnızca burada gösterilmez.
        var pending = store.Pending.Where(candidate => !candidate.Hidden).OrderByDescending(candidate => candidate.At).Take(3)
            .Select(candidate => new LearningItemView(candidate.Text, candidate.Label, "sırada", true));
        var learned = store.Phrases.Where(phrase => phrase.Original && !store.IsHidden(phrase.Text)).Reverse().Take(5)
            .Select(phrase => new LearningItemView(phrase.Text, phrase.Label, $"v{phrase.Version}", false));
        Fill(LearningItems, pending.Concat(learned));
        CanLearnNow = !learner.Busy && summary.Pending > 0;
    }

    [RelayCommand(CanExecute = nameof(CanLearnNow))]
    private void LearnNow()
    {
        if (_actions.Learner is { } learner)
        {
            _ = learner.LearnAsync(spoken: false, CancellationToken.None);
            RefreshLearning();
        }
    }
}
