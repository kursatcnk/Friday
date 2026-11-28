using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Friday.Core;

namespace Friday.Desktop;

/// <summary>
/// "Bana göster": ekrandaki öğenin çevresine birkaç saniyelik bir çerçeve ve adını çizer. Pencere odağı çalmaz, tıklamaları
/// altındaki uygulamaya geçirir ve kendiliğinden kaybolur.
/// </summary>
internal sealed partial class HighlightWindow : Window
{
    private const int Margin8 = 8;
    private const int LabelHeight = 34;

    private static HighlightWindow? _current;

    private readonly ScreenSpot _spot;

    private HighlightWindow(ScreenSpot spot)
    {
        _spot = spot;
        AllowsTransparency = true;
        WindowStyle = WindowStyle.None;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        ResizeMode = ResizeMode.NoResize;
        Focusable = false;
        IsHitTestVisible = false;

        var accent = Application.Current.TryFindResource("AccentBrush") as SolidColorBrush ?? new SolidColorBrush(Color.FromRgb(0x3B, 0x82, 0xF6));
        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(LabelHeight) });
        grid.RowDefinitions.Add(new RowDefinition());
        var label = new Border
        {
            Background = accent,
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(9, 3, 9, 4),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, 0, 4),
            Child = new TextBlock { Text = spot.Label, Foreground = Brushes.White, FontSize = 13, FontWeight = FontWeights.SemiBold }
        };
        var frame = new Border
        {
            BorderBrush = accent,
            BorderThickness = new Thickness(3),
            CornerRadius = new CornerRadius(8),
            Background = new SolidColorBrush(accent.Color) { Opacity = 0.12 }
        };
        Grid.SetRow(frame, 1);
        grid.Children.Add(label);
        grid.Children.Add(frame);
        Content = grid;
        SourceInitialized += (_, _) => Place();
    }

    /// <summary>Çerçeveyi gösterir (öncekini kapatır); 5 saniye sonra solarak kaybolur.</summary>
    public static void Flash(ScreenSpot spot)
    {
        _current?.Close();
        var window = new HighlightWindow(spot);
        _current = window;
        window.Show();
        window.BeginAnimation(OpacityProperty, new DoubleAnimation(0.35, 1, TimeSpan.FromMilliseconds(450)) { AutoReverse = true, RepeatBehavior = new RepeatBehavior(2) });
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(400));
            fade.Completed += (_, _) =>
            {
                window.Close();
                if (_current == window)
                {
                    _current = null;
                }
            };
            window.BeginAnimation(OpacityProperty, fade);
        };
        timer.Start();
    }

    /// <summary>Konum fiziksel pikselle verilir (UI Automation da öyle verir); ekran ölçeği farklı monitörlerde de doğru oturur.</summary>
    private void Place()
    {
        var handle = new WindowInteropHelper(this).Handle;
        var style = NativeMethods.GetWindowLongPtrW(handle, ExtendedStyle);
        NativeMethods.SetWindowLongPtrW(handle, ExtendedStyle, new IntPtr(style.ToInt64() | Transparent | NoActivate | ToolWindow));
        NativeMethods.SetWindowPos(handle, TopMost,
            (int)(_spot.X - Margin8), (int)(_spot.Y - Margin8 - LabelHeight),
            (int)(_spot.Width + Margin8 * 2), (int)(_spot.Height + Margin8 * 2 + LabelHeight),
            NoActivateFlag | ShowWindowFlag);
    }

    private const int ExtendedStyle = -20;
    private const long Transparent = 0x20;
    private const long NoActivate = 0x08000000;
    private const long ToolWindow = 0x80;
    private const uint NoActivateFlag = 0x0010;
    private const uint ShowWindowFlag = 0x0040;
    private static readonly IntPtr TopMost = new(-1);

    private static partial class NativeMethods
    {
        [LibraryImport("user32.dll")]
        internal static partial IntPtr GetWindowLongPtrW(IntPtr handle, int index);

        [LibraryImport("user32.dll")]
        internal static partial IntPtr SetWindowLongPtrW(IntPtr handle, int index, IntPtr value);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool SetWindowPos(IntPtr handle, IntPtr after, int x, int y, int width, int height, uint flags);
    }
}
