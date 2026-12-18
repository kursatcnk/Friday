using System.Windows;
using System.Windows.Automation;

namespace Friday.Desktop;

/// <summary>
/// Giriş kutularının ortak ekleri. <c>local:Field.Placeholder</c>: kutu boşken görünen soluk ipucu; TextBox şablonu onu
/// yazının başladığı yere hizalı çizer. Eskiden her sayfa kutunun üstüne ayrı bir TextBlock bindiriyordu; kenar boşlukları
/// kutudan kutuya değişiyor, ekran okuyucu da boş kutunun ne için olduğunu duymuyordu. Ad verilmemiş kutuda yer tutucu
/// erişilebilir ad olur. <c>local:Field.Icon</c>: kutunun solundaki simge (arama kutusu).
/// </summary>
public static class Field
{
    public static readonly DependencyProperty PlaceholderProperty = DependencyProperty.RegisterAttached(
        "Placeholder", typeof(string), typeof(Field), new FrameworkPropertyMetadata("", OnPlaceholderChanged));

    public static readonly DependencyProperty IconProperty = DependencyProperty.RegisterAttached(
        "Icon", typeof(string), typeof(Field), new FrameworkPropertyMetadata(""));

    public static string GetPlaceholder(DependencyObject element) => (string)element.GetValue(PlaceholderProperty);

    public static void SetPlaceholder(DependencyObject element, string value) => element.SetValue(PlaceholderProperty, value);

    public static string GetIcon(DependencyObject element) => (string)element.GetValue(IconProperty);

    public static void SetIcon(DependencyObject element, string value) => element.SetValue(IconProperty, value);

    private static void OnPlaceholderChanged(DependencyObject element, DependencyPropertyChangedEventArgs change)
    {
        var name = AutomationProperties.GetName(element);
        if (string.IsNullOrEmpty(name) || name == change.OldValue as string)
        {
            AutomationProperties.SetName(element, (string)change.NewValue);
        }
    }
}
