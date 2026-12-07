using Friday.Core;
using Friday.Infrastructure;

namespace Friday.UnitTests;

/// <summary>
/// Pano geçmişi paneli: tür tanıma, içinden bağlantı çıkarma, saklanmayacak metinler, sesli komutlar ve geçmişin kendisi.
/// Testler gerçek panoya dokunmaz (geçmiş izlemesi açılmaz, yalnızca Add çağrılır).
/// </summary>
public class ClipboardPanelTests
{
    [Theory]
    [InlineData("https://www.example.com/ders?hafta=12", ClipKind.Link)]
    [InlineData("www.example.com", ClipKind.Link)]
    [InlineData("ornek.kisi@example.com", ClipKind.Email)]
    [InlineData("0532 123 45 67", ClipKind.Phone)]
    [InlineData("+90 532 123 45 67", ClipKind.Phone)]
    [InlineData("1.250,50 TL", ClipKind.Number)]
    [InlineData("public void Run()\n{\n    Start();\n}", ClipKind.Code)]
    [InlineData("Toplantı cuma 14.00'te.", ClipKind.Text)]
    [InlineData("Şu siteye bak: https://example.com/a", ClipKind.Text)]
    public void Classifies(string text, ClipKind kind) => Assert.Equal(kind, ClipKinds.Of(text));

    [Fact]
    public void ExtractsLinkFromSentence()
    {
        Assert.Equal("https://example.com/a", ClipKinds.Extract("Şu siteye bak: https://example.com/a.", ClipKind.Link));
        Assert.Null(ClipKinds.Extract("bağlantı yok", ClipKind.Link));
        Assert.Equal("ali@example.com", ClipKinds.Extract("mail: ali@example.com", ClipKind.Email));
    }

    [Fact]
    public void FindsNewestOfKind()
    {
        var now = new DateTime(2026, 12, 2, 12, 0, 0);
        List<ClipEntry> entries =
        [
            new("düz metin", now),
            new("https://yeni.example.com", now.AddMinutes(-1)),
            new("https://eski.example.com", now.AddMinutes(-5)),
        ];
        var found = ClipKinds.Newest(entries, ClipKind.Link);
        Assert.Equal("https://yeni.example.com", found?.Value);
        Assert.Null(ClipKinds.Newest(entries, ClipKind.Email));
        Assert.Equal("düz metin", ClipKinds.Newest(entries, ClipKind.Text)?.Value);
    }

    [Theory]
    [InlineData("P@ssw0rd!2024", true)]
    [InlineData("şifre: deneme123", true)]
    [InlineData("4111 1111 1111 1111", true)]
    [InlineData("https://example.com/reset?token=abcdef123456", true)]
    [InlineData("https://example.com/login?code=9f8e7d6c5b", true)]
    [InlineData("eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxMjM0NTY3ODkwIn0.dozjgNryP4J3jVmNHl0w5N_XgL0n3I9PlFUP0THsR8U", true)]
    [InlineData("482913", true)]
    [InlineData("-----BEGIN PRIVATE KEY-----\nabc", true)]
    [InlineData("https://example.com/ders?hafta=12", false)]
    [InlineData("Toplantı cuma 14.00'te.", false)]
    [InlineData("ornek.kisi@example.com", false)]
    [InlineData("1.250,50 TL", false)]
    public void SkipsSecrets(string text, bool sensitive) => Assert.Equal(sensitive, ClipKinds.Sensitive(text));

    [Fact]
    public void TellsWhen()
    {
        var now = new DateTime(2026, 12, 2, 15, 0, 0);
        Assert.Equal("az önce", ClipKinds.Ago(now.AddSeconds(-10), now));
        Assert.Equal("5 dk önce", ClipKinds.Ago(now.AddMinutes(-5), now));
        Assert.Equal("09:30", ClipKinds.Ago(new DateTime(2026, 12, 2, 9, 30, 0), now));
        Assert.Equal("dün 21:10", ClipKinds.Ago(new DateTime(2026, 12, 1, 21, 10, 0), now));
    }

    [Fact]
    public void SearchIgnoresCase()
    {
        var entry = new ClipEntry("İstanbul toplantısı", DateTime.Now);
        Assert.True(ClipKinds.Matches(entry, "istanbul"));
        Assert.True(ClipKinds.Matches(new ClipEntry("https://example.com", DateTime.Now), "bağlantı"));
        Assert.False(ClipKinds.Matches(entry, "ankara"));
        Assert.True(ClipKinds.Matches(entry, ""));
    }

    [Theory]
    [InlineData("az önce kopyaladığım linki yapıştır", "yapistir", "link")]
    [InlineData("kopyaladığım linki aç", "ac", "link")]
    [InlineData("en son kopyaladığım bağlantıyı not al", "not", "link")]
    [InlineData("kopyaladığım e-postayı yapıştır", "yapistir", "eposta")]
    [InlineData("kopyaladığım telefon numarasını kaydet", "not", "telefon")]
    [InlineData("kopyaladığım metni oku", "oku", "metin")]
    [InlineData("pano geçmişini aç", "goster", "")]
    [InlineData("pano geçmişini temizle", "temizle", "")]
    [InlineData("kopyaladıklarım", "listele", "")]
    // Tür söylenmeden: pano geçmişindeki en yeni kayıt ("Panoya kopyaladığımı" diye bir not yazılmaz).
    [InlineData("Panoya kopyaladığımı not al.", "not", "")]
    [InlineData("panoya kopyaladığım şeyi not olarak sakla", "not", "")]
    [InlineData("panodakini oku", "oku", "")]
    [InlineData("az önce kopyaladığımı yapıştır", "yapistir", "")]
    public void RecognisesClipboardCommands(string sentence, string action, string kind)
    {
        var command = QuickIntents.Match(sentence);
        Assert.Equal("pano_gecmisi", command?.Tool);
        Assert.Equal(action, command!.Arguments["islem"]);
        Assert.Equal(kind, command.Arguments.GetValueOrDefault("tur") ?? "");
    }

    [Fact]
    public void HistoryKeepsNewestFirstWithTimes()
    {
        using var history = new ClipboardHistory();
        var changes = 0;
        history.Changed += (_, _) => changes++;
        var at = new DateTime(2026, 12, 2, 10, 0, 0);
        history.Add("bir", at);
        history.Add("iki", at.AddMinutes(1));
        history.Add("bir", at.AddMinutes(2));
        Assert.Equal(["bir", "iki"], history.Items);
        Assert.Equal(at.AddMinutes(2), history.Entries[0].At);
        Assert.True(history.Remove("iki"));
        Assert.False(history.Remove("yok"));
        Assert.Equal(1, history.Clear());
        Assert.Empty(history.Entries);
        Assert.Equal(5, changes);
        for (var index = 0; index < 40; index++)
        {
            history.Add($"kayıt {index}", at);
        }

        Assert.Equal(30, history.Entries.Count);
        Assert.Equal("kayıt 39", history.Items[0]);
    }
}
