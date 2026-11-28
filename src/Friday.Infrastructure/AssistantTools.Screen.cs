using System.Runtime.InteropServices;
using System.Windows.Automation;
using Friday.Core;
using Windows.Devices.Radios;

namespace Friday.Infrastructure;

/// <summary>Ekranda yol gösterme ("bana göster") ve Windows ayarları.</summary>
public sealed partial class AssistantTools
{
    /// <summary>"Bana göster": bulunan öğenin ekrandaki yeri; masaüstü uygulaması çevresine bir çerçeve çizer.</summary>
    public event EventHandler<ScreenSpot>? SpotRequested;

    /// <summary>
    /// Öndeki pencerede adı geçen düğmeyi, menüyü, sekmeyi ya da yazıyı bulur, ekranda işaretletir ve yerini söyler.
    /// Pencere öne getirilmez, hiçbir şeye tıklanmaz.
    /// </summary>
    internal async Task<string> ShowOnScreenAsync(string target, CancellationToken cancellationToken)
    {
        if (target.Trim().Length < 2)
        {
            return "Ekranda neyi göstereyim?";
        }

        if (Desktop.Foreground() is not { } window)
        {
            return "Öne açık bir pencere bulamadım.";
        }

        try
        {
            var found = await Task.Run(() => Desktop.Locate(window, target), cancellationToken)
                .WaitAsync(TimeSpan.FromSeconds(5), cancellationToken).ConfigureAwait(false);
            if (found is not { } spot)
            {
                return $"{Desktop.CleanTitle(window.Title)} penceresinde \"{target.Trim()}\" diye bir öğe bulamadım.";
            }

            SpotRequested?.Invoke(this, spot.Spot);
            ledger.Record(DataFlow.Local, "Ekranda gösterme", $"{window.Process} penceresinde bir öğe işaretlendi");
            var where = spot.Spot.Where(spot.Window.X, spot.Window.Y, spot.Window.Width, spot.Window.Height);
            return $"İşaretledim: \"{spot.Spot.Label}\"{(where.Length > 0 ? ", " + where : "")}.";
        }
        catch (Exception exception) when (exception is TimeoutException or ElementNotAvailableException or InvalidOperationException or COMException)
        {
            FridayLog.Info("Ekranda gösterme yapılamadı: " + exception.Message);
            return "Bu pencerenin öğelerini okuyamadım.";
        }
    }

    /// <summary>"windows_ayar": bluetooth, wifi, guc, ekran ya da sayfa.</summary>
    internal async Task<string> WindowsSettingAsync(string action, string value)
    {
        var on = !Simplify(value).Contains("kapa", StringComparison.Ordinal);
        var text = Simplify(action) switch
        {
            "bluetooth" => await WindowsControl.SetRadioAsync(RadioKind.Bluetooth, on, "Bluetooth").ConfigureAwait(false),
            "wifi" => await WindowsControl.SetRadioAsync(RadioKind.WiFi, on, "Wi-Fi").ConfigureAwait(false),
            "guc" => WindowsControl.SetPowerPlan(Simplify(value) switch
            {
                var mode when mode.Contains("performans", StringComparison.Ordinal) => "performans",
                var mode when mode.Contains("tasarruf", StringComparison.Ordinal) => "tasarruf",
                _ => "dengeli"
            }),
            "ekran" => WindowsControl.SwitchDisplay(Simplify(value) switch
            {
                var mode when mode.Contains("genis", StringComparison.Ordinal) || mode.Contains("uzat", StringComparison.Ordinal) => "genislet",
                var mode when mode.Contains("ikinci", StringComparison.Ordinal) => "ikinci",
                "bu" or "buekran" => "bu",
                _ => "cogalt"
            }),
            _ => WindowsSettings.Page(value) is { } page ? WindowsControl.OpenSettings(page) : $"\"{value}\" diye bir Windows ayar sayfası bilmiyorum."
        };
        ledger.Record(DataFlow.Local, "Windows ayarı", text);
        return text;
    }
}
