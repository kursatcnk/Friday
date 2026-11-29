using System.Globalization;

namespace Friday.Core;

/// <summary>
/// "Beni duyuyor musun", "mikrofon testi": ses döngüsünün iki yarısı da sessizce bozulur (duymayan mikrofon ile çıkmayan
/// ses dışarıdan aynı görünür). Bu cevap "çalışmıyor"u somut bir bilgiye çevirir: hangi mikrofon, ne kadar yüksek, uyandırma
/// sözü açık mı ve ne yapılmalı.
/// </summary>
public static class VoiceCheck
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    /// <param name="device">Son kaydı yapan mikrofon; henüz sesli bir şey söylenmediyse boş.</param>
    /// <param name="peak">Son kayıttaki en yüksek seviye (0–1).</param>
    /// <param name="microphones">Bilgisayardaki mikrofon sayısı.</param>
    /// <param name="wakeWordOn">"Hey Friday" dinleniyor mu.</param>
    /// <param name="hotkey">Konuşma kısayolu ("Ctrl+Alt+F").</param>
    public static string Report(string device, float peak, int microphones, bool wakeWordOn, string hotkey)
    {
        if (microphones == 0)
        {
            return "Bilgisayarda hiç mikrofon bulamadım. Mikrofonu takıp Windows'ta açık olduğundan emin ol.";
        }

        var wake = wakeWordOn ? "\"Hey Friday\" sözünü dinliyorum" : "\"Hey Friday\" kapalı";
        if (device.Length == 0)
        {
            return $"Bu açılıştan beri sesli bir şey söylemedin. {hotkey}'ye basıp konuş, sonra yine sor; {wake}. {microphones} mikrofon görüyorum.";
        }

        var percent = (peak * 100).ToString("0", Turkish);
        var level = peak switch
        {
            < 0.001f => $"{device} hiç ses vermedi. Ayarlar > Ses'ten başka bir mikrofon seç ya da Windows'ta mikrofonun sessize alınmadığına bak.",
            < 0.04f => $"Seni {device} mikrofonundan duydum ama sesin çok kısık geliyor (%{percent}). Mikrofona yaklaş ya da Windows'ta mikrofon seviyesini artır.",
            < 0.1f => $"Seni {device} mikrofonundan duydum; ses biraz kısık (%{percent}) ama anlaşılıyor.",
            > 0.97f => $"Seni {device} mikrofonundan duydum ama ses patlıyor (%{percent}); mikrofon seviyesini biraz düşür.",
            _ => $"Seni {device} mikrofonundan net duyuyorum (ses seviyesi %{percent}).",
        };
        return $"{level} {TurkishGrammar.Capitalize(wake)}.";
    }
}
