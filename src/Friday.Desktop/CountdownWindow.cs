using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using Friday.Core;

namespace Friday.Desktop;

/// <summary>
/// Zamanlayıcı dolunca sağ altta çıkan kart: "Süre doldu", süre ve bittiği saat. Her zaman üstte durur ama odak çalmaz
/// (yazılan pencere yazmaya devam eder). "Tamam"a ya da karta tıklayınca kapanır; dokunulmazsa iki dakika sonra gider.
/// Aynı anda birden çok zamanlayıcı dolarsa kartlar üst üste dizilir.
/// </summary>
internal sealed partial class CountdownWindow : Window
{
    private const double CardWidth = 300;

    private static readonly List<CountdownWindow> Open = [];

    private CountdownWindow(CountdownAlert alert)
    {
        Title = "Friday · Süre doldu";
        AllowsTransparency = true;
        WindowStyle = WindowStyle.None;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.WidthAndHeight;
        var (root, button, ring) = Build(alert);
        Content = root;
        SizeChanged += (_, _) => Place();
        SourceInitialized += (_, _) =>
        {
            var handle = new WindowInteropHelper(this).Handle;
            var style = NativeMethods.GetWindowLongPtrW(handle, ExtendedStyle);
            NativeMethods.SetWindowLongPtrW(handle, ExtendedStyle, new IntPtr(style.ToInt64() | NoActivate | ToolWindow));
        };
        MouseLeftButtonUp += (_, _) => Close();
        button.Click += (_, _) => Close();
        var close = new DispatcherTimer { Interval = TimeSpan.FromMinutes(2) };
        close.Tick += (_, _) => Close();
        close.Start();
        Loaded += (_, _) =>
        {
            // Dikkat çeksin: kart kısa bir süre nabız gibi atar.
            var pulse = new DoubleAnimation(1, 0.25, TimeSpan.FromSeconds(0.6)) { AutoReverse = true, RepeatBehavior = new RepeatBehavior(4) };
            ring.BeginAnimation(OpacityProperty, pulse);
        };
        Closed += (_, _) =>
        {
            close.Stop();
            Open.Remove(this);
            foreach (var other in Open)
            {
                other.Place();
            }
        };
    }

    /// <summary>Kartı gösterir (arayüz iş parçacığında çağrılmalı).</summary>
    public static void Show(CountdownAlert alert)
    {
        var window = new CountdownWindow(alert);
        Open.Add(window);
        window.Show();
    }

    /// <summary>Sağ alt köşe; birden çok kart varsa yukarı doğru dizilir.</summary>
    private void Place()
    {
        var area = SystemParameters.WorkArea;
        var below = Open.TakeWhile(window => !ReferenceEquals(window, this)).Sum(window => window.ActualHeight);
        Left = area.Right - ActualWidth - 16;
        Top = area.Bottom - ActualHeight - 16 - below;
    }

    /// <summary>Anlık görüntü için kart.</summary>
    internal static FrameworkElement Sample(CountdownAlert alert)
    {
        var (root, _, _) = Build(alert);
        root.VerticalAlignment = VerticalAlignment.Bottom;
        var host = new Grid
        {
            Width = CardWidth + 80,
            Height = 260,
            Background = new LinearGradientBrush(Color.FromRgb(0x2B, 0x3A, 0x55), Color.FromRgb(0x7A, 0x5C, 0x86), 60)
        };
        host.Children.Add(root);
        return host;
    }

    private static (FrameworkElement Root, Button Button, FrameworkElement Ring) Build(CountdownAlert alert)
    {
        var grid = new Grid { Width = CardWidth };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition());

        // Solda kronometre simgesi, çevresinde atan bir halka.
        var badge = new Grid { Width = 44, Height = 44, Margin = new Thickness(0, 2, 14, 0), VerticalAlignment = VerticalAlignment.Top };
        var ring = new Border { CornerRadius = new CornerRadius(22), BorderThickness = new Thickness(2) };
        ring.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
        var fill = new Border { CornerRadius = new CornerRadius(22), Margin = new Thickness(4) };
        fill.SetResourceReference(Border.BackgroundProperty, "SurfaceRaisedBrush");
        var icon = new TextBlock { Text = "", FontSize = 18, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        icon.SetResourceReference(TextBlock.FontFamilyProperty, "IconFont");
        icon.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
        badge.Children.Add(fill);
        badge.Children.Add(ring);
        badge.Children.Add(icon);
        grid.Children.Add(badge);

        var stack = new StackPanel();
        Grid.SetColumn(stack, 1);
        var title = new TextBlock { Text = alert.Title, FontSize = 17, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
        title.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
        var detail = new TextBlock { Text = alert.Detail, FontSize = 12.5, Margin = new Thickness(0, 3, 0, 12) };
        detail.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        var button = new Button { Content = "Tamam", HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(16, 5, 16, 5), Cursor = Cursors.Hand };
        button.SetResourceReference(StyleProperty, "AccentButton");
        stack.Children.Add(title);
        stack.Children.Add(detail);
        stack.Children.Add(button);
        grid.Children.Add(stack);

        var card = new Border
        {
            CornerRadius = new CornerRadius(14),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(18, 16, 18, 16),
            Margin = new Thickness(14),
            Child = grid,
            Effect = new DropShadowEffect { BlurRadius = 18, ShadowDepth = 3, Opacity = 0.35 }
        };
        card.SetResourceReference(Border.BackgroundProperty, "AppBackgroundBrush");
        card.SetResourceReference(Border.BorderBrushProperty, "CardBorderBrush");
        return (card, button, ring);
    }

    private const int ExtendedStyle = -20;
    private const long NoActivate = 0x08000000;
    private const long ToolWindow = 0x80;

    private static partial class NativeMethods
    {
        [LibraryImport("user32.dll")]
        internal static partial IntPtr GetWindowLongPtrW(IntPtr handle, int index);

        [LibraryImport("user32.dll")]
        internal static partial IntPtr SetWindowLongPtrW(IntPtr handle, int index, IntPtr value);
    }
}
