using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Friday.Core;

namespace Friday.Desktop;

/// <summary>
/// Canlı altyazı şeridi: ekranın altında, ortada. Üstte duyulan söz (küçük), altta çevirisi (büyük); çeviri yoksa söz
/// büyük yazılır. Pencere odak çalmaz, tıklamaları altındaki uygulamaya geçirir, görev çubuğunda görünmez. Bir süre yeni
/// söz gelmezse yazı silinir, şerit kaybolur.
/// </summary>
internal sealed partial class CaptionWindow : Window
{
    private static readonly TimeSpan ClearAfter = TimeSpan.FromSeconds(9);

    private static CaptionWindow? _current;

    private readonly TextBlock _heard;
    private readonly TextBlock _main;
    private readonly Border _panel;
    private readonly DispatcherTimer _clear;

    private CaptionWindow()
    {
        AllowsTransparency = true;
        WindowStyle = WindowStyle.None;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        ResizeMode = ResizeMode.NoResize;
        Focusable = false;
        IsHitTestVisible = false;
        SizeToContent = SizeToContent.Height;
        Title = "Friday altyazı";

        var area = SystemParameters.WorkArea;
        Width = Math.Min(1040, area.Width * 0.72);
        Left = area.Left + ((area.Width - Width) / 2);
        Top = area.Bottom - 150;

        (_panel, _heard, _main) = Strip();
        Content = _panel;
        SizeChanged += (_, _) => Top = area.Bottom - ActualHeight - 72;
        SourceInitialized += (_, _) =>
        {
            var handle = new WindowInteropHelper(this).Handle;
            var style = NativeMethods.GetWindowLongPtrW(handle, ExtendedStyle);
            NativeMethods.SetWindowLongPtrW(handle, ExtendedStyle, new IntPtr(style.ToInt64() | Transparent | NoActivate | ToolWindow));
        };

        _clear = new DispatcherTimer { Interval = ClearAfter };
        _clear.Tick += (_, _) =>
        {
            _clear.Stop();
            Set("", "");
        };
    }

    /// <summary>Şeridi açar ve kısa bir "dinliyorum" yazısı gösterir.</summary>
    public static void Open(string note)
    {
        _current ??= new CaptionWindow();
        _current.Set("", note);
        _current.Show();
    }

    /// <summary>Anlık görüntü için: şeridin örnek yazıyla, bir masaüstü arka planı üstünde görünümü.</summary>
    internal static FrameworkElement Sample(string heard, string main)
    {
        var (strip, heardText, mainText) = Strip();
        (heardText.Text, mainText.Text) = (heard, main);
        heardText.Visibility = heard.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        strip.VerticalAlignment = VerticalAlignment.Center;
        var host = new Grid
        {
            Width = 1040,
            Height = 150,
            Background = new LinearGradientBrush(Color.FromRgb(0x2B, 0x3A, 0x55), Color.FromRgb(0x7A, 0x5C, 0x86), 20)
        };
        host.Children.Add(strip);
        return host;
    }

    /// <summary>Şeridin kendisi: koyu yarı saydam zemin, üstte duyulan söz, altta büyük yazı.</summary>
    private static (Border Panel, TextBlock Heard, TextBlock Main) Strip()
    {
        var heard = new TextBlock
        {
            Foreground = new SolidColorBrush(Color.FromArgb(0xD0, 0xFF, 0xFF, 0xFF)),
            FontSize = 15,
            TextWrapping = TextWrapping.Wrap,
            TextAlignment = TextAlignment.Center,
            Margin = new Thickness(0, 0, 0, 3)
        };
        var main = new TextBlock
        {
            Foreground = Brushes.White,
            FontSize = 23,
            FontWeight = FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap,
            TextAlignment = TextAlignment.Center,
            LineHeight = 30
        };
        var lines = new StackPanel();
        lines.Children.Add(heard);
        lines.Children.Add(main);
        var panel = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(0xD6, 0x12, 0x12, 0x16)),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(20, 10, 20, 12),
            HorizontalAlignment = HorizontalAlignment.Center,
            Child = lines
        };
        return (panel, heard, main);
    }

    public static void CloseStrip()
    {
        _current?.Close();
        _current = null;
    }

    /// <summary>Yeni satır ya da çevirisi geldi.</summary>
    public static void Show(CaptionLine line)
    {
        if (_current is not { } window)
        {
            return;
        }

        if (line.Pending)
        {
            // Çeviri gelene kadar söz üstte görünür; alttaki önceki çeviri yerinde kalır.
            window.Set(CaptionText.Tail(line.Text, 150), window._main.Text);
        }
        else if (line.Translation.Length > 0)
        {
            window.Set(CaptionText.Tail(line.Text, 150), CaptionText.Tail(line.Translation, 130));
        }
        else
        {
            window.Set("", CaptionText.Tail(line.Text, 130));
        }
    }

    private void Set(string heard, string main)
    {
        _heard.Text = heard;
        _heard.Visibility = heard.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        _main.Text = main;
        _main.Visibility = main.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        _panel.Visibility = heard.Length + main.Length > 0 ? Visibility.Visible : Visibility.Hidden;
        _clear.Stop();
        if (heard.Length + main.Length > 0)
        {
            _clear.Start();
        }
    }

    private const int ExtendedStyle = -20;
    private const long Transparent = 0x20;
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
