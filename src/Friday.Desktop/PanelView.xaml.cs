using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace Friday.Desktop;

public partial class PanelView : UserControl
{
    /// <summary>Bu genişliğin altında kenar çubuğu yalnızca simgelere iner ve sayfa kenar boşlukları daralır.</summary>
    private const double CompactBelow = 940;
    private static int s_navGroups;

    /// <summary>Gezinme düğmelerinin grup adı; her görünüm kendi grubunu kullanır, iki görünüm birbirinin seçimini bozmaz.</summary>
    public string NavGroup { get; } = "Nav" + Interlocked.Increment(ref s_navGroups);

    public static readonly DependencyProperty CompactProperty = DependencyProperty.Register(
        nameof(Compact), typeof(bool), typeof(PanelView), new PropertyMetadata(false, (view, change) => ((PanelView)view).ApplyCompact((bool)change.NewValue)));

    /// <summary>Dar düzen: pencere küçükken ya da arayüz ölçeği büyükken içerik yer kazansın diye.</summary>
    public bool Compact
    {
        get => (bool)GetValue(CompactProperty);
        set => SetValue(CompactProperty, value);
    }

    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        if (sizeInfo.WidthChanged)
        {
            Compact = sizeInfo.NewSize.Width < CompactBelow;
        }
    }

    private void ApplyCompact(bool compact)
    {
        NavColumn.Width = new GridLength(compact ? 56 : 204);
        Resources["PageGutter"] = compact ? new Thickness(20, 16, 20, 24) : new Thickness(32, 20, 32, 32);
        Resources["HeaderGutter"] = compact ? new Thickness(20, 16, 20, 14) : new Thickness(32, 22, 32, 16);
    }

    public PanelView()
    {
        InitializeComponent();
        // Görünüm modeli değişirse eskisinin olaylarından çıkılır; yoksa eski model kart sırasını ve odağı yönetmeyi sürdürür.
        DataContextChanged += (_, change) =>
        {
            if (change.OldValue is PanelViewModel old)
            {
                old.HomeLayoutChanged -= OnHomeLayoutChanged;
                old.PropertyChanged -= OnModelChanged;
            }

            if (change.NewValue is PanelViewModel model)
            {
                TodayCards.Order = model.HomeOrder;
                model.HomeLayoutChanged += OnHomeLayoutChanged;
                model.PropertyChanged += OnModelChanged;
            }
        };
    }

    private void OnHomeLayoutChanged(object? sender, EventArgs e)
    {
        if (sender == DataContext && sender is PanelViewModel model)
        {
            TodayCards.Order = model.HomeOrder;
        }
    }

    private void OnModelChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PanelViewModel.IsPaletteOpen) && sender is PanelViewModel { IsPaletteOpen: true })
        {
            Dispatcher.BeginInvoke(() => PaletteBox.Focus(), DispatcherPriority.Input);
        }
    }

    private void OnPaletteKey(object sender, KeyEventArgs e)
    {
        if (DataContext is not PanelViewModel model)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.Down:
                model.MovePalette(1);
                e.Handled = true;
                break;
            case Key.Up:
                model.MovePalette(-1);
                e.Handled = true;
                break;
            case Key.Enter:
                model.RunPalette();
                e.Handled = true;
                break;
            case Key.Escape:
                model.IsPaletteOpen = false;
                e.Handled = true;
                break;
        }
    }

    private void OnPaletteClick(object sender, MouseButtonEventArgs e) => (DataContext as PanelViewModel)?.RunPalette();

    /// <summary>Paletin dışına tıklayınca kapanır; kartın içine tıklamak kapatmaz.</summary>
    private void OnPaletteBackdrop(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is PanelViewModel model)
        {
            model.IsPaletteOpen = false;
        }
    }

    private void OnPaletteCard(object sender, MouseButtonEventArgs e) => e.Handled = true;

    /// <summary>Anlık görüntü çekerken halkalar sabit bir ana dondurulur.</summary>
    public void FreezeAnimation(double time)
    {
        NavRing.FrozenTime = time;
        ChatView.FreezeAnimation(time);
    }
}
