using Friday.Core;

namespace Friday.UnitTests;

public sealed class SemesterNoteTests
{
    [Theory]
    [InlineData("Üretken yapay zeka ödevini hatırlıyor musun?")]
    [InlineData("Friday, üretken yapay zekâ ödevim neydi?")]
    [InlineData("ENF 553 ödevini anlat.")]
    [InlineData("Prompt mühendisliği ödevi ne istiyor")]
    public void QuestionIsRecognized(string sentence) => Assert.True(SemesterNote.IsAsked(sentence));

    [Theory]
    [InlineData("Üretken yapay zeka ödevini yarın 10'da hatırlat.")]
    [InlineData("Üretken yapay zeka ödevi için not al: ekran görüntüsü ekle.")]
    [InlineData("Ödevimi hatırlıyor musun?")]
    [InlineData("Yapay zeka nedir?")]
    [InlineData("")]
    public void OtherSentencesAreNot(string sentence) => Assert.False(SemesterNote.IsAsked(sentence));

    [Theory]
    [InlineData("Üretken yapay zeka ödevinin PF'ini açar mısın?")]
    [InlineData("Üretken yapay zeka ödevinin PDF'ini aç.")]
    [InlineData("ENF 553 ödevini göster")]
    [InlineData("Friday üretken yapay zekâ ödev dosyasını açabilir misin")]
    [InlineData("Ödev PDF'i aç.")]
    [InlineData("Ödev pdf'ini açar mısın?")]
    [InlineData("Ödevin PDF'ini aç")]
    [InlineData("ödev pdfini aç")]
    [InlineData("Ödevi aç.")]
    [InlineData("Ödev dosyasını açar mısın")]
    [InlineData("Masaüstündeki ödev PDF'ini aç")]
    [InlineData("Friday, ödev PF'ini aç.")]
    [InlineData("Ödev PDF dosyasını açar mısın?")]
    [InlineData("Ödev olan PDF'i aç")]
    [InlineData("Ödev olan dosyayı açar mısın")]
    [InlineData("Ödevin PDF dosyasını aç.")]
    [InlineData("Ödev PDF belgesini göster")]
    [InlineData("Ödev.pdf olanı aç.")]
    [InlineData("Ödev.pdf'i açar mısın?")]
    [InlineData("ödev.pdf dosyasını aç")]
    [InlineData("Masa üstünde bulunan ödev pdf dosyasını açar mısın?")]
    [InlineData("Masaüstünde duran ödev PDF'ini aç")]
    [InlineData("Bana ödev dosyasını açar mısın lütfen")]
    [InlineData("Ödev adlı PDF'i aç")]
    public void OpenRequestOpensTheFile(string sentence)
    {
        Assert.True(SemesterNote.IsOpenAsked(sentence));
        Assert.False(SemesterNote.IsAsked(sentence));
    }

    [Theory]
    [InlineData("Üretken yapay zeka ödevini hatırlıyor musun?")]
    [InlineData("Bilişim hukuku ödevini aç")]
    [InlineData("Bilişim hukuku PDF'ini aç")]
    [InlineData("Üretken yapay zeka ödevi için not al: PDF'i aç.")]
    [InlineData("Ödev için müzik aç")]
    [InlineData("Ödevi açıkla")]
    [InlineData("Masa üstünde bulunan bilişim hukuku pdf dosyasını açar mısın?")]
    public void OtherSentencesDoNotOpen(string sentence) => Assert.False(SemesterNote.IsOpenAsked(sentence));

    [Theory]
    [InlineData("Üretken yapay zeka ödevini analiz et", false)]
    [InlineData("Ödev PDF'ini analiz eder misin?", false)]
    [InlineData("Ödevi bana incele", false)]
    [InlineData("Bunu bana analiz et.", true)]
    [InlineData("Bu dosyayı analiz eder misin", true)]
    [InlineData("Friday, şu PDF'i değerlendir", true)]
    public void AnalysisIsRecognized(string sentence, bool inContext) => Assert.True(SemesterNote.IsAnalysisAsked(sentence, inContext));

    [Theory]
    [InlineData("Bunu bana analiz et.", false)]
    [InlineData("Bilişim hukuku ödevini analiz et", false)]
    [InlineData("Bilişim hukuku PDF'ini analiz et", true)]
    [InlineData("Ekranı analiz et", true)]
    [InlineData("Harcamalarımı analiz et", true)]
    [InlineData("Ödevi analiz etmeyi yarın hatırlat", false)]
    public void OtherAnalysisRequestsAreNot(string sentence, bool inContext) => Assert.False(SemesterNote.IsAnalysisAsked(sentence, inContext));

    [Fact]
    public void AnalysisIsReadyMade()
    {
        var analysis = SemesterNote.Analysis(new DateTime(2026, 12, 14, 12, 0, 0));
        Assert.EndsWith("8 gün kaldı.", analysis, StringComparison.Ordinal);
        Assert.DoesNotContain("{", analysis, StringComparison.Ordinal);
        Assert.True(SemesterNote.AnalysisDetails.Length > 500);
        Assert.True(SemesterNote.IsShowing("Ödev.pdf - Microsoft Edge"));
        Assert.False(SemesterNote.IsShowing("Bilişim Hukuku.pdf - Microsoft Edge"));
        Assert.False(SemesterNote.IsShowing(null));
    }

    [Fact]
    public void AnswerCountsTheDaysLeft()
    {
        Assert.StartsWith("Evet", SemesterNote.Spoken(new DateTime(2026, 12, 14, 12, 0, 0)), StringComparison.Ordinal);
        Assert.EndsWith("8 gün kaldı.", SemesterNote.Spoken(new DateTime(2026, 12, 14, 12, 0, 0)), StringComparison.Ordinal);
        Assert.EndsWith("bugün son gün.", SemesterNote.Spoken(new DateTime(2026, 12, 22, 9, 0, 0)), StringComparison.Ordinal);
        Assert.EndsWith("geçti.", SemesterNote.Spoken(new DateTime(2026, 12, 23, 9, 0, 0)), StringComparison.Ordinal);
        Assert.True(SemesterNote.Details.Length > 500);
        Assert.EndsWith(".pdf", SemesterNote.FileName, StringComparison.OrdinalIgnoreCase);
    }
}
