using System.Windows;
using System.Windows.Controls;

namespace Friday.Desktop;

/// <summary>
/// Bugün ekranının kart düzeni: kartlar kullanıcının seçtiği sırayla dizilir, gizlenenler yer kaplamaz. Dar pencerede
/// tek sütundur ve satır boyu okunaklı kalsın diye <see cref="ColumnMaxWidth"/>'i geçmez. Pencere
/// <see cref="TwoColumnsFrom"/>'dan genişse kartlar iki sütuna yayılır: her kart o an kısa kalan sütunun altına
/// yerleşir, böylece boy farkı boşluk bırakmaz. Geniş kartlar (selam, tanışma) iki sütunu birden kaplar. Yeni kart
/// eklemek için XAML'de <c>local:CardFlowPanel.Key="..."</c> vermek yeter.
/// </summary>
public sealed class CardFlowPanel : Panel
{
    public static readonly DependencyProperty KeyProperty = DependencyProperty.RegisterAttached(
        "Key", typeof(string), typeof(CardFlowPanel), new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsParentMeasure));

    public static readonly DependencyProperty WideProperty = DependencyProperty.RegisterAttached(
        "Wide", typeof(bool), typeof(CardFlowPanel), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsParentMeasure));

    public static readonly DependencyProperty GapProperty = DependencyProperty.Register(
        nameof(Gap), typeof(double), typeof(CardFlowPanel), new FrameworkPropertyMetadata(14.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public static readonly DependencyProperty ColumnGapProperty = DependencyProperty.Register(
        nameof(ColumnGap), typeof(double), typeof(CardFlowPanel), new FrameworkPropertyMetadata(40.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public static readonly DependencyProperty ColumnMaxWidthProperty = DependencyProperty.Register(
        nameof(ColumnMaxWidth), typeof(double), typeof(CardFlowPanel), new FrameworkPropertyMetadata(760.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public static readonly DependencyProperty TwoColumnsFromProperty = DependencyProperty.Register(
        nameof(TwoColumnsFrom), typeof(double), typeof(CardFlowPanel), new FrameworkPropertyMetadata(1080.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    private IReadOnlyList<string> _order = [];
    private readonly Dictionary<UIElement, Rect> _places = [];

    public static string GetKey(DependencyObject element) => (string)element.GetValue(KeyProperty);

    public static void SetKey(DependencyObject element, string value) => element.SetValue(KeyProperty, value);

    public static bool GetWide(DependencyObject element) => (bool)element.GetValue(WideProperty);

    public static void SetWide(DependencyObject element, bool value) => element.SetValue(WideProperty, value);

    /// <summary>Kartlar arasındaki dikey boşluk.</summary>
    public double Gap
    {
        get => (double)GetValue(GapProperty);
        set => SetValue(GapProperty, value);
    }

    /// <summary>İki sütun arasındaki yatay boşluk.</summary>
    public double ColumnGap
    {
        get => (double)GetValue(ColumnGapProperty);
        set => SetValue(ColumnGapProperty, value);
    }

    /// <summary>Bir sütunun en geniş hâli.</summary>
    public double ColumnMaxWidth
    {
        get => (double)GetValue(ColumnMaxWidthProperty);
        set => SetValue(ColumnMaxWidthProperty, value);
    }

    /// <summary>Bu genişlikten itibaren iki sütun.</summary>
    public double TwoColumnsFrom
    {
        get => (double)GetValue(TwoColumnsFromProperty);
        set => SetValue(TwoColumnsFromProperty, value);
    }

    /// <summary>
    /// Görünecek kartların anahtarları, sırasıyla. Boşsa XAML'deki sıra kullanılır. "intro" (tanışma) bu sıraya bağlı
    /// değildir: selam kartı en üstteyse onun hemen altına, değilse en üste konur.
    /// </summary>
    public IReadOnlyList<string> Order
    {
        get => _order;
        set
        {
            _order = value;
            InvalidateMeasure();
        }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var available = double.IsInfinity(availableSize.Width) ? ColumnMaxWidth : availableSize.Width;
        var twoColumns = available >= TwoColumnsFrom;
        var total = twoColumns ? Math.Min(available, (ColumnMaxWidth * 2) + ColumnGap) : Math.Min(available, ColumnMaxWidth);
        var column = twoColumns ? Math.Max(0, (total - ColumnGap) / 2) : total;

        var shown = Shown();
        _places.Clear();
        foreach (UIElement child in InternalChildren)
        {
            if (!shown.Contains(child))
            {
                child.Measure(new Size(0, 0));
            }
        }

        // Sütunların o anki dibi; tek sütunda ikisi hep eşittir.
        var left = 0.0;
        var right = 0.0;
        foreach (var child in shown)
        {
            if (!twoColumns || GetWide(child))
            {
                child.Measure(new Size(total, double.PositiveInfinity));
                var top = Math.Max(left, right);
                _places[child] = new Rect(0, top, total, child.DesiredSize.Height);
                left = right = top + child.DesiredSize.Height + Gap;
                continue;
            }

            child.Measure(new Size(column, double.PositiveInfinity));
            if (right < left)
            {
                _places[child] = new Rect(column + ColumnGap, right, column, child.DesiredSize.Height);
                right += child.DesiredSize.Height + Gap;
            }
            else
            {
                _places[child] = new Rect(0, left, column, child.DesiredSize.Height);
                left += child.DesiredSize.Height + Gap;
            }
        }

        return new Size(total, Math.Max(0, Math.Max(left, right) - Gap));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        foreach (UIElement child in InternalChildren)
        {
            child.Arrange(_places.TryGetValue(child, out var place) ? place : new Rect(0, 0, 0, 0));
        }

        return finalSize;
    }

    /// <summary>
    /// Gösterilecek kartlar sırasıyla: Order'daki anahtarlar, araya "intro" (görünürse). Tanışma kartı eskiden selamın
    /// üstüne çıkıyordu; ilk açılışta sayfa "Tanışalım" ile başlıyor, "Günaydın" onun altında kalıyordu.
    /// </summary>
    internal List<UIElement> Shown()
    {
        var children = InternalChildren.Cast<UIElement>().Where(child => child.Visibility != Visibility.Collapsed).ToList();
        if (_order.Count == 0)
        {
            return children;
        }

        var shown = new List<UIElement>();
        foreach (var key in _order)
        {
            shown.AddRange(children.Where(child => GetKey(child) == key));
        }

        var intro = children.Where(child => GetKey(child) == "intro").ToList();
        shown.InsertRange(shown.Count > 0 && GetKey(shown[0]) == "greeting" ? 1 : 0, intro);
        return shown;
    }
}
