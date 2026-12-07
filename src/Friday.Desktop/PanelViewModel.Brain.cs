using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Friday.Core;

namespace Friday.Desktop;

/// <summary>Bir turun tek adımı: turun başından beri geçen süre, türü ve açıklaması.</summary>
public sealed record BrainStepView(string Time, string Kind, string Text);

/// <summary>Bir isteğin Friday'in içinden geçişi (Beyin sayfasındaki kart ve geçmiş satırı).</summary>
public sealed record BrainTurnView(string Question, string Path, bool IsQuick, string Total, string First, string Privacy, bool IsPrivate,
    IReadOnlyList<BrainStepView> Steps, string At, double TotalMilliseconds);

/// <summary>
/// "Beyin" sayfası: her isteğin hangi yoldan cevaplandığını (hızlı yol, birleşik komut, dil modeli), atılan adımları, ilk
/// sözün ve bütün cevabın süresini ve bilgisayardan bir şey çıkıp çıkmadığını canlı gösterir. Friday'in nasıl
/// düşündüğü eskiden yalnızca günlük dosyasında görülebiliyordu.
/// </summary>
public sealed partial class PanelViewModel
{
    public ObservableCollection<BrainTurnView> BrainTurns { get; } = [];

    [ObservableProperty]
    private BrainTurnView? _brainLast;

    [ObservableProperty]
    private string _brainSummary = "Henüz bir istek yok. Friday'e bir şey sor; her adım burada görünecek.";

    [ObservableProperty]
    private string _brainQuickShare = "—";

    [ObservableProperty]
    private string _brainAverage = "—";

    [ObservableProperty]
    private string _brainOutbound = "—";

    public bool HasBrainTurn => BrainLast is not null;

    partial void OnBrainLastChanged(BrainTurnView? value) => OnPropertyChanged(nameof(HasBrainTurn));

    /// <summary>Açılışta: önceki oturumlardan kalan istekler (eskiden yeniye).</summary>
    public void LoadBrainTurns(IEnumerable<TurnTrace> traces)
    {
        foreach (var trace in traces)
        {
            OnTurnTraced(trace);
        }
    }

    /// <summary>Sohbetler silinince Beyin sayfasındaki istekler de gider.</summary>
    public void ClearBrainTurns()
    {
        BrainTurns.Clear();
        BrainLast = null;
        BrainQuickShare = BrainAverage = BrainOutbound = "—";
        BrainSummary = "Henüz bir istek yok. Friday'e bir şey sor; her adım burada görünecek.";
    }

    /// <summary>Asistan bir turu bitirdi.</summary>
    public void OnTurnTraced(TurnTrace trace)
    {
        var view = new BrainTurnView(
            trace.Question.Length > 220 ? trace.Question[..220].ReplaceLineEndings(" ") + "…" : trace.Question.ReplaceLineEndings(" "),
            trace.Path,
            trace.Path == "Hızlı yol",
            Seconds(trace.TotalMilliseconds),
            Seconds(trace.FirstMilliseconds),
            trace.Outbound.Count == 0 ? "Hiçbir veri bilgisayardan çıkmadı" : "İnternete çıktı: " + string.Join("; ", trace.Outbound),
            trace.Outbound.Count == 0,
            [.. trace.Steps.Select(step => new BrainStepView("+" + Seconds(step.Milliseconds), step.Kind, step.Kind == "Model" ? ModelStep(step.Text) : step.Text))],
            // Önceki günlerden yüklenen isteklerde gün de yazılır.
            trace.At.ToString(trace.At.Date == DateTime.Today ? "HH:mm:ss" : "d MMM HH:mm", TurkishCulture),
            trace.TotalMilliseconds);
        BrainLast = view;
        BrainTurns.Insert(0, view);
        while (BrainTurns.Count > 30)
        {
            BrainTurns.RemoveAt(BrainTurns.Count - 1);
        }

        var quick = BrainTurns.Count(turn => turn.IsQuick);
        BrainQuickShare = $"%{100 * quick / BrainTurns.Count}";
        BrainAverage = Seconds(BrainTurns.Average(turn => turn.TotalMilliseconds));
        BrainOutbound = BrainTurns.Count(turn => !turn.IsPrivate).ToString(TurkishCulture);
        BrainSummary = $"Son {BrainTurns.Count} istek: {quick} tanesi dil modeline hiç gitmeden, hızlı yoldan cevaplandı.";
    }

    /// <summary>"komut 1999 belirteç 551 ms · düşünce 0 karakter · üretim 58 belirteç 724 ms" → okunur bir cümle.</summary>
    private static string ModelStep(string line)
    {
        var match = System.Text.RegularExpressions.Regex.Match(line, @"komut (\d+) belirteç (\d+) ms · düşünce (\d+) karakter · üretim (\d+) belirteç (\d+) ms");
        if (!match.Success)
        {
            return line;
        }

        double Number(int group) => double.Parse(match.Groups[group].Value, CultureInfo.InvariantCulture);
        return $"Dil modeli {match.Groups[1].Value} belirteç okudu ({Seconds(Number(2))}), {match.Groups[4].Value} belirteç yazdı ({Seconds(Number(5))})"
               + (Number(3) > 0 ? $"; önce düşündü ({match.Groups[3].Value} harf)" : "");
    }

    private static string Seconds(double milliseconds) =>
        (milliseconds / 1000).ToString(milliseconds < 10_000 ? "0.00" : "0.0", TurkishCulture) + " sn";
}
