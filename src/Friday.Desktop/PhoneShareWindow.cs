using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Friday.Core;

namespace Friday.Desktop;

/// <summary>
/// "Telefona gönder" kartı: Friday'in kendi küçük penceresinde QR kod, ne gönderildiği, kalan süre ve adres. Süre bitince
/// ya da indirilince kart kapanır; "Kapat" paylaşımı iptal etmez, yalnızca kartı gizler.
/// </summary>
internal sealed class PhoneShareWindow : Window
{
    private static PhoneShareWindow? _current;

    private readonly DispatcherTimer _tick;
    private readonly TextBlock _left;
    private readonly TextBlock _label;
    private readonly DateTime _expires;
    private readonly bool _upload;
    private int _count;
    private long _bytes;

    private PhoneShareWindow(PhoneShareOffer offer)
    {
        _upload = offer.Kind == ShareKind.Upload;
        Title = _upload ? "Friday · Telefondan al" : "Friday · Telefona gönder";
        WindowStyle = WindowStyle.ToolWindow;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.WidthAndHeight;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Topmost = true;
        ShowInTaskbar = false;
        SetResourceReference(BackgroundProperty, "AppBackgroundBrush");
        _expires = offer.Expires;
        var (card, left, label) = Card(offer, DateTime.Now);
        (_left, _label) = (left, label);
        Content = card;
        _tick = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _tick.Tick += (_, _) => Refresh();
        _tick.Start();
        Closed += (_, _) =>
        {
            _tick.Stop();
            if (ReferenceEquals(_current, this))
            {
                _current = null;
            }
        };
    }

    /// <summary>Kartı gösterir; önceki kart açıksa yerini alır.</summary>
    public static void Open(PhoneShareOffer offer)
    {
        _current?.Close();
        _current = new PhoneShareWindow(offer);
        _current.Show();
    }

    /// <summary>Paylaşılan şey telefona ulaştı: kart kısa bir teşekkürle kapanır.</summary>
    public static void Delivered()
    {
        if (_current is { } window)
        {
            window._left.Text = "Telefona ulaştı ✓";
            window._tick.Stop();
            var close = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) };
            close.Tick += (_, _) =>
            {
                close.Stop();
                window.Close();
            };
            close.Start();
        }
    }

    /// <summary>Telefondan bir dosya geldi: kart açık kalır, gelenlerin sayısı ve boyutu yazılır.</summary>
    public static void Arrived(PhoneUpload upload)
    {
        if (_current is not { _upload: true } window)
        {
            return;
        }

        window._count++;
        window._bytes += upload.Size;
        window._label.Text = window._count == 1
            ? $"Geldi: {System.IO.Path.GetFileName(upload.Path)} ({FileHistory.Size(upload.Size)}) ✓"
            : $"{window._count} dosya geldi ({FileHistory.Size(window._bytes)}) ✓";
        window._label.SetResourceReference(TextBlock.ForegroundProperty, "CalmBrush");
    }

    private void Refresh()
    {
        var left = _expires - DateTime.Now;
        if (left <= TimeSpan.Zero)
        {
            Close();
            return;
        }

        _left.Text = LeftText(left);
    }

    private static string LeftText(TimeSpan left) =>
        $"{(int)left.TotalMinutes}:{left.Seconds.ToString("00", CultureInfo.InvariantCulture)} geçerli · aynı Wi-Fi'daki telefon için";

    /// <summary>Kartın kendisi (anlık görüntüde de kullanılır).</summary>
    internal static (FrameworkElement Card, TextBlock Left, TextBlock Label) Card(PhoneShareOffer offer, DateTime now)
    {
        var stack = new StackPanel { Margin = new Thickness(22, 18, 22, 18), Width = 300 };
        var upload = offer.Kind == ShareKind.Upload;
        var title = new TextBlock { Text = upload ? "Telefondan gönder" : "Telefonla okut", FontSize = 17, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 2) };
        title.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
        var label = new TextBlock
        {
            Text = upload ? "QR'ı okut, açılan sayfadan dosya seç; İndirilenler › Telefondan klasörüne iner." : offer.Label,
            FontSize = 13,
            TextWrapping = upload ? TextWrapping.Wrap : TextWrapping.NoWrap,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(0, 0, 0, 14)
        };
        label.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        var image = new Image { Source = QrImage(QrCode.Encode(offer.Url)), Width = 236, Height = 236, SnapsToDevicePixels = true };
        RenderOptions.SetEdgeMode(image, EdgeMode.Aliased);
        var frame = new Border
        {
            Background = Brushes.White,
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(10),
            HorizontalAlignment = HorizontalAlignment.Center,
            Child = image
        };
        var left = new TextBlock { Text = LeftText(offer.Expires - now), FontSize = 12, Margin = new Thickness(0, 14, 0, 4), TextAlignment = TextAlignment.Center };
        left.SetResourceReference(TextBlock.ForegroundProperty, "CalmBrush");
        var address = new TextBox
        {
            Text = offer.Url,
            IsReadOnly = true,
            BorderThickness = new Thickness(0),
            Background = Brushes.Transparent,
            FontSize = 11,
            TextWrapping = TextWrapping.Wrap,
            TextAlignment = TextAlignment.Center,
            ToolTip = "Telefonun tarayıcısına elle de yazılabilir"
        };
        address.SetResourceReference(Control.ForegroundProperty, "FaintBrush");
        stack.Children.Add(title);
        stack.Children.Add(label);
        stack.Children.Add(frame);
        stack.Children.Add(left);
        stack.Children.Add(address);
        return (stack, left, label);
    }

    /// <summary>QR modülleri vektör olarak: koyu modüller tek bir geometri, etrafta 4 modüllük boşluk.</summary>
    internal static DrawingImage QrImage(QrCode code)
    {
        const int Quiet = 4;
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            for (var row = 0; row < code.Size; row++)
            {
                for (var column = 0; column < code.Size; column++)
                {
                    if (!code[row, column])
                    {
                        continue;
                    }

                    var start = column;
                    while (column + 1 < code.Size && code[row, column + 1])
                    {
                        column++;
                    }

                    double x = start + Quiet, y = row + Quiet, width = column - start + 1;
                    context.BeginFigure(new Point(x, y), isFilled: true, isClosed: true);
                    context.PolyLineTo([new Point(x + width, y), new Point(x + width, y + 1), new Point(x, y + 1)], isStroked: false, isSmoothJoin: false);
                }
            }
        }

        geometry.Freeze();
        var total = code.Size + (2 * Quiet);
        var group = new DrawingGroup();
        group.Children.Add(new GeometryDrawing(Brushes.White, null, new RectangleGeometry(new Rect(0, 0, total, total))));
        group.Children.Add(new GeometryDrawing(Brushes.Black, null, geometry));
        group.Freeze();
        var image = new DrawingImage(group);
        image.Freeze();
        return image;
    }
}
