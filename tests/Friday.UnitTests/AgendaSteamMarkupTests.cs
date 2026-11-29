using Friday.Core;

namespace Friday.UnitTests;

/// <summary>Kullanıcının gerçek cümleleri: haftalık program, Steam güncellemeleri, hatırlatma onayının dili, sohbetteki markdown.</summary>
public class AgendaSteamMarkupTests
{
    [Fact]
    public void WeeklyScheduleBecomesAgendaItems()
    {
        var command = QuickIntents.Match("Salı günü 10.25'e okul yaz, Çarşamba 10.22'ye deneme yaz, Perşembe 17.45'e okul yaz, Cuma 15.15'e ödev yaz, Cumartesi'ye deneme yaz.");
        Assert.NotNull(command);
        Assert.Equal("ajanda_toplu", command.Tool);
        var items = command.Arguments["ogeler"].Split(QuickIntents.AgendaSeparator);
        Assert.Equal(
            ["salı saat 10:25'te okul", "çarşamba saat 10:22'de deneme", "perşembe saat 17:45'te okul", "cuma saat 15:15'te ödev", "cumartesi deneme"],
            items);
    }

    [Theory]
    [InlineData("salı okul, çarşamba deneme yaz", 2)]
    [InlineData("yarın 9'da dişçi ve cuma 14:30'da toplantı ekle", 2)]
    [InlineData("pazartesi sabahı 8'de spor yaz", 1)]
    [InlineData("cumartesi'ye deneme yaz", 1)]
    public void AgendaVariants(string sentence, int count)
    {
        var entries = QuickIntents.AgendaEntries(sentence);
        Assert.NotNull(entries);
        Assert.Equal(count, entries.Count);
    }

    [Theory]
    [InlineData("yarın için bir mail yaz")]
    [InlineData("bugün öğlen 150 lira yemek ekle")]
    [InlineData("salı okul")]
    [InlineData("yarın hava nasıl")]
    [InlineData("salı 25'te okul yaz")]
    public void NotAgenda(string sentence) => Assert.Null(QuickIntents.AgendaEntries(sentence));

    [Theory]
    [InlineData("steamde güncellemem gereken oyunlarımı söyle", "guncelleme")]
    [InlineData("hangi oyunların güncellemesi var", "guncelleme")]
    [InlineData("en çok yer kaplayan oyunlarım hangileri", "buyuk")]
    [InlineData("en son hangi oyunu oynadım", "son")]
    [InlineData("uzun süredir oynamadığım oyunlar", "oynanmayan")]
    [InlineData("steamde hangi oyunlar yüklü", "yuklu")]
    [InlineData("kaç oyunum var", "yuklu")]
    public void SteamQuestions(string sentence, string action)
    {
        var command = QuickIntents.Match(sentence);
        Assert.NotNull(command);
        Assert.Equal("steam", command.Tool);
        Assert.Equal(action, command.Arguments["islem"]);
    }

    [Theory]
    [InlineData("bu düzeni oyun olarak kaydet")]
    [InlineData("bana bir oyun öner")]
    public void NotSteam(string sentence) => Assert.NotEqual("steam", QuickIntents.Match(sentence)?.Tool);

    private const string Manifest = """
        "AppState"
        {
        	"appid"		"570"
        	"name"		"Ornek Oyun"
        	"StateFlags"		"6"
        	"LastPlayed"		"1700000000"
        	"SizeOnDisk"		"42000000000"
        	"BytesToDownload"		"1500000000"
        	"BytesDownloaded"		"0"
        	"InstalledDepots"
        	{
        		"571"
        		{
        			"size"		"1"
        		}
        	}
        }
        """;

    [Fact]
    public void ReadsManifest()
    {
        var game = SteamLibrary.ParseManifest(Manifest);
        Assert.NotNull(game);
        Assert.Equal("Ornek Oyun", game.Name);
        Assert.Equal(42_000_000_000, game.SizeOnDisk);
        Assert.True(game.NeedsUpdate);
        Assert.Equal(1_500_000_000, game.PendingBytes);
    }

    [Fact]
    public void SkipsSteamTools() =>
        Assert.Null(SteamLibrary.ParseManifest("\"appid\" \"228980\"\n\"name\" \"Steamworks Common Redistributables\""));

    [Fact]
    public void ReadsLibraryPaths() =>
        Assert.Equal([@"C:\Program Files (x86)\Steam", @"D:\SteamLibrary"],
            SteamLibrary.LibraryPaths("\"0\"\n{\n\"path\"\t\t\"C:\\\\Program Files (x86)\\\\Steam\"\n}\n\"1\"\n{\n\"path\"\t\t\"D:\\\\SteamLibrary\"\n}"));

    [Fact]
    public void NamesGamesWaitingForUpdate()
    {
        var now = new DateTime(2026, 11, 29, 20, 0, 0);
        SteamGame Game(string name, long flags, long size, int daysAgo) => new("1" + name, name, flags, size, now.AddDays(-daysAgo), 0, 0);
        var games = new[] { Game("Alfa", 6, 10_000_000_000, 3), Game("Beta", 4, 50_000_000_000, 200), Game("Gama", 6, 2_000_000_000, 1) };

        var updates = SteamLibrary.Answer("guncelleme", games, now);
        Assert.StartsWith("2 oyun güncelleme bekliyor: Alfa, Gama.", updates, StringComparison.Ordinal);
        Assert.Contains("Beta", SteamLibrary.Answer("oynanmayan", games, now), StringComparison.Ordinal);
        Assert.DoesNotContain("Alfa", SteamLibrary.Answer("oynanmayan", games, now), StringComparison.Ordinal);
        Assert.StartsWith("En son Gama oynadın, dün.", SteamLibrary.Answer("son", games, now), StringComparison.Ordinal);
        Assert.Contains("En büyükleri: Beta", SteamLibrary.Answer("buyuk", games, now), StringComparison.Ordinal);
        Assert.Equal("Steam'de güncelleme bekleyen oyun yok; yüklü 1 oyunun hepsi güncel.", SteamLibrary.Answer("guncelleme", [games[1]], now));
    }

    [Theory]
    [InlineData("yarın 15:00'te", "Süt almaya gitmek", "Tamam, yarın 15:00'te süt almaya gitmeni hatırlatırım.")]
    [InlineData("yarın 09:00'da", "dişçiyi aramanı", "Tamam, yarın 09:00'da dişçiyi aramanı hatırlatırım.")]
    [InlineData("salı 10:25'te", "okul", "Tamam, salı 10:25'te hatırlatırım: okul.")]
    [InlineData("bugün 20:00'de", "Ela'yı ara", "Tamam, bugün 20:00'de hatırlatırım: Ela'yı ara.")]
    [InlineData("bugün 20:00'de", "", "Tamam, bugün 20:00'de haber veririm.")]
    public void ReminderConfirmationReadsNaturally(string when, string subject, string expected) =>
        Assert.Equal(expected, TurkishGrammar.RemindSentence(when, subject));

    [Fact]
    public void MarkdownShowsAsFormattedText()
    {
        var spans = ChatMarkup.Parse("Şunlar:\n*   **Planlama:** \"Yarın için ekle.\"\n# Başlık");
        Assert.Equal("Şunlar:\n• ", spans[0].Text);
        Assert.False(spans[0].Bold);
        Assert.Equal("Planlama:", spans[1].Text);
        Assert.True(spans[1].Bold);
        Assert.Equal(" \"Yarın için ekle.\"\n", spans[2].Text);
        Assert.Equal(new ChatSpan("Başlık", true), spans[3]);
        Assert.DoesNotContain(spans, span => span.Text.Contains('*', StringComparison.Ordinal));
    }

    [Fact]
    public void PlainTextStaysAsIs() =>
        Assert.Equal([new ChatSpan("Sıcaklık -5 derece, 3 * 4 = 12.", false)], ChatMarkup.Parse("Sıcaklık -5 derece, 3 * 4 = 12."));
}
