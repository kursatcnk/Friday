using Friday.Core;

namespace Friday.UnitTests;

/// <summary>Beyin sayfasının tur izi: adımlar, ilk söz, dışarı çıkan veri ve tur dışı satırların yok sayılması.</summary>
public class TurnTraceTests
{
    [Fact]
    public void CollectsTheTurn()
    {
        var tracer = new TurnTracer();
        tracer.AddLog("Önceki turdan kalan satır");
        tracer.Start("yarın hava nasıl");
        tracer.Add("Karar", "Hızlı kalıp yok; dil modeline gidiyor");
        tracer.AddLog("Model 4 sn hiçbir şey söylemedi (gizli düşünme); akış kesildi");
        tracer.AddLog("Gecikme: ilk cümle 0.40 sn (yazıya dökme -1 ms)");
        tracer.Outbound("Hava durumu: İzmir");
        var trace = tracer.Finish("Dil modeli");
        Assert.NotNull(trace);
        Assert.Equal(["Karar", "Yineleme"], trace.Steps.Select(step => step.Kind));
        Assert.Single(trace.Outbound);
        Assert.True(trace.FirstMilliseconds <= trace.TotalMilliseconds);
        Assert.Null(tracer.Finish("Dil modeli"));
    }

    [Theory]
    [InlineData("İstenmeyen silme engellendi: zamanlayici", "Koruma")]
    [InlineData("Birleşik komut: liste + harcama", "Birleşik")]
    [InlineData("Ajan modu: çok adımlı istek", "Ajan")]
    public void KindsFromLogLines(string line, string kind) => Assert.Equal(kind, TurnTracer.KindOf(line));
}
