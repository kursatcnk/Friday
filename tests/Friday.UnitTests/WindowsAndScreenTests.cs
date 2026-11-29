using Friday.Core;

namespace Friday.UnitTests;

/// <summary>Windows ayar komutları, "bana göster" ve ekran yazısının yeterliliği.</summary>
public class WindowsAndScreenTests
{
    [Theory]
    [InlineData("bluetooth'u kapat", "bluetooth", "kapat")]
    [InlineData("Bluetooth'u aç", "bluetooth", "ac")]
    [InlineData("wifi'ı kapat", "wifi", "kapat")]
    [InlineData("Wi-Fi'ı açar mısın", "wifi", "ac")]
    [InlineData("performans modunu aç", "guc", "performans")]
    [InlineData("güç tasarrufu moduna geç", "guc", "tasarruf")]
    [InlineData("dengeli planına geç", "guc", "dengeli")]
    [InlineData("ekranı çoğalt", "ekran", "cogalt")]
    [InlineData("ekranı genişlet", "ekran", "genislet")]
    [InlineData("projeksiyona yansıt", "ekran", "cogalt")]
    [InlineData("sadece ikinci ekranı kullan", "ekran", "ikinci")]
    [InlineData("ses ayarlarını aç", "sayfa", "ses")]
    [InlineData("gece ışığını aç", "sayfa", "gece ışığını")]
    [InlineData("windows güncelleme ayarlarına gir", "sayfa", "windows güncelleme")]
    public void UnderstandsWindowsSettings(string sentence, string action, string value)
    {
        var command = QuickIntents.Match(sentence);
        Assert.Equal("windows_ayar", command?.Tool);
        Assert.Equal(action, command!.Arguments["islem"]);
        Assert.Equal(value, command.Arguments["deger"], ignoreCase: true);
    }

    [Theory]
    [InlineData("spotify'ı kapat", "windows_ayar")]
    [InlineData("ekran görüntüsü al", "windows_ayar")]
    [InlineData("ekranı kapat", "windows_ayar")]
    [InlineData("friday ayarlarını aç", "windows_ayar")]
    public void OtherCommandsAreNotWindowsSettings(string sentence, string tool) =>
        Assert.NotEqual(tool, QuickIntents.Match(sentence)?.Tool);

    [Theory]
    [InlineData("bluetooth", "ms-settings:bluetooth")]
    [InlineData("gece ışığı", "ms-settings:nightlight")]
    [InlineData("windows update", "ms-settings:windowsupdate")]
    [InlineData("varsayılan uygulama", "ms-settings:defaultapps")]
    [InlineData("uygulama", "ms-settings:appsfeatures")]
    [InlineData("ses", "ms-settings:sound")]
    public void FindsSettingsPages(string spoken, string uri) => Assert.Equal(uri, WindowsSettings.Page(spoken)?.Uri);

    [Theory]
    [InlineData("sesli mesaj")]
    [InlineData("friday")]
    public void UnknownPagesAreNotGuessed(string spoken) => Assert.Null(WindowsSettings.Page(spoken));

    [Theory]
    [InlineData("kaydet düğmesi nerede", "kaydet")]
    [InlineData("ekranda ayarlar nerede", "ayarlar")]
    [InlineData("bana dosya menüsünü göster", "dosya")]
    [InlineData("yeni sekme butonu hangisi", "yeni sekme")]
    public void ShowsThingsOnScreen(string sentence, string target)
    {
        var command = QuickIntents.Match(sentence);
        Assert.Equal("goster", command?.Tool);
        Assert.Equal(target, command!.Arguments["hedef"], ignoreCase: true);
    }

    [Theory]
    [InlineData("anahtarlarım nerede")]
    [InlineData("bana hava durumunu göster")]
    public void OrdinaryQuestionsAreNotScreenSearches(string sentence) => Assert.NotEqual("goster", QuickIntents.Match(sentence)?.Tool);

    [Theory]
    [InlineData(900, 10, "pencerenin sağ üstünde")]
    [InlineData(480, 380, "pencerenin ortasında")]
    [InlineData(20, 740, "pencerenin sol altında")]
    [InlineData(480, 740, "pencerenin alt ortasında")]
    public void DescribesWhereTheSpotIs(double x, double y, string where) =>
        Assert.Equal(where, new ScreenSpot(x, y, 40, 20, "Kaydet").Where(0, 0, 1000, 800));

    [Fact]
    public void ButtonNamesAloneAreNotEnoughText()
    {
        Assert.False(ScreenText.IsUseful("Dosya\nDüzen\nGörünüm\nKaydet\nKapat"));
        Assert.True(ScreenText.IsUseful(string.Join(' ', Enumerable.Repeat("Bağlantı zaman aşımına uğradı, sunucu yanıt vermiyor.", 4))));
    }

    [Theory]
    [InlineData("bu resimde ne var", true)]
    [InlineData("bu hata ne demek", false)]
    public void PictureQuestionsNeedTheVisionModel(string question, bool picture) => Assert.Equal(picture, ScreenText.NeedsPicture(question));

    [Theory]
    [InlineData("bu belgeyi özetle", "ozetle")]
    [InlineData("bunu türkçeye çevir", "cevir")]
    [InlineData("bu belge ne anlatıyor", "acikla")]
    public void ExplorerMenuRequestsUseTheFrontDocument(string spoken, string action)
    {
        var command = QuickIntents.Match(spoken);
        Assert.Equal("onumdeki", command?.Tool);
        Assert.Equal(action, command!.Arguments["islem"]);
    }
}
