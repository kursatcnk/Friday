using Friday.Core;

namespace Friday.UnitTests;

/// <summary>
/// Hızlı yol ayrıştırıcısı hiçbir zaman hata fırlatmamalı: gün, gün bölümü, saat ve kalıpların birleşimleri taranır.
/// ("Yarından sonra dişçiyi hatırlat" bir kez zaman ayrıştırıcısını çökertmişti.)
/// </summary>
public class QuickIntentFuzzTests
{
    private static readonly string[] Days =
        ["", "bugün", "yarın", "yarından sonra", "öbür gün", "hafta sonu", "haftasonu", "pazartesi", "salı", "cuma", "geçen salı", "ayın 15'inde", "3 aralık"];

    private static readonly string[] Parts = ["", "sabah", "sabahı", "öğlen", "öğleden sonra", "akşam", "akşamı", "gece", "gecesi"];

    private static readonly string[] Hours = ["", "9'da", "saat 3'te", "15:30'da", "8 buçukta", "24'te", "0'da"];

    private static readonly string[] Templates =
    [
        "{0} dişçiyi hatırlat", "{0} ne yapıyordum", "{0} neye bakıyordum", "{0} hava nasıl", "{0} programım ne",
        "sunum işini {0} ertele", "her {0} ilacımı hatırlat", "{0} toplantı var", "hayır {0}", "{0} kaç derece",
    ];

    public static TheoryData<string> Sentences()
    {
        var data = new TheoryData<string>();
        foreach (var template in Templates)
        {
            foreach (var day in Days)
            {
                foreach (var part in Parts)
                {
                    foreach (var hour in Hours.Take(day.Length == 0 && part.Length == 0 ? Hours.Length : 3))
                    {
                        var when = string.Join(' ', new[] { day, part, hour }.Where(piece => piece.Length > 0));
                        data.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture, template, when).Trim());
                    }
                }
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Sentences))]
    public void NeverThrows(string sentence)
    {
        var exception = Record.Exception(() => QuickIntents.Match(sentence));
        Assert.Null(exception);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("?!.,")]
    [InlineData("'")]
    [InlineData("her")]
    [InlineData("her ayın")]
    [InlineData("her ayın 99'unda kirayı hatırlat")]
    [InlineData("saat 99'da uyandır")]
    [InlineData("hayır 25'te")]
    [InlineData("ekranda nerede")]
    [InlineData("onu")]
    [InlineData("bluetooth'u")]
    public void OddInputsNeverThrow(string sentence) => Assert.Null(Record.Exception(() => QuickIntents.Match(sentence)));
}
