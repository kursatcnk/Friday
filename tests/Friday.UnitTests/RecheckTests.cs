using Friday.Core;

namespace Friday.UnitTests;

/// <summary>Son cevaptan şüphe eden sözlerin tanınması (bkz. Recheck); ölçümde yanlış konuya giden örneklerle.</summary>
public sealed class RecheckTests
{
    [Theory]
    [InlineData("Emin misin?")]
    [InlineData("Emin misin, tekrar bak.")]
    [InlineData("Tekrar bak, eksik söyledin.")]
    [InlineData("Yanlış, tekrar kontrol et.")]
    [InlineData("Bir daha kontrol eder misin?")]
    [InlineData("Bir tanesini unuttun, tekrar bak.")]
    [InlineData("Yanlış söyledin, tekrar kontrol et.")]
    [InlineData("Tekrar dön, şu an aynı pencerede değil.")]
    [InlineData("Hayır, doğru değil.")]
    public void HearsDoubt(string text) => Assert.True(Recheck.Asks(text), text);

    [Theory]
    [InlineData("Tekrar bak şu dosyaya")]
    [InlineData("Market listeme süt ekle")]
    [InlineData("Yanlış anladın, yarın dedim")]
    [InlineData("Emin misin bilmem ama hava nasıl")]
    [InlineData("Kontrol listemi aç")]
    [InlineData("")]
    public void LeavesRequestsAlone(string text) => Assert.False(Recheck.Asks(text), text);
}
