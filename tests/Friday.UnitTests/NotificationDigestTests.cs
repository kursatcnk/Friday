using Friday.Core;

namespace Friday.UnitTests;

/// <summary>"Ben yokken ne geldi": bildirim özeti uygulamaya göre; içerik sesli okunmaz.</summary>
public class NotificationDigestTests
{
    private static readonly DateTime At = new(2026, 12, 2, 14, 0, 0);

    [Fact]
    public void GroupsByApp()
    {
        var said = NotificationDigest.Summarize([
            new("WhatsApp", "Ayşe", "Akşam geliyor musun?", At),
            new("WhatsApp", "Mert", "Sunum dosyasını attım", At),
            new("Outlook", "Proje toplantısı", "Yarın 10:00", At)
        ], away: true);
        Assert.Equal("Sen yokken 3 bildirim geldi: WhatsApp'tan 2 (Ayşe, Mert), Outlook'tan 1 (Proje toplantısı).", said);
        Assert.DoesNotContain("Akşam geliyor", said, StringComparison.Ordinal);
    }

    [Fact]
    public void Nothing() => Assert.Equal("Son 3 saatte yeni bir bildirim gelmedi.", NotificationDigest.Summarize([], away: false));

    [Theory]
    [InlineData("Teams", "'ten")]
    [InlineData("Discord", "'dan")]
    public void Ablative(string app, string suffix) => Assert.Equal(suffix, NotificationDigest.Ablative(app));

    [Theory]
    [InlineData("ben yokken ne geldi")]
    [InlineData("bildirimlerimi özetle")]
    [InlineData("kaçırdığım bildirimler neler")]
    public void QuickPath(string sentence) => Assert.Equal("bildirimler", QuickIntents.Match(sentence)?.Tool);

    [Fact]
    public void MissedAnnouncementsStayAsBefore() => Assert.NotEqual("bildirimler", QuickIntents.Match("ben ortalıkta yokken neler söyledin")?.Tool);
}

/// <summary>Odak bitince söylenen özetin başı.</summary>
public class FocusNotificationTests
{
    [Fact]
    public void FocusWording() =>
        Assert.StartsWith("Odaktayken 1 bildirim geldi: Teams'ten 1", NotificationDigest.Summarize([new("Teams", "Ders", "", DateTime.Now)], "Odaktayken"), StringComparison.Ordinal);
}
