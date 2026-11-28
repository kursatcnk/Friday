using System.Globalization;

namespace Friday.Core;

/// <summary>Bir Windows ayar sayfası: söylenen ad, açılacak ms-settings adresi ve cevapta kullanılacak ad.</summary>
public sealed record SettingsPage(string Uri, string Title);

/// <summary>"Bluetooth ayarlarını aç", "gece ışığı ayarları": söylenen adı Windows ayar sayfasına çevirir.</summary>
public static class WindowsSettings
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    // Uzun adlar önce denenir ("varsayılan uygulama" "uygulama"dan önce).
    private static readonly (string Spoken, SettingsPage Page)[] Pages =
    [
        ("varsayılan uygulama", new("ms-settings:defaultapps", "varsayılan uygulamalar")),
        ("başlangıç uygulama", new("ms-settings:startupapps", "başlangıç uygulamaları")),
        ("dokunmatik yüzey", new("ms-settings:devices-touchpad", "dokunmatik yüzey")),
        ("windows update", new("ms-settings:windowsupdate", "Windows Update")),
        ("rahatsız etme", new("ms-settings:quiethours", "rahatsız etme")),
        ("erişilebilirlik", new("ms-settings:easeofaccess", "erişilebilirlik")),
        ("kişiselleştirme", new("ms-settings:personalization", "kişiselleştirme")),
        ("duvar kağıd", new("ms-settings:personalization-background", "arka plan")),
        ("kilit ekran", new("ms-settings:lockscreen", "kilit ekranı")),
        ("gece ışığ", new("ms-settings:nightlight", "gece ışığı")),
        ("arka plan", new("ms-settings:personalization-background", "arka plan")),
        ("güncelleme", new("ms-settings:windowsupdate", "Windows Update")),
        ("projeksiyon", new("ms-settings:project", "projeksiyon")),
        ("bildirim", new("ms-settings:notifications", "bildirim")),
        ("bluetooth", new("ms-settings:bluetooth", "Bluetooth")),
        ("depolama", new("ms-settings:storagesense", "depolama")),
        ("uygulama", new("ms-settings:appsfeatures", "uygulama")),
        ("kablosuz", new("ms-settings:network-wifi", "Wi-Fi")),
        ("touchpad", new("ms-settings:devices-touchpad", "dokunmatik yüzey")),
        ("gizlilik", new("ms-settings:privacy", "gizlilik")),
        ("mikrofon", new("ms-settings:privacy-microphone", "mikrofon izinleri")),
        ("internet", new("ms-settings:network-status", "ağ ve internet")),
        ("hakkında", new("ms-settings:about", "sistem bilgisi")),
        ("yazıcı", new("ms-settings:printers", "yazıcı")),
        ("klavye", new("ms-settings:keyboard", "klavye")),
        ("kamera", new("ms-settings:privacy-webcam", "kamera izinleri")),
        ("wi-fi", new("ms-settings:network-wifi", "Wi-Fi")),
        ("tarih", new("ms-settings:dateandtime", "tarih ve saat")),
        ("proxy", new("ms-settings:network-proxy", "proxy")),
        ("ekran", new("ms-settings:display", "ekran")),
        ("wifi", new("ms-settings:network-wifi", "Wi-Fi")),
        ("fare", new("ms-settings:mousetouchpad", "fare")),
        ("renk", new("ms-settings:colors", "renk")),
        ("tema", new("ms-settings:themes", "tema")),
        ("saat", new("ms-settings:dateandtime", "tarih ve saat")),
        ("pano", new("ms-settings:clipboard", "pano")),
        ("odak", new("ms-settings:quiethours", "odak")),
        ("disk", new("ms-settings:storagesense", "depolama")),
        ("güç", new("ms-settings:powersleep", "güç ve uyku")),
        ("pil", new("ms-settings:batterysaver", "pil")),
        ("vpn", new("ms-settings:network-vpn", "VPN")),
        ("ses", new("ms-settings:sound", "ses")),
        ("dil", new("ms-settings:regionlanguage", "dil ve bölge")),
        ("ağ", new("ms-settings:network-status", "ağ ve internet")),
    ];

    /// <summary>Söylenen sayfa adı ("bluetooth", "gece ışığı", "windows'un ses"); bilinmiyorsa null.</summary>
    public static SettingsPage? Page(string spoken)
    {
        var name = spoken.Trim().ToLower(Turkish);
        if (name.StartsWith("windows'un ", StringComparison.Ordinal) || name.StartsWith("windows ", StringComparison.Ordinal) && !name.StartsWith("windows update", StringComparison.Ordinal))
        {
            name = name[(name.IndexOf(' ', StringComparison.Ordinal) + 1)..];
        }

        foreach (var (key, page) in Pages)
        {
            // Kısa adlar ("ses", "ağ", "dil") tam söz olarak geçmeli; "sesli", "dilek" eşleşmez.
            if (key.Length <= 4 ? name == key || name.StartsWith(key + " ", StringComparison.Ordinal) || name.StartsWith(key + "'", StringComparison.Ordinal)
                : name.StartsWith(key, StringComparison.Ordinal))
            {
                return page;
            }
        }

        return null;
    }
}
