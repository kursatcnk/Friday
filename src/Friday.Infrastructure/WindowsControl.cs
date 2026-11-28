using System.Diagnostics;
using System.Runtime.InteropServices;
using Friday.Core;
using Windows.Devices.Radios;

namespace Friday.Infrastructure;

/// <summary>
/// Windows ayarları: Bluetooth ve Wi-Fi radyoları, güç planı, ekran modu (çoğalt/genişlet) ve ayar sayfaları. Hepsi
/// Windows'un kendi araçlarıyla (WinRT Radio, powercfg, DisplaySwitch, ms-settings) yapılır; indirme gerekmez.
/// </summary>
internal static class WindowsControl
{
    public static async Task<string> SetRadioAsync(RadioKind kind, bool on, string label)
    {
        try
        {
            if (await Radio.RequestAccessAsync() != RadioAccessStatus.Allowed)
            {
                return $"Windows {label} ayarını değiştirmeme izin vermedi. Gizlilik ayarlarında \"radyolar\" iznini açabilirsin.";
            }

            var radios = await Radio.GetRadiosAsync();
            if (radios.FirstOrDefault(radio => radio.Kind == kind) is not { } target)
            {
                return $"Bu bilgisayarda {label} yok.";
            }

            if (target.State == RadioState.On == on)
            {
                return $"{label} zaten {(on ? "açık" : "kapalı")}.";
            }

            return await target.SetStateAsync(on ? RadioState.On : RadioState.Off) == RadioAccessStatus.Allowed
                ? $"{label} {(on ? "açıldı" : "kapatıldı")}." + (on ? "" : $" Geri açmak için \"{label} aç\" demen yeter.")
                : $"{label} ayarını değiştiremedim.";
        }
        catch (Exception exception) when (exception is COMException or UnauthorizedAccessException or InvalidOperationException)
        {
            FridayLog.Warn($"{label} değiştirilemedi: {exception.Message}");
            return $"{label} ayarını değiştiremedim.";
        }
    }

    /// <summary>Güç planı: performans (SCHEME_MIN), dengeli ya da tasarruf (SCHEME_MAX).</summary>
    public static string SetPowerPlan(string mode)
    {
        var (alias, name) = mode switch
        {
            "performans" => ("SCHEME_MIN", "Yüksek performans"),
            "tasarruf" => ("SCHEME_MAX", "Güç tasarrufu"),
            _ => ("SCHEME_BALANCED", "Dengeli")
        };
        return Run("powercfg.exe", ["/setactive", alias]) == 0
            ? $"{name} güç planına geçtim."
            : $"Bu bilgisayarda {name.ToLower(System.Globalization.CultureInfo.GetCultureInfo("tr-TR"))} planı yok; güç modunu Ayarlar > Sistem > Güç'ten seçebilirsin.";
    }

    /// <summary>Ekran modu (Win+P ile aynı): çoğalt, genişlet, yalnızca bu ekran, yalnızca ikinci ekran.</summary>
    public static string SwitchDisplay(string mode)
    {
        var (argument, said) = mode switch
        {
            "genislet" => ("/extend", "Ekranı genişlettim"),
            "bu" => ("/internal", "Görüntüyü yalnızca bu ekrana aldım"),
            "ikinci" => ("/external", "Görüntüyü yalnızca ikinci ekrana aldım"),
            _ => ("/clone", "Ekranı çoğalttım; projeksiyonda da aynısı görünür")
        };
        return Run("DisplaySwitch.exe", [argument]) is 0 or 1 ? said + "." : "Ekran modunu değiştiremedim; Win+P ile de seçebilirsin.";
    }

    public static string OpenSettings(SettingsPage page)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo(page.Uri) { UseShellExecute = true });
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            FridayLog.Warn("Ayar sayfası açılamadı: " + exception.Message);
            return "Ayar sayfasını açamadım.";
        }

        return page.Uri == "ms-settings:nightlight"
            ? "Gece ışığını Windows yazılımla açıp kapatmaya izin vermiyor; ayar sayfasını açtım, oradan tek dokunuşla değiştirebilirsin. Win+A hızlı ayarlarında da var."
            : $"Windows'un {page.Title} ayarlarını açtım.";
    }

    private static int Run(string tool, string[] arguments)
    {
        try
        {
            var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, tool), arguments)
            {
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using var process = Process.Start(start);
            if (process is null)
            {
                return -1;
            }

            process.WaitForExit(8000);
            return process.HasExited ? process.ExitCode : -1;
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            FridayLog.Warn($"{tool} çalıştırılamadı: {exception.Message}");
            return -1;
        }
    }
}
