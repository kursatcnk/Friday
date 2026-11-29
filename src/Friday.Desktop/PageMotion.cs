using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Friday.Desktop;

/// <summary>
/// Sayfa açılırken kısa bir giriş: 200 ms'de solarak belirir ve 8 piksel yukarı kayarak yerine oturur (Windows'un kendi
/// uygulamalarındaki gibi). Windows'ta animasyonlar kapalıysa hiç oynamaz. XAML'de: <c>local:PageMotion.Enter="True"</c>.
/// </summary>
internal static class PageMotion
{
    private static readonly Duration Length = new(TimeSpan.FromMilliseconds(200));

    /// <summary>Tasarım görüntüsü (--snapshot) çizilirken kapalı: sayfa anında çizildiği için animasyon boş kare bırakırdı.</summary>
    public static bool Enabled { get; set; } = true;

    public static readonly DependencyProperty EnterProperty =
        DependencyProperty.RegisterAttached("Enter", typeof(bool), typeof(PageMotion), new PropertyMetadata(false, OnEnterChanged));

    public static bool GetEnter(DependencyObject element) => (bool)element.GetValue(EnterProperty);

    public static void SetEnter(DependencyObject element, bool value) => element.SetValue(EnterProperty, value);

    private static void OnEnterChanged(DependencyObject element, DependencyPropertyChangedEventArgs change)
    {
        if (element is FrameworkElement page && change.NewValue is true)
        {
            page.IsVisibleChanged += (_, visible) =>
            {
                if (visible.NewValue is true)
                {
                    Play(page);
                }
            };
        }
    }

    private static void Play(FrameworkElement page)
    {
        if (!Enabled || !SystemParameters.ClientAreaAnimation)
        {
            return;
        }

        if (page.RenderTransform is not TranslateTransform shift)
        {
            shift = new TranslateTransform();
            page.RenderTransform = shift;
        }

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        page.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, Length) { EasingFunction = ease });
        shift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(8, 0, Length) { EasingFunction = ease });
    }
}
