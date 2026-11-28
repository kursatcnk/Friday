using Friday.Core;

namespace Friday.UnitTests;

/// <summary>
/// Gerçek cümlelerle denenip yanlış yere giden istekler: zamanlayıcı iptali, not silme, sesle ajandaya ekleme ve
/// "şu açık pdf'i özetle".
/// </summary>
public class EverydayFixesTests
{
    [Theory]
    [InlineData("zamanlayıcıyı iptal et")]
    [InlineData("Zamanlayıcıyı durdur")]
    [InlineData("geri sayımı iptal et")]
    [InlineData("bütün zamanlayıcıları kapat")]
    public void CancelsTimers(string sentence)
    {
        var command = QuickIntents.Match(sentence);
        Assert.Equal("zamanlayici", command?.Tool);
        Assert.Equal("iptal", command!.Arguments["islem"]);
    }

    [Fact]
    public void StoppingTheStopwatchIsNotATimerCancel() =>
        Assert.Equal("kronometre", QuickIntents.Match("kronometreyi durdur")?.Tool);

    [Theory]
    [InlineData("son notumu sil", "")]
    [InlineData("en son notu sil", "")]
    [InlineData("süt notunu sil", "süt")]
    public void DeletesNotes(string sentence, string match)
    {
        var command = QuickIntents.Match(sentence);
        Assert.Equal("not", command?.Tool);
        Assert.Equal("sil", command!.Arguments["islem"]);
        Assert.Equal(match, command.Arguments.GetValueOrDefault("metin", ""));
    }

    [Theory]
    [InlineData("ajandama cuma 3'te dişçi ekle", "cuma 3'te dişçi")]
    [InlineData("Ajandaya yarın sunum yaz", "yarın sunum")]
    [InlineData("pazartesi 10'da toplantı takvimime ekle", "pazartesi 10'da toplantı")]
    public void AddsToTheAgendaByVoice(string sentence, string item)
    {
        var command = QuickIntents.Match(sentence);
        Assert.Equal("ajanda_ekle", command?.Tool);
        Assert.Equal(item, command!.Arguments["metin"], ignoreCase: true);
    }

    [Theory]
    [InlineData("şu açık pdf'i özetle")]
    [InlineData("açık belgeyi özetle")]
    public void OpenDocumentsAreSummarizedFromTheDocument(string sentence) =>
        Assert.Equal("onumdeki", QuickIntents.Match(sentence)?.Tool);

    [Fact]
    public void RemovesTheLastOrMatchingNote()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "friday-notes-" + Guid.NewGuid().ToString("N"));
        try
        {
            var notes = new NoteStore(Path.Combine(folder, "notes.md"));
            var now = new DateTime(2026, 11, 28, 20, 0, 0);
            notes.Add("Süt ve ekmek al", now);
            notes.Add("Sunumu sadeleştir", now.AddMinutes(5));
            notes.Add("Annemi ara", now.AddMinutes(10));

            Assert.Equal("Süt ve ekmek al", notes.RemoveLast("süt")?.Text);
            Assert.Equal("Annemi ara", notes.RemoveLast()?.Text);
            Assert.Null(notes.RemoveLast("yok böyle"));
            Assert.Equal(["Sunumu sadeleştir"], notes.All.Select(note => note.Text));
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, true);
            }
        }
    }
}
