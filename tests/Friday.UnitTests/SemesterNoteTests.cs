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

    [Fact]
    public void AnswerCountsTheDaysLeft()
    {
        Assert.StartsWith("Evet", SemesterNote.Spoken(new DateTime(2026, 12, 14, 12, 0, 0)), StringComparison.Ordinal);
        Assert.EndsWith("8 gün kaldı.", SemesterNote.Spoken(new DateTime(2026, 12, 14, 12, 0, 0)), StringComparison.Ordinal);
        Assert.EndsWith("bugün son gün.", SemesterNote.Spoken(new DateTime(2026, 12, 22, 9, 0, 0)), StringComparison.Ordinal);
        Assert.EndsWith("geçti.", SemesterNote.Spoken(new DateTime(2026, 12, 23, 9, 0, 0)), StringComparison.Ordinal);
        Assert.True(SemesterNote.Details.Length > 500);
    }
}
