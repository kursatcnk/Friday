using Friday.Core;

namespace Friday.UnitTests;

/// <summary>İngilizce konuşma moduna geçiş ve dönüş sözleri (bkz. LanguageMode).</summary>
public sealed class LanguageModeTests
{
    [Theory]
    [InlineData("İngilizce konuşalım", "en")]
    [InlineData("Hadi İngilizce konuşalım.", "en")]
    [InlineData("Friday, İngilizce konuşabilir miyiz?", "en")]
    [InlineData("Let's speak English", "en")]
    [InlineData("Türkçe konuşalım", "tr")]
    [InlineData("Türkçeye dön", "tr")]
    [InlineData("Let's speak Turkish.", "tr")]
    [InlineData("Switch back to Turkish", "tr")]
    [InlineData("Turkce konusalim", "tr")]
    public void HearsLanguageSwitches(string text, string language) => Assert.Equal(language, LanguageMode.Requested(text));

    [Theory]
    [InlineData("Bu cümleyi İngilizceye çevir")]
    [InlineData("İngilizce konuşan bir video aç")]
    [InlineData("What's the weather like tomorrow?")]
    [InlineData("Türkçe altyazı aç")]
    public void LeavesOtherRequestsAlone(string text) => Assert.Null(LanguageMode.Requested(text));

    [Fact]
    public void EnglishRepliesKeepTheirDigits() =>
        Assert.Equal("The meeting is at 15:30, room 4.", SpokenText.Clean("The meeting is at **15:30**, room 4.", turkishNumbers: false));
}
