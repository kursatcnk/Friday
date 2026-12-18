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

    private static int PageNumber(string title) =>
        PanelViewModel.PageShortcuts.Select((item, index) => (item.Title, Number: index + 1)).First(item => item.Title == title).Number;

    private static Color BrushColor(object brush) => ((SolidColorBrush)brush).Color;

    [Fact]
    public void EmptyLedgerExplainsWhatWillAppear()
    {
        var (empty, filled) = UiHost.Run(() =>
        {
            var panel = Panel();
            var view = new PanelView { DataContext = panel };
            panel.ShowPage(PageNumber("Gizlilik"));
            panel.ShowLedger([]);
            UiHost.Layout(view);
            var before = Named(view, "LedgerEmpty").Visibility;
            panel.AddLedger(new LedgerEntry(DateTimeOffset.Now, DataFlow.Local, "Pano", "Panodaki yazı okundu"));
            UiHost.Layout(view);
            return (before, Named(view, "LedgerEmpty").Visibility);
        });

        Assert.Equal(Visibility.Visible, empty);
        Assert.Equal(Visibility.Collapsed, filled);
    }

    /// <summary>Boş hafıza mesajı listenin üstünde boş bir satır bırakıyordu.</summary>
    [Fact]
    public void EmptyMemoryNoticeTakesNoSpace()
    {
        var (empty, shown) = UiHost.Run(() =>
        {
            var panel = Panel();
            var view = new PanelView { DataContext = panel };
            panel.ShowPage(PageNumber("Hafıza"));
            UiHost.Layout(view);
            var before = Named(view, "MemoryNotice").Visibility;
            panel.MemoryMessage = "3 bilgi aktarıldı.";
            UiHost.Layout(view);
            return (before, Named(view, "MemoryNotice").Visibility);
        });

        Assert.Equal(Visibility.Collapsed, empty);
        Assert.Equal(Visibility.Visible, shown);
    }

    /// <summary>Kenar çubuğundaki durum yazısı tek satırda kesiliyordu; iki satıra kadar sarar, daha fazlasına büyümez.</summary>
    [Fact]
    public void SidebarStatusWrapsToTwoLines()
    {
        var (shortHeight, longHeight) = UiHost.Run(() =>
        {
            var panel = Panel();
            var view = new PanelView { DataContext = panel };
            UiHost.Layout(view);
            var status = Named(view, "SidebarStatus");
            var single = status.ActualHeight;
            panel.StatusText = "Dinliyorum… Bitirmek için Ctrl+Alt+F tuşlarına yeniden bas ya da sus; bir saniye sessizlikte biter.";
            UiHost.Layout(view);
            return (single, status.ActualHeight);
        });

        Assert.True(longHeight > shortHeight * 1.5, $"tek satır {shortHeight:0.#} px, uzun yazı {longHeight:0.#} px");
        Assert.True(longHeight <= 32.5, $"uzun yazı {longHeight:0.#} px");
    }

    /// <summary>Beyin sayfası internete çıkan isteği de yeşil yazıyordu; Yetenekler'deki kart gibi uyarı rengiyle yazmalı.</summary>
    [Fact]
    public void BrainPageColorsARequestThatLeftTheComputer()
    {
        var (outbound, local, warning, calm) = UiHost.Run(() =>
        {
            var panel = Panel();
            var page = new BrainPage { DataContext = panel };
            panel.OnTurnTraced(new TurnTrace(DateTime.Now, "Hava nasıl?", "Hızlı yol", [], 120, 480, ["open-meteo.com"]));
            UiHost.Layout(page);
            var text = (TextBlock)page.FindName("LastPrivacy");
            var first = BrushColor(text.Foreground);
            panel.OnTurnTraced(new TurnTrace(DateTime.Now, "Saat kaç?", "Hızlı yol", [], 40, 90, []));
            UiHost.Layout(page);
            return (first, BrushColor(text.Foreground), BrushColor(page.FindResource("WarningBrush")), BrushColor(page.FindResource("CalmBrush")));
        });

        Assert.Equal(warning, outbound);
        Assert.Equal(calm, local);
    }

    /// <summary>Görünüm modeli değişince eski modelin "ana ekran düzeni değişti" olayı kart sırasını hâlâ değiştiriyordu.</summary>
    [Fact]
    public void ReplacedModelNoLongerRearrangesTheCards()
    {
        var (order, expected) = UiHost.Run(() =>
        {
            var first = Panel();
            var second = Panel();
            var view = new PanelView { DataContext = first };
            view.DataContext = second;
            first.MoveHomeCardDownCommand.Execute(first.HomeCards[0]);
            return (((CardFlowPanel)Named(view, "TodayCards")).Order, second.HomeOrder);
        });

        Assert.Equal(expected, order);
    }
}
