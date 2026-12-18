using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Friday.Core;
using Friday.Desktop;
using Friday.Infrastructure;

namespace Friday.UnitTests;

/// <summary>
/// Panelin yerleşimi, gerçek görünüm bellekte ölçülerek denetlenir (pencere açılmaz). Sayfa değişince ya da Friday
/// konuşmaya başlayınca içeriğin yerinden oynamaması gibi gözle fark edilen ama elle denetlemesi zor kurallar.
/// </summary>
public sealed class PanelLayoutTests
{
    private static PanelViewModel Panel(FridaySettings? settings = null) =>
        new(settings ?? new FridaySettings { UserName = "Ela" }, new PanelActions()) { State = AssistantState.Idle, StatusText = "Hazır" };

    private static FrameworkElement Named(PanelView view, string name) =>
        view.FindName(name) as FrameworkElement ?? throw new InvalidOperationException($"{name} bulunamadı");

    [Fact]
    public void HeaderKeepsItsHeightOnEveryPageAndWhileTalking()
    {
        var heights = UiHost.Run(() =>
        {
            var panel = Panel();
            var view = new PanelView { DataContext = panel };
            var measured = new List<(string Page, double Height)>();
            for (var page = 1; page <= 8; page++)
            {
                panel.ShowPage(page);
                UiHost.Layout(view);
                measured.Add((panel.PageTitle, Named(view, "PageHeader").ActualHeight));
            }

            // Sohbette alt satır yalnızca Friday bir şey yaparken dolar; başlık o an büyüyüp içeriği aşağı itmemeli.
            panel.ShowPage(2);
            panel.State = AssistantState.Listening;
            panel.StatusText = "Dinliyorum…";
            UiHost.Layout(view);
            measured.Add(("Sohbet, dinlerken", Named(view, "PageHeader").ActualHeight));
            return measured;
        });

        Assert.All(heights, height => Assert.True(Math.Abs(height.Height - heights[0].Height) < 0.5,
            $"{height.Page}: {height.Height:0.#} px, Bugün: {heights[0].Height:0.#} px"));
    }

    /// <summary>İlk açılışta sayfa "Tanışalım" ile başlıyor, selam onun altında kalıyordu.</summary>
    [Fact]
    public void IntroCardSitsUnderTheGreeting()
    {
        var (greeting, intro) = UiHost.Run(() =>
        {
            var view = new PanelView { DataContext = Panel(new FridaySettings { UserName = "" }) };
            UiHost.Layout(view);
            var cards = (CardFlowPanel)Named(view, "TodayCards");
            double Top(string key) => cards.Children.Cast<UIElement>().First(card => CardFlowPanel.GetKey(card) == key).TranslatePoint(default, cards).Y;
            return (Top("greeting"), Top("intro"));
        });

        Assert.True(greeting < intro, $"selam {greeting:0} px, tanışma {intro:0} px");
    }
}
