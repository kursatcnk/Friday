using Friday.Core;
using Friday.Infrastructure;

namespace Friday.UnitTests;

/// <summary>
/// Dosya zaman makinesi: sürüm adları, seyreltme, "dünkü hali" gibi sözlerin çözülmesi, sesli komutlar ve deponun kendisi.
/// Testler yalnızca kendi geçici klasörlerinde çalışır; izleyici (FileSystemWatcher) açılmaz, gerçek klasörlere dokunulmaz.
/// </summary>
public sealed class FileHistoryTests : IDisposable
{
    private static readonly DateTime Now = new(2026, 12, 3, 15, 0, 0); // Perşembe

    private readonly TempDirectory _temp = new();

    [Fact]
    public void VersionNameRoundTrips()
    {
        var at = new DateTime(2026, 12, 3, 14, 5, 12);
        var name = FileHistory.VersionName("Bitirme raporu.v2.docx", at);
        Assert.Equal("Bitirme raporu.v2 [2026-12-03 14.05.12].docx", name);
        Assert.Equal(("Bitirme raporu.v2.docx", at), FileHistory.ParseVersion(name));
        Assert.Equal(("Makefile", at), FileHistory.ParseVersion(FileHistory.VersionName("Makefile", at)));
        Assert.Null(FileHistory.ParseVersion("rapor.docx"));
        Assert.Null(FileHistory.ParseVersion("rapor [dün].docx"));
    }

    [Theory]
    [InlineData(@"E:\Belgeler\rapor.docx", 1000, true)]
    [InlineData(@"E:\Belgeler\~$rapor.docx", 160, false)]
    [InlineData(@"E:\Belgeler\indirme.crdownload", 1000, false)]
    [InlineData(@"E:\Belgeler\proje\node_modules\a.js", 1000, false)]
    [InlineData(@"E:\Belgeler\proje\.git\index", 1000, false)]
    [InlineData(@"E:\Belgeler\proje\bin\Debug\app.dll", 1000, false)]
    [InlineData(@"E:\Belgeler\bos.txt", 0, false)]
    [InlineData(@"E:\Belgeler\film.mkv", 1000, false)]
    [InlineData(@"E:\Belgeler\dev.psd", 300L << 20, false)]
    public void DecidesWhatToKeep(string path, long size, bool keep) => Assert.Equal(keep, FileHistory.ShouldKeep(path, size));

    [Theory]
    [InlineData("dünkü", "2026-12-03 00:00")]
    [InlineData("dün akşamki", "2026-12-03 00:00")]
    [InlineData("dün sabahki", "2026-12-02 12:00")]
    [InlineData("bu sabahki", "2026-12-03 12:00")]
    [InlineData("2 saat önceki", "2026-12-03 13:00")]
    [InlineData("yarım saat önceki", "2026-12-03 14:30")]
    [InlineData("iki gün önceki", "2026-12-02 00:00")]
    [InlineData("geçen haftaki", "2026-11-27 00:00")]
    [InlineData("evvelsi günkü", "2026-12-02 00:00")]
    [InlineData("pazartesiki", "2026-12-01 00:00")]
    [InlineData("perşembeki", "2026-11-27 00:00")]
    public void ResolvesSpokenTime(string phrase, string expected) =>
        Assert.Equal(DateTime.ParseExact(expected, "yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture), FileHistory.Cutoff(phrase, Now));

    [Theory]
    [InlineData("önceki")]
    [InlineData("eski")]
    [InlineData("")]
    public void TimelessPhraseMeansPreviousVersion(string phrase) => Assert.Null(FileHistory.Cutoff(phrase, Now));

    [Fact]
    public void PicksVersionBeforeCutoffOrThePreviousOne()
    {
        List<FileVersion> versions =
        [
            new("a", "rapor.docx", Now.AddMinutes(-5), 1),
            new("b", "rapor.docx", Now.AddHours(-3), 1),
            new("c", "rapor.docx", Now.AddDays(-1).Date.AddHours(18), 1),
            new("d", "rapor.docx", Now.AddDays(-3), 1),
        ];
        Assert.Equal("c", FileHistory.Pick(versions, Now.Date, Now.AddMinutes(-5))!.Path);
        Assert.Equal("d", FileHistory.Pick(versions, Now.Date.AddDays(-1), Now)!.Path);
        Assert.Null(FileHistory.Pick(versions, Now.AddDays(-10), Now));
        // Zamansız "önceki hali": en yeni sürüm şimdiki dosyanın aynısıysa ondan önceki.
        Assert.Equal("b", FileHistory.Pick(versions, null, Now.AddMinutes(-5))!.Path);
        Assert.Equal("a", FileHistory.Pick(versions, null, Now)!.Path);
    }

    [Fact]
    public void ThinsOldVersions()
    {
        var versions = new List<FileVersion>();
        for (var minutes = 0; minutes < 60 * 24 * 40; minutes += 3)
        {
            versions.Add(new FileVersion(minutes.ToString(System.Globalization.CultureInfo.InvariantCulture), "a.txt", Now.AddMinutes(-minutes), 1));
        }

        versions.Add(new FileVersion("cok-eski", "a.txt", Now.AddDays(-200), 1));
        var removed = FileHistory.Thin(versions, Now).Select(version => version.Path).ToHashSet();
        var kept = versions.Where(version => !removed.Contains(version.Path)).ToList();
        Assert.Contains(kept, version => version.Path == "0");
        Assert.DoesNotContain(kept, version => version.Path == "cok-eski");
        Assert.InRange(kept.Count(version => Now - version.At < TimeSpan.FromDays(1)), 140, 146);
        Assert.InRange(kept.Count(version => Now - version.At >= TimeSpan.FromDays(1) && Now - version.At < TimeSpan.FromDays(7)), 140, 146);
        Assert.InRange(kept.Count(version => Now - version.At >= TimeSpan.FromDays(7) && Now - version.At < TimeSpan.FromDays(30)), 22, 24);
        Assert.InRange(kept.Count(version => Now - version.At >= TimeSpan.FromDays(30)), 1, 3);
        Assert.Single(FileHistory.Thin([new FileVersion("x", "a", Now.AddDays(-400), 1), new FileVersion("y", "a", Now.AddDays(-500), 1)], Now));
    }

    [Theory]
    [InlineData("raporun", "rapor")]
    [InlineData("ödevin", "ödev")]
    [InlineData("sunumun", "sunum")]
    [InlineData("tezin", "tez")]
    [InlineData("bütçenin", "bütçe")]
    [InlineData("proje.docx'in", "proje.docx")]
    [InlineData("notlar", "notlar")]
    public void StripsGenitive(string word, string stem) => Assert.Equal(stem, FileHistory.StripGenitive(word));

    [Fact]
    public void NamesRestoredCopy() =>
        Assert.Equal("rapor (2 Aralık 18.40 hali).docx", FileHistory.RestoredName("rapor.docx", new DateTime(2026, 12, 2, 18, 40, 0)));

    [Theory]
    [InlineData("raporun dünkü halini getir", "getir", "raporun", "dünkü")]
    [InlineData("bitirme raporunun bu sabahki halini geri getir", "getir", "bitirme raporunun", "bu sabahki")]
    [InlineData("bunun önceki halini geri yükle", "getir", "bunun", "önceki")]
    [InlineData("ödevin 2 saat önceki sürümünü aç", "getir", "ödevin", "2 saat önceki")]
    [InlineData("sunumun geçen haftaki versiyonunu bul", "getir", "sunumun", "geçen haftaki")]
    [InlineData("tezin eski halini getir", "getir", "tezin", "eski")]
    [InlineData("raporun sürümlerini listele", "listele", "raporun", "")]
    [InlineData("dosya geçmişi durumu", "durum", "", "")]
    [InlineData("zaman makinesi açık mı", "durum", "", "")]
    public void RecognisesCommands(string sentence, string action, string file, string when)
    {
        var command = QuickIntents.Match(sentence);
        Assert.Equal("dosya_gecmisi", command?.Tool);
        Assert.Equal(action, command!.Arguments["islem"]);
        Assert.Equal(file, command.Arguments.GetValueOrDefault("dosya") ?? "");
        Assert.Equal(when, command.Arguments.GetValueOrDefault("zaman") ?? "");
    }

    [Theory]
    [InlineData("benim eski halimi hatırlıyor musun")]
    [InlineData("eski halimize dönelim")]
    [InlineData("hava dünkü gibi mi")]
    public void LeavesOtherSentencesAlone(string sentence) => Assert.NotEqual("dosya_gecmisi", QuickIntents.Match(sentence)?.Tool);

    [Fact]
    public void KeepsOnlyChangedContentAndRestoresBesideOriginal()
    {
        var source = Directory.CreateDirectory(Path.Combine(_temp.Path, "Belgeler")).FullName;
        var machine = new FileTimeMachine(Path.Combine(_temp.Path, "file-history"));
        var file = Path.Combine(source, "rapor.txt");

        File.WriteAllText(file, "ilk taslak");
        Assert.NotNull(machine.Keep(file, Now.AddDays(-1).Date.AddHours(18)));
        Assert.Null(machine.Keep(file, Now.AddHours(-2))); // içerik aynı
        File.WriteAllText(file, "ikinci taslak");
        Assert.NotNull(machine.Keep(file, Now.AddHours(-1)));
        File.WriteAllText(Path.Combine(source, "~$rapor.txt"), "kilit");
        Assert.Null(machine.Keep(Path.Combine(source, "~$rapor.txt"), Now));

        var versions = machine.Versions(file);
        Assert.Equal(2, versions.Count);
        Assert.StartsWith(Path.Combine(_temp.Path, "file-history", source[..1].ToUpperInvariant()), versions[0].Path, StringComparison.OrdinalIgnoreCase);
        Assert.Equal([file], machine.Find("rapor"));
        Assert.Equal([file], machine.Find("RAPOR.txt"));
        Assert.Empty(machine.Find("fatura"));

        var restored = machine.Restore(versions[1]);
        Assert.Equal(source, Path.GetDirectoryName(restored));
        Assert.Equal("ilk taslak", File.ReadAllText(restored));
        Assert.Equal("ikinci taslak", File.ReadAllText(file));
        var again = machine.Restore(versions[1]);
        Assert.NotEqual(restored, again);
        Assert.Equal((1, 2, versions.Sum(version => version.Size)), machine.Totals());
    }

    [Fact]
    public void PruneKeepsNewestVersionOfEachFile()
    {
        var source = Directory.CreateDirectory(Path.Combine(_temp.Path, "Masaustu")).FullName;
        var machine = new FileTimeMachine(Path.Combine(_temp.Path, "file-history"));
        var file = Path.Combine(source, "not.txt");
        for (var day = 5; day >= 1; day--)
        {
            File.WriteAllText(file, new string('x', 100 * day));
            machine.Keep(file, Now.AddDays(-day));
        }

        machine.Prune(limit: 150);
        var left = machine.Versions(file);
        Assert.Single(left);
        Assert.Equal(Now.AddDays(-1), left[0].At);
    }

    [Fact]
    public async Task RestoresYesterdaysVersionByVoice()
    {
        var source = Directory.CreateDirectory(Path.Combine(_temp.Path, "Odev")).FullName;
        var machine = new FileTimeMachine(Path.Combine(_temp.Path, "file-history"));
        var file = Path.Combine(source, "rapor.txt");
        var today = DateTime.Now;
        File.WriteAllText(file, "dünkü metin");
        machine.Keep(file, today.Date.AddDays(-1).AddHours(18));
        File.WriteAllText(file, "bugünkü metin");
        // Gece yarısından sonraki ilk dakikada "bir dakika önce" düne düşüyordu; bugünün sürümü bugünde kalır.
        machine.Keep(file, today.AddMinutes(-1) < today.Date ? today.Date : today.AddMinutes(-1));

        using var http = new HttpClient();
        var paths = new FridayPaths(_temp.Path);
        using var tools = new AssistantTools(http, new OllamaChatClient(http, new OllamaServer(paths, http)),
            new MemoryStore(Path.Combine(_temp.Path, "memory.json")), new PrivacyLedger(_temp.Path), new ChatStore(Path.Combine(_temp.Path, "chats")),
            new ReminderStore(Path.Combine(_temp.Path, "reminders.json")), new NoteStore(Path.Combine(_temp.Path, "notes.md")))
        {
            TimeMachine = machine,
            Settings = new FridaySettings { FileHistory = true }
        };

        var reply = await tools.RunQuickAsync(QuickIntents.Match("raporun dünkü halini getir")!, CancellationToken.None);
        Assert.Contains("asıl dosyaya dokunmadım", reply!.Text, StringComparison.Ordinal);
        var restored = Directory.GetFiles(source, "rapor (*hali).txt");
        Assert.Single(restored);
        Assert.Equal("dünkü metin", File.ReadAllText(restored[0]));
        Assert.Equal("bugünkü metin", File.ReadAllText(file));

        var missing = await tools.RunQuickAsync(QuickIntents.Match("faturanın dünkü halini getir")!, CancellationToken.None);
        Assert.Contains("sakladığım bir dosya yok", missing!.Text, StringComparison.Ordinal);

        tools.Settings = new FridaySettings { FileHistory = false };
        var off = await tools.RunQuickAsync(QuickIntents.Match("raporun dünkü halini getir")!, CancellationToken.None);
        Assert.Contains("kapalı", off!.Text, StringComparison.Ordinal);
    }

    public void Dispose() => _temp.Dispose();
}
