using Friday.Core;

namespace Friday.UnitTests;

/// <summary>
/// Söz teşekkürle bitince Friday isteği yine yapar ama ardından devam sorusu beklemez; yalnızca teşekkür ise kısa bir
/// karşılıkla konuşmayı kapatır.
/// </summary>
public sealed class ThanksEndingTests
{
    [Theory]
    [InlineData("Bugün neler var, teşekkürler.", "takvim")]
    [InlineData("Bugün neler var. Teşekkür ederim.", "takvim")]
    [InlineData("Bugün neler var teşekkürler Friday", "takvim")]
    [InlineData("5 dakikalık zamanlayıcı kur, sağ ol.", "zamanlayici")]
    [InlineData("Kronometreyi başlat teşekkür ederim", "kronometre")]
    [InlineData("Teşekkürler.", "kapanis")]
    [InlineData("Tamam teşekkürler.", "kapanis")]
    [InlineData("Tamam. Teşekkürler.", "kapanis")]
    [InlineData("Süper, teşekkür ederim Friday.", "kapanis")]
    [InlineData("Çok teşekkür ederim.", "kapanis")]
    [InlineData("Görüşürüz Friday.", "kapanis")]
    public void RequestBeforeThanksStillRuns(string sentence, string tool) =>
        Assert.Equal(tool, QuickIntents.Match(sentence)?.Tool);

    [Theory]
    [InlineData("Bugün neler var, teşekkürler.")]
    [InlineData("Bugün neler var. Teşekkür ederim.")]
    [InlineData("Hatırlat, teşekkür ederim Friday")]
    [InlineData("Tamam sağ ol.")]
    [InlineData("Sağol")]
    [InlineData("Eyvallah!")]
    [InlineData("Görüşürüz.")]
    [InlineData("Teşekkürler…")]
    public void ThanksEndsTheConversation(string sentence) => Assert.True(FollowUpFilter.EndsWithThanks(sentence));

    [Theory]
    [InlineData("Bugün neler var?")]
    [InlineData("Ona nasıl teşekkür ederim?")]
    [InlineData("Teşekkür mektubu yaz.")]
    [InlineData("Teşekkürler için bir e-posta taslağı hazırla.")]
    [InlineData("Sağolasın diye bir şarkı var mı?")]
    [InlineData("")]
    public void OtherSentencesKeepListening(string sentence) => Assert.False(FollowUpFilter.EndsWithThanks(sentence));
}
