using Friday.Core;

namespace Friday.UnitTests;

/// <summary>İndirilen belgeden öneri: fatura, bilet, teslim tarihi; önemsiz belgede susar.</summary>
public class DownloadInsightTests
{
    private static readonly DateTime Now = new(2026, 12, 2, 14, 0, 0);

    [Fact]
    public void Invoice()
    {
        var offer = DownloadInsight.Analyze("elektrik_aralik.pdf",
            "ABC Elektrik Dağıtım A.Ş. Fatura No: 123 Dönem: Kasım 2026 Ödenecek Tutar: 845,30 TL Son Ödeme Tarihi: 15.12.2026", Now);
        Assert.NotNull(offer);
        Assert.Equal("fatura", offer.Kind);
        Assert.Equal(new DateTime(2026, 12, 14, 10, 0, 0), offer.ReminderAt);
        Assert.Contains("845,30 TL", offer.Speech, StringComparison.Ordinal);
        Assert.StartsWith("Elektrik faturası indi", offer.Speech, StringComparison.Ordinal);
    }

    [Fact]
    public void Ticket()
    {
        var offer = DownloadInsight.Analyze("ebilet.pdf", "E-Bilet PNR: X7K2Q Kalkış Tarihi: 20 Aralık 2026 14:30 İstanbul - Ankara", Now);
        Assert.Equal(new DateTime(2026, 12, 20, 11, 30, 0), offer?.ReminderAt);
    }

    [Fact]
    public void Deadline()
    {
        var offer = DownloadInsight.Analyze("proje_odevi.pdf", "Final projesi. Son teslim tarihi: 18.12.2026. Gruplar en fazla 3 kişi.", Now);
        Assert.Equal("teslim", offer?.Kind);
        Assert.Equal(new DateTime(2026, 12, 17, 20, 0, 0), offer!.ReminderAt);
    }

    [Theory]
    [InlineData("makale.pdf", "Yenilenebilir enerji 2025 sonunda yüzde 27'ye ulaştı.")]
    [InlineData("eski_fatura.pdf", "Fatura. Son ödeme tarihi: 15.10.2026")]
    public void SilentOtherwise(string name, string text) => Assert.Null(DownloadInsight.Analyze(name, text, Now));
}
