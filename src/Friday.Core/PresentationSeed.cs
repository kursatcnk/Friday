namespace Friday.Core;

/// <summary>
/// Sunum modunun açılışta eklenen örnekleri: bir iş analistinin bugün söyledikleri (dört haftalık geçmiş ayrıca yazılır).
/// Friday'in kendi komutlarıyla eklenir (dosya biçimi elle yazılmaz), böylece kayıtlar gerçek kullanımdaki gibi olur.
/// Kişisel bilgi yoktur.
/// </summary>
public static class PresentationSeed
{
    public static IReadOnlyList<string> Sentences { get; } =
    [
        "yarın saat 11'de paydaş toplantısı hatırlat",
        "her ayın 5'inde kira ödemesi hatırlat",
        "yapılacaklara ekle: veri bilimi raporuna kaynakça ekle",
        "listeye deterjan ekle",
        "listeye kahve ekle",
        "kahveye 120 lira harcadım",
        "markete 640 lira harcadım",
        "not al: klinik sitesinde randevu formu cumartesiye hazır olacak",
    ];
}
