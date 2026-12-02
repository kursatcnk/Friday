using Friday.Core;

namespace Friday.UnitTests;

/// <summary>Sesle dosya düzenleme: istek ayrıştırma ve plan (gerçek dosyalara dokunulmaz; yollar uydurmadır).</summary>
public class FileTidyTests
{
    private static readonly DateTime Now = new(2026, 12, 2, 12, 0, 0);
    private const string Folder = @"Z:\yok\İndirilenler";

    [Fact]
    public void PdfsByMonth()
    {
        var request = FileTidy.Parse("indirilenlerdeki PDF'leri aylara göre klasörle");
        Assert.Equal(new TidyRequest("indirilenler", "pdf", true, null), request);
        var plan = FileTidy.Plan(Folder, [
            (Folder + @"\odev.pdf", new DateTime(2026, 11, 5)),
            (Folder + @"\fatura.pdf", new DateTime(2026, 10, 20)),
            (Folder + @"\foto.jpg", new DateTime(2026, 11, 5)),
            (Folder + @"\yeni.pdf", Now.AddMinutes(-1)),
            (Folder + @"\yarim.pdf.crdownload", new DateTime(2026, 11, 1))
        ], request!, Now);
        Assert.Equal(2, plan.Count);
        Assert.Equal(Folder + @"\PDF'ler\2026-11 Kasım\odev.pdf", plan.Single(move => move.From.EndsWith("odev.pdf", StringComparison.Ordinal)).To);
        Assert.Contains("2 PDF 2 klasöre", FileTidy.Describe(request!, plan), StringComparison.Ordinal);
    }

    [Fact]
    public void ScreenshotsIntoOneFolder()
    {
        var request = FileTidy.Parse("masaüstündeki ekran görüntülerini bir klasöre topla");
        Assert.Equal(new TidyRequest("masaustu", "ekran", false, null), request);
        var plan = FileTidy.Plan(@"Z:\yok\Masaüstü", [
            (@"Z:\yok\Masaüstü\Screenshot 2026-11-30 101010.png", new DateTime(2026, 11, 30)),
            (@"Z:\yok\Masaüstü\Ekran görüntüsü 2026-12-01.png", new DateTime(2026, 12, 1)),
            (@"Z:\yok\Masaüstü\tatil.jpg", new DateTime(2026, 8, 1)),
            (@"Z:\yok\Masaüstü\Chrome.lnk", new DateTime(2026, 1, 1))
        ], request!, Now);
        Assert.Equal(2, plan.Count);
        Assert.All(plan, move => Assert.Contains(@"\Ekran görüntüleri\", move.To, StringComparison.Ordinal));
    }

    [Fact]
    public void NamedTargetFolder() =>
        Assert.Equal(new TidyRequest("belgeler", "word", false, "Ödevler"), FileTidy.Parse("belgelerdeki word dosyalarını ödevler klasörüne taşı"));

    [Theory]
    [InlineData("indirilenleri düzenle")]
    [InlineData("masaüstümü topla")]
    [InlineData("PDF'leri özetle")]
    public void PlainOrUnrelatedRequestsAreNotTaken(string sentence) => Assert.Null(FileTidy.Parse(sentence));
}

/// <summary>Esnek düzenleme hızlı yoldan gider; eski "indirilenleri düzenle" yolu değişmez.</summary>
public class FileTidyQuickTests
{
    [Fact]
    public void QuickPath() => Assert.Equal("dosya_duzenle", QuickIntents.Match("indirilenlerdeki PDF'leri aylara göre klasörle")?.Tool);

    [Fact]
    public void PlainDownloadsStaysAsBefore() => Assert.NotEqual("dosya_duzenle", QuickIntents.Match("indirilenleri düzenle")?.Tool);
}
