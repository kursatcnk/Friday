namespace Friday.Core;

/// <summary>
/// Sunum modunun örnek kayıtları: bir öğrencinin haftası. Friday'in kendi komutlarıyla eklenir (dosya biçimi elle yazılmaz),
/// böylece kayıtlar gerçek kullanımdaki gibi olur. Kişisel bilgi yoktur.
/// </summary>
public static class PresentationSeed
{
    public static IReadOnlyList<string> Sentences { get; } =
    [
        "yarın saat 9'da matematik dersi hatırlat",
        "cuma 14:30'da proje toplantısını hatırlat",
        "her ayın 1'inde yurt ücretini hatırlat",
        "fizik ödevini perşembeye kadar yapılacaklara ekle",
        "yapılacaklara ekle: kütüphaneden veri yapıları kitabını al",
        "listeye süt ekle",
        "listeye yumurta ekle",
        "listeye kahve ekle",
        "kahveye 80 lira harcadım",
        "markete 340 lira harcadım",
        "kitaba 250 lira harcadım",
        "kitap okuma alışkanlığı ekle",
        "spor alışkanlığı ekle",
        "not al: final sınavı 12 ocakta, ilk altı ünite",
    ];
}
