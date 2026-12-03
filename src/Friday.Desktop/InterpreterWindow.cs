using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using Friday.Core;

namespace Friday.Desktop;

/// <summary>
/// Tercüman ekranı: sağda, iki kişinin konuşması baloncuklarla. Senin Türkçe sözlerin sağda, karşı tarafınkiler solda; her
/// baloncukta duyulan söz küçük, çevirisi büyük yazılır. Pencere odak çalmaz, tıklamaları altındaki uygulamaya geçirir.
/// </summary>
internal sealed partial class InterpreterWindow : Window
{
    private const int MaxBubbles = 5;
    private const double PanelWidth = 440;

    private static InterpreterWindow? _current;

    private readonly StackPanel _bubbles;
    private readonly TextBlock _hint;
    private readonly Dictionary<int, (TextBlock Heard, TextBlock Said)> _byId = [];

    private InterpreterWindow(string partner)
    {
        Title = "Friday · Tercüman";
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
        Width = PanelWidth + 28;
        var (root, bubbles, hint) = Frame(partner, animate: true);
        (_bubbles, _hint) = (bubbles, hint);
        Content = root;
        var area = SystemParameters.WorkArea;
        Left = area.Right - Width - 8;
        SizeChanged += (_, _) => Top = area.Bottom - ActualHeight - 8;
        SourceInitialized += (_, _) =>
        {
            var handle = new WindowInteropHelper(this).Handle;
            var style = NativeMethods.GetWindowLongPtrW(handle, ExtendedStyle);
            NativeMethods.SetWindowLongPtrW(handle, ExtendedStyle, new IntPtr(style.ToInt64() | Transparent | NoActivate | ToolWindow));
        };
    }

    /// <summary>Tercüman açıldı: boş bir konuşma ekranı.</summary>
    public static void Open(string partnerCode)
    {
        _current?.Close();
        _current = new InterpreterWindow(Interpreting.Partner(partnerCode).Name);
        _current.Show();
    }

    public static void CloseWindow()
    {
        _current?.Close();
        _current = null;
    }

    /// <summary>Yeni söz ya da çevirisi geldi.</summary>
    public static void Show(CaptionLine line)
    {
        if (_current is { } window)
        {
            window.Put(line);
        }
    }

    /// <summary>Anlık görüntü için: örnek bir konuşmayla, bir masaüstü arka planı üstünde.</summary>
    internal static FrameworkElement Sample(string partnerCode, IReadOnlyList<CaptionLine> lines)
    {
        var (root, bubbles, hint) = Frame(Interpreting.Partner(partnerCode).Name, animate: false);
        hint.Visibility = lines.Count > 0 ? Visibility.Collapsed : Visibility.Visible;
        foreach (var line in lines)
        {
            var (bubble, heard, said) = Bubble(line);
            Fill(line, heard, said);
            bubbles.Children.Add(bubble);
        }

        var host = new Grid
        {
            Width = PanelWidth + 80,
            Height = 640,
            Background = new LinearGradientBrush(Color.FromRgb(0x2B, 0x3A, 0x55), Color.FromRgb(0x7A, 0x5C, 0x86), 60)
        };
        root.Margin = new Thickness(26, 30, 26, 30);
        root.VerticalAlignment = VerticalAlignment.Bottom;
        host.Children.Add(root);
        return host;
    }

    private void Put(CaptionLine line)
    {
        _hint.Visibility = Visibility.Collapsed;
        if (!_byId.TryGetValue(line.Id, out var parts))
        {
            var (bubble, heard, said) = Bubble(line);
            parts = (heard, said);
            _byId[line.Id] = parts;
            _bubbles.Children.Add(bubble);
            bubble.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)));
            while (_bubbles.Children.Count > MaxBubbles)
            {
                _bubbles.Children.RemoveAt(0);
            }
        }

        Fill(line, parts.Heard, parts.Said);
    }

    private static (FrameworkElement Root, StackPanel Bubbles, TextBlock Hint) Frame(string partner, bool animate)
    {
        var stack = new StackPanel { Width = PanelWidth };
        var header = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(2, 0, 0, 12) };
        var dot = new Border { Width = 9, Height = 9, CornerRadius = new CornerRadius(4.5), Margin = new Thickness(0, 0, 9, 0), VerticalAlignment = VerticalAlignment.Center };
        dot.Background = new SolidColorBrush(Color.FromRgb(0xFF, 0x5A, 0x5F)); // canlı dinleme
        if (animate)
        {
            dot.BeginAnimation(OpacityProperty, new DoubleAnimation(0.3, 1, TimeSpan.FromSeconds(0.9)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever });
        }

        header.Children.Add(dot);
        header.Children.Add(new TextBlock { Text = $"Tercüman · Türkçe ⇄ {partner}", Foreground = Brushes.White, FontSize = 15, FontWeight = FontWeights.SemiBold });
        stack.Children.Add(header);
        var bubbles = new StackPanel();
        stack.Children.Add(bubbles);
        var hint = new TextBlock
        {
            Text = $"Dinliyorum… Sen Türkçe konuş, karşı taraf {partner}. Friday her sözü öbür dile çevirip söyler.",
            Foreground = new SolidColorBrush(Color.FromArgb(0xC8, 0xFF, 0xFF, 0xFF)),
            FontSize = 13,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(2, 0, 0, 2)
        };
        stack.Children.Add(hint);
        var root = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(0xE6, 0x14, 0x15, 0x1B)),
            CornerRadius = new CornerRadius(16),
            Padding = new Thickness(16, 14, 16, 12),
            Margin = new Thickness(14),
            Child = stack,
            Effect = new DropShadowEffect { BlurRadius = 20, ShadowDepth = 3, Opacity = 0.4 }
        };
        return (root, bubbles, hint);
    }

    /// <summary>Türkçe söz (sen) sağda mavi, karşı tarafın sözü solda gri.</summary>
    private static (FrameworkElement Bubble, TextBlock Heard, TextBlock Said) Bubble(CaptionLine line)
    {
        var mine = line.Language is "tr" or "az";
        var who = new TextBlock
        {
            Text = mine ? "Sen" : "Karşı taraf",
            FontSize = 11,
            Foreground = new SolidColorBrush(Color.FromArgb(0xA8, 0xFF, 0xFF, 0xFF)),
            Margin = new Thickness(4, 0, 4, 3),
            HorizontalAlignment = mine ? HorizontalAlignment.Right : HorizontalAlignment.Left
        };
        var heard = new TextBlock { FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Foreground = new SolidColorBrush(Color.FromArgb(0xC0, 0xFF, 0xFF, 0xFF)) };
        var said = new TextBlock { FontSize = 16.5, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Foreground = Brushes.White, LineHeight = 22, Margin = new Thickness(0, 3, 0, 0) };
        var inner = new StackPanel();
        inner.Children.Add(heard);
        inner.Children.Add(said);
        var body = new Border
        {
            Background = new SolidColorBrush(mine ? Color.FromRgb(0x2F, 0x5F, 0xD0) : Color.FromRgb(0x3A, 0x3C, 0x46)),
            CornerRadius = mine ? new CornerRadius(14, 14, 4, 14) : new CornerRadius(14, 14, 14, 4),
            Padding = new Thickness(13, 9, 13, 10),
            MaxWidth = PanelWidth * 0.84,
            HorizontalAlignment = mine ? HorizontalAlignment.Right : HorizontalAlignment.Left,
            Child = inner
        };
        var bubble = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
        bubble.Children.Add(who);
        bubble.Children.Add(body);
        return (bubble, heard, said);
    }

    private static void Fill(CaptionLine line, TextBlock heard, TextBlock said)
    {
        heard.Text = CaptionText.Tail(line.Text, 160);
        said.Text = line.Pending ? "çeviriyorum…" : CaptionText.Tail(line.Translation, 160);
        said.Opacity = line.Pending ? 0.6 : 1;
        said.Visibility = line.Pending || line.Translation.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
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
