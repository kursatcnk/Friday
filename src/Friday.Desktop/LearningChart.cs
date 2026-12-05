using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Friday.Desktop;

/// <summary>Öğrenme grafiğinde bir nokta: o tur sonrası kullanılan modelin başarısı.</summary>
/// <param name="Own">Kullanıcının söyleyişlerinde araç bulma (0–1).</param>
/// <param name="General">2.506 cümlelik genel testte araç bulma (0–1).</param>
/// <param name="Deployed">Bu turda yeni model devreye girdi mi (girmediyse nokta içi boş çizilir).</param>
public sealed record LearningPoint(string Label, double Own, double General, bool Deployed);

/// <summary>
/// Kendi kendine öğrenmenin seyri: her eğitim turundan sonra kullanılan modelin kullanıcının söyleyişlerinde araç bulması
/// (yazı renginde, kalın) ve genel testteki araç bulması (soluk, kesikli). Devreye girmeyen turlar içi boş noktayla gösterilir; son değerler
/// çizginin ucuna yazılır. Eksenler sade tutulur: yalnızca %25'lik ince ızgara.
/// </summary>
public sealed class LearningChart : FrameworkElement
{
    public static readonly DependencyProperty PointsProperty = DependencyProperty.Register(
        nameof(Points), typeof(IReadOnlyList<LearningPoint>), typeof(LearningChart),
        new FrameworkPropertyMetadata(Array.Empty<LearningPoint>(), FrameworkPropertyMetadataOptions.AffectsRender));

    private static readonly Typeface Labels = new("Segoe UI Variable Small");

    public IReadOnlyList<LearningPoint> Points
    {
        get => (IReadOnlyList<LearningPoint>)GetValue(PointsProperty);
        set => SetValue(PointsProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize) => new(0, 150);

    protected override void OnRender(DrawingContext drawingContext)
    {
        var points = Points;
        if (ActualWidth <= 0 || points.Count == 0)
        {
            return;
        }

        Brush Theme(string key, Color fallback) => TryFindResource(key) as Brush ?? new SolidColorBrush(fallback);
        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        FormattedText Text(string text, Brush brush, double size = 10.5) =>
            new(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Labels, size, brush, dpi);

        const double left = 30;
        const double right = 44;
        const double top = 8;
        const double bottom = 22;
        var width = Math.Max(1, ActualWidth - left - right);
        var height = Math.Max(1, ActualHeight - top - bottom);
        double Y(double rate) => top + ((1 - Math.Clamp(rate, 0, 1)) * height);
        double X(int index) => left + (points.Count == 1 ? width / 2 : index * width / (points.Count - 1));

        var faint = Theme("FaintBrush", Color.FromRgb(0x6E, 0x6C, 0x67));
        var grid = new Pen(Theme("LineBrush", Color.FromArgb(0x16, 0xFF, 0xFF, 0xFF)), 1);
        grid.Freeze();
        foreach (var rate in (double[])[0.25, 0.5, 0.75, 1])
        {
            var y = Math.Round(Y(rate)) + 0.5;
            drawingContext.DrawLine(grid, new Point(left, y), new Point(left + width, y));
            var label = Text("%" + (rate * 100).ToString("0", CultureInfo.InvariantCulture), faint);
            drawingContext.DrawText(label, new Point(left - label.Width - 6, y - (label.Height / 2)));
        }

        var background = Theme("AppBackgroundBrush", Color.FromRgb(0x1C, 0x1B, 0x1A));
        double? labelAt = null;
        Series(points.Select(point => point.General).ToList(), Theme("MutedBrush", Color.FromRgb(0xA3, 0xA1, 0x9B)), 1.25, dashed: true);
        Series(points.Select(point => point.Own).ToList(), Theme("TextBrush", Color.FromRgb(0xF2, 0xF1, 0xEE)), 2, dashed: false);

        // Tur etiketleri: çoksa yalnızca ilk, son ve aradaki birkaç tanesi.
        var step = Math.Max(1, (int)Math.Ceiling(points.Count / 6.0));
        for (var index = 0; index < points.Count; index++)
        {
            if (index % step != 0 && index != points.Count - 1)
            {
                continue;
            }

            var label = Text(points[index].Label, faint);
            var x = Math.Clamp(X(index) - (label.Width / 2), 0, ActualWidth - label.Width);
            drawingContext.DrawText(label, new Point(x, top + height + 6));
        }

        void Series(IReadOnlyList<double> values, Brush brush, double thickness, bool dashed)
        {
            var pen = new Pen(brush, thickness) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            pen.Freeze();
            var line = dashed ? new Pen(brush, thickness) { DashStyle = new DashStyle([3, 3], 0) } : pen;
            line.Freeze();
            if (values.Count > 1)
            {
                var geometry = new StreamGeometry();
                using (var context = geometry.Open())
                {
                    context.BeginFigure(new Point(X(0), Y(values[0])), false, false);
                    for (var index = 1; index < values.Count; index++)
                    {
                        context.LineTo(new Point(X(index), Y(values[index])), true, true);
                    }
                }

                geometry.Freeze();
                drawingContext.DrawGeometry(null, line, geometry);
            }

            for (var index = 0; index < values.Count; index++)
            {
                var filled = points[index].Deployed || index == 0;
                drawingContext.DrawEllipse(filled ? brush : background, pen, new Point(X(index), Y(values[index])), thickness + 1.5, thickness + 1.5);
            }

            // Uçtaki değer; iki çizgi aynı yerde bitiyorsa ikinci etiket üst üste binmesin diye kaydırılır.
            var last = Text("%" + Math.Round(values[^1] * 100).ToString(CultureInfo.InvariantCulture), brush, 11);
            var y = Y(values[^1]);
            if (labelAt is { } other && Math.Abs(other - y) < last.Height)
            {
                y = other < y ? other + last.Height : other - last.Height;
            }

            labelAt = y;
            drawingContext.DrawText(last, new Point(X(values.Count - 1) + 8, y - (last.Height / 2)));
        }
    }
}
