using System.Text.Json.Nodes;
using Friday.Core;
using Friday.Infrastructure;

namespace Friday.UnitTests;

/// <summary>Friday'in kendi eğitilmiş niyet modeli (bkz. IntentModel, training/intent).</summary>
public sealed class IntentModelTests
{
    private static string Repo()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "Friday.slnx")))
            {
                return folder.FullName;
            }
        }

        throw new DirectoryNotFoundException("Depo kökü bulunamadı.");
    }

    private static IntentModel Model() => IntentModel.TryLoad(Path.Combine(AppContext.BaseDirectory, "Models", "intent.bin"))
                                          ?? throw new FileNotFoundException("Models/intent.bin çıktı klasörüne kopyalanmamış.");

    [Fact]
    public void MatchesThePythonModelExactly()
    {
        var model = Model();
        var golden = JsonNode.Parse(File.ReadAllText(Path.Combine(Repo(), "training", "intent", "golden.json")))!.AsArray();
        Assert.True(golden.Count >= 20);
        foreach (var row in golden)
        {
            var best = model.Predict(row!["text"]!.GetValue<string>())[0];
            Assert.Equal(row["label"]!.GetValue<string>(), best.Label);
            Assert.Equal(row["probability"]!.GetValue<double>(), best.Probability, 3);
        }
    }

    [Theory]
    [InlineData("makarnayı ocağa koydum on dakika sonra bana seslen", "zamanlayici")]
    [InlineData("bugün markette ne kadar para bıraktım acaba", "harcama")]
    [InlineData("yarın İzmir'e gidiyorum şemsiye alayım mı", "hava_durumu")]
    public void UnderstandsIndirectRequests(string text, string tool) =>
        Assert.Contains(tool, Model().Predict(text).Take(3).Select(pair => pair.Label));

    [Fact]
    public void FeaturesIgnoreCaseAndPunctuation()
    {
        Assert.Equal("ışık açık mı", IntentModel.Normalize("IŞIK, açık mı?!"));
        Assert.Equal(IntentModel.Features("Işığı aç", 1 << 15), IntentModel.Features("ışığı  AÇ.", 1 << 15));
    }

    [Fact]
    public void RouterAddsLearnedToolsButKeepsChatSmall()
    {
        Assert.Contains("zamanlayici", ToolRouter.Select("makarnayı ocağa koydum on dakika sonra bana seslen", false)!);
        Assert.DoesNotContain(ToolRouter.Predicted("Bana kısa bir fıkra anlatır mısın"), name => !ToolRouter.Core.Contains(name));
    }
}
