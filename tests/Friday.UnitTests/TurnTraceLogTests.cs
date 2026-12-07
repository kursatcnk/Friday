using Friday.Core;

namespace Friday.UnitTests;

/// <summary>Beyin sayfasının son istekleri diskte durur: yeniden açılışta aynen gelir, en çok 30 tane, silinebilir.</summary>
public sealed class TurnTraceLogTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    private string File => Path.Combine(_temp.Path, "brain-turns.json");

    private static TurnTrace Trace(int minute, string question) => new(
        new DateTime(2026, 12, 7, 21, minute, 0), question, "Hızlı yol",
        [new TraceStep(12.5, "Karar", "hızlı yol: yapilacak"), new TraceStep(40, "Araç", "yapilacak islem=listele")],
        30, 41.2, ["Hava durumu servisi"]);

    [Fact]
    public void ComesBackAfterARestart()
    {
        new TurnTraceLog(File).Add(Trace(1, "Ödevlerim neler?"));

        var restored = Assert.Single(new TurnTraceLog(File).Recent);
        Assert.Equal("Ödevlerim neler?", restored.Question);
        Assert.Equal(new DateTime(2026, 12, 7, 21, 1, 0), restored.At);
        Assert.Equal("Hızlı yol", restored.Path);
        Assert.Equal(2, restored.Steps.Count);
        Assert.Equal("yapilacak islem=listele", restored.Steps[1].Text);
        Assert.Equal(41.2, restored.TotalMilliseconds);
        Assert.Equal(["Hava durumu servisi"], restored.Outbound);
    }

    [Fact]
    public void KeepsOnlyTheLatest()
    {
        var log = new TurnTraceLog(File);
        for (var minute = 0; minute < TurnTraceLog.Limit + 5; minute++)
        {
            log.Add(Trace(minute, $"soru {minute}"));
        }

        var recent = new TurnTraceLog(File).Recent;
        Assert.Equal(TurnTraceLog.Limit, recent.Count);
        Assert.Equal("soru 5", recent[0].Question);
        Assert.Equal($"soru {TurnTraceLog.Limit + 4}", recent[^1].Question);
    }

    [Fact]
    public void ClearingRemovesTheFile()
    {
        var log = new TurnTraceLog(File);
        log.Add(Trace(1, "Bu hafta neler var?"));
        log.Clear();

        Assert.Empty(log.Recent);
        Assert.False(System.IO.File.Exists(File));
        Assert.Empty(new TurnTraceLog(File).Recent);
    }

    [Fact]
    public void ABrokenFileStartsEmpty()
    {
        Directory.CreateDirectory(_temp.Path);
        System.IO.File.WriteAllText(File, "{bozuk");
        Assert.Empty(new TurnTraceLog(File).Recent);
    }
}
