using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Friday.Infrastructure;

namespace Friday.Desktop;

/// <summary>
/// "Ekrana bak" kartı: Friday'in neye baktığını (ekran görüntüsü ya da okuduğu pencerenin adı), soruyu ve cevabı sağ altta
/// kısa süre gösterir. Beklerken görüntünün üstünden bir tarama çizgisi geçer. Görüntü yalnızca bu pencerede, bellekte durur;
/// kaydedilmez. Kart odak çalmaz; tıklayınca kapanır, cevaptan 30 saniye sonra kendiliğinden gider.
/// </summary>
internal sealed partial class ScreenLookWindow : Window
{
    private const double CardWidth = 380;
    private const double ImageHeight = 214;

    private static ScreenLookWindow? _current;

    private readonly CardParts _parts;
    private readonly DispatcherTimer _close;
    private bool _answered;

    private ScreenLookWindow(ScreenLook look)
    {
        Title = "Friday · Ekrana bakış";
        AllowsTransparency = true;
        WindowStyle = WindowStyle.None;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.WidthAndHeight;
        _parts = Build(look, answer: null, animate: true);
        Content = _parts.Root;
        var area = SystemParameters.WorkArea;
        SizeChanged += (_, _) =>
        {
            Left = area.Right - ActualWidth - 16;
            Top = area.Bottom - ActualHeight - 16;
        };
        SourceInitialized += (_, _) =>
        {
            var handle = new WindowInteropHelper(this).Handle;
            var style = NativeMethods.GetWindowLongPtrW(handle, ExtendedStyle);
            NativeMethods.SetWindowLongPtrW(handle, ExtendedStyle, new IntPtr(style.ToInt64() | NoActivate | ToolWindow));
        };
        MouseLeftButtonUp += (_, _) => Close();
        _close = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        _close.Tick += (_, _) => Close();
        // Görme modeli diskten ilk kez yükleniyorsa cevap uzun sürer; kart donmuş görünmesin.
        var slow = new DispatcherTimer { Interval = TimeSpan.FromSeconds(8) };
        slow.Tick += (_, _) =>
        {
            slow.Stop();
            if (!_answered)
            {
                _parts.Answer.Text = look.Jpeg is null ? "Okuyorum, birazdan söylüyorum…" : "Görme modeli yükleniyor; ilk seferde biraz sürebilir…";
            }
        };
        slow.Start();
        Closed += (_, _) => slow.Stop();
        Closed += (_, _) =>
        {
            _close.Stop();
            if (ReferenceEquals(_current, this))
            {
                _current = null;
            }
        };
    }

    /// <summary>Yeni bir bakış: önceki kartın yerine geçer.</summary>
    public static void Open(ScreenLook look)
    {
        _current?.Close();
        _current = new ScreenLookWindow(look);
        _current.Show();
    }

    /// <summary>Yeni ekran görüntüsü alınmadan önce: kart görüntüye girmesin diye hemen kapanır.</summary>
    public static void HideCard() => _current?.Close();

    /// <summary>Cevap geldi: tarama durur, cevap yazılır; kart 30 saniye sonra kapanır.</summary>
    public static void Answered(string answer)
    {
        if (_current is not { } window)
        {
            return;
        }

        if (answer.Length == 0)
        {
            window.Close();
            return;
        }

        window._answered = true;
        Fill(window._parts, answer);
        window._close.Start();
    }

    /// <summary>Anlık görüntü için kart (cevap null ise "bakıyorum" hâli).</summary>
    internal static FrameworkElement Sample(ScreenLook look, string? answer)
    {
        var parts = Build(look, answer, animate: false);
        if (answer is null)
        {
            // Durağan görüntüde tarama çizgisi görüntünün ortasında görünsün.
            parts.Scan.RenderTransform = new TranslateTransform(0, ImageHeight * 0.42);
        }

        parts.Root.VerticalAlignment = VerticalAlignment.Bottom;
        var host = new Grid
        {
            Width = CardWidth + 80,
            Height = 560,
            Background = new LinearGradientBrush(Color.FromRgb(0x2B, 0x3A, 0x55), Color.FromRgb(0x7A, 0x5C, 0x86), 60)
        };
        host.Children.Add(parts.Root);
        return host;
    }

    private sealed record CardParts(FrameworkElement Root, TextBlock Heading, TextBlock Answer, FrameworkElement Scan, FrameworkElement Tint);

    private static CardParts Build(ScreenLook look, string? answer, bool animate)
    {
        var stack = new StackPanel { Width = CardWidth };

        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        var dot = new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(4), Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        dot.Background = new SolidColorBrush(Color.FromRgb(0x5A, 0xA8, 0xFF));
        var heading = new TextBlock { FontSize = 14, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        heading.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
        var close = new TextBlock { Text = "", FontSize = 11, VerticalAlignment = VerticalAlignment.Center, Cursor = Cursors.Hand, ToolTip = "Kapat" };
        close.SetResourceReference(TextBlock.FontFamilyProperty, "IconFont");
        close.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        DockPanel.SetDock(close, Dock.Right);
        header.Children.Add(close);
        header.Children.Add(dot);
        header.Children.Add(heading);
        stack.Children.Add(header);

        var frame = new Grid { Height = ImageHeight, ClipToBounds = true, Margin = new Thickness(0, 0, 0, 10) };
        frame.Clip = new RectangleGeometry(new Rect(0, 0, CardWidth, ImageHeight), 10, 10);
        var backdrop = new Border { CornerRadius = new CornerRadius(10) };
        backdrop.SetResourceReference(Border.BackgroundProperty, "SurfaceRaisedBrush");
        frame.Children.Add(backdrop);
        if (look.Jpeg is { Length: > 0 } jpeg && Picture(jpeg) is { } picture)
        {
            frame.Children.Add(new Image { Source = picture, Stretch = Stretch.Uniform });
        }
        else
        {
            // Pencerenin yazısı okundu (ekran görüntüsü alınmadı): yazı simgesi ve açıklama.
            var note = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            var icon = new TextBlock { Text = "", FontSize = 38, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 8) };
            icon.SetResourceReference(TextBlock.FontFamilyProperty, "IconFont");
            icon.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
            var said = new TextBlock { Text = "Pencerenin yazısını okuyorum\nekran görüntüsü alınmadı", TextAlignment = TextAlignment.Center, FontSize = 12.5 };
            said.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
            note.Children.Add(icon);
            note.Children.Add(said);
            frame.Children.Add(note);
        }

        var tint = new Border { Background = new SolidColorBrush(Color.FromArgb(0x26, 0x4C, 0x8D, 0xFF)), CornerRadius = new CornerRadius(10) };
        var scan = new Border
        {
            Height = 46,
            VerticalAlignment = VerticalAlignment.Top,
            Background = new LinearGradientBrush(
                [new GradientStop(Color.FromArgb(0x00, 0x5A, 0xA8, 0xFF), 0), new GradientStop(Color.FromArgb(0x55, 0x5A, 0xA8, 0xFF), 0.85), new GradientStop(Color.FromArgb(0xF0, 0xB8, 0xDC, 0xFF), 1)],
                90),
            RenderTransform = new TranslateTransform(0, -46)
        };
        frame.Children.Add(tint);
        frame.Children.Add(scan);
        stack.Children.Add(frame);

        var where = new TextBlock { Text = look.Title, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 0, 0, 6) };
        where.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        stack.Children.Add(where);
        var question = new TextBlock
        {
            Text = "“" + (string.IsNullOrWhiteSpace(look.Question) ? "Ekranda ne var?" : look.Question.Trim()) + "”",
            FontSize = 13.5,
            FontStyle = FontStyles.Italic,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 8)
        };
        question.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
        stack.Children.Add(question);
        var reply = new TextBlock { FontSize = 14, TextWrapping = TextWrapping.Wrap, LineHeight = 20 };
        stack.Children.Add(reply);

        var card = new Border
        {
            CornerRadius = new CornerRadius(14),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(18, 14, 18, 16),
            Margin = new Thickness(14),
            Child = stack,
            Effect = new DropShadowEffect { BlurRadius = 18, ShadowDepth = 3, Opacity = 0.35 }
        };
        card.SetResourceReference(Border.BackgroundProperty, "AppBackgroundBrush");
        card.SetResourceReference(Border.BorderBrushProperty, "CardBorderBrush");

        var parts = new CardParts(card, heading, reply, scan, tint);
        if (answer is null)
        {
            heading.Text = "Friday ekrana bakıyor";
            reply.Text = "Bakıyorum…";
            reply.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
            if (animate)
            {
                var sweep = new DoubleAnimation(-46, ImageHeight, TimeSpan.FromSeconds(1.6)) { RepeatBehavior = RepeatBehavior.Forever };
                ((TranslateTransform)scan.RenderTransform).BeginAnimation(TranslateTransform.YProperty, sweep);
                var pulse = new DoubleAnimation(0.35, 1, TimeSpan.FromSeconds(0.8)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever };
                dot.BeginAnimation(OpacityProperty, pulse);
            }
        }
        else
        {
            Fill(parts, answer);
        }

        return parts;
    }

    private static void Fill(CardParts parts, string answer)
    {
        parts.Heading.Text = "Friday'in gördüğü";
        parts.Answer.Text = answer;
        parts.Answer.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
        ((TranslateTransform)parts.Scan.RenderTransform).BeginAnimation(TranslateTransform.YProperty, null);
        parts.Scan.Visibility = Visibility.Collapsed;
        parts.Tint.Visibility = Visibility.Collapsed;
    }

    private static BitmapImage? Picture(byte[] jpeg)
    {
        try
        {
            using var stream = new MemoryStream(jpeg);
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.DecodePixelWidth = (int)(CardWidth * 2);
            image.StreamSource = stream;
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception exception) when (exception is NotSupportedException or IOException or InvalidOperationException)
        {
            return null;
        }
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
