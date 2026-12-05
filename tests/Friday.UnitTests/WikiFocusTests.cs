using Friday.Core;

namespace Friday.UnitTests;

/// <summary>Vikipedi maddesinde sorulan ayrıntıyı bulma (bkz. WikiFocus) ve Friday'in kendi altyapısını bilmesi.</summary>
public sealed class WikiFocusTests
{
    private const string Mountain = """
        Ağrı Dağı, Türkiye'nin en yüksek dağıdır. Ağrı Dağı iki zirveden oluşur.

        == Dağcılık tarihi ==

        Ağrı Dağı için Marco Polo “hiçbir zaman çıkılamayacak bir dağ” demişse de kayıtlara göre dağa ilk tırmanış 9 Ekim 1829'da Prof. Friedrich Parrot tarafından gerçekleştirilmiştir. 19. yüzyılda bölge Rus hâkimiyetindeydi. Ağrı'ya tırmanış 1990 yılında yasaklandı.
        """;

    [Fact]
    public void ShortensTopicUntilTheArticleAndKeepsTheRestAsDetail()
    {
        var candidates = WikiFocus.Candidates("Ağrı Dağı zirvesine çıkan ilk kişi").ToList();
        Assert.Equal(("Ağrı Dağı zirvesine çıkan ilk kişi", ""), candidates[0]);
        Assert.Contains(("Ağrı Dağı", "zirvesine çıkan ilk kişi"), candidates);
    }

    [Fact]
    public void FindsTheFirstAscentDeepInTheArticle()
    {
        var section = WikiFocus.Relevant(Mountain, "zirvesine ilk kim çıktı", sentences: 1);
        Assert.Contains("Friedrich Parrot", section);
        Assert.Contains("1829", section);
    }

    [Fact]
    public void ReturnsNothingWithoutADetail() => Assert.Equal("", WikiFocus.Relevant(Mountain, "kim ne zaman"));

    [Fact]
    public void CatchesACapitalizedToolCallWrittenAsText()
    {
        var names = new HashSet<string> { "kelime_cevir", "not" };
        const string text = "Kelime_cevir(islem=\"ekle\", kelime=\"serendipity\")";
        Assert.True(TextToolCall.Starts(text, names));
        Assert.True(TextToolCall.MaybeStarts("Kelime_ce"));
        Assert.False(TextToolCall.MaybeStarts("Serendipity"));
        var call = TextToolCall.Parse(text, names);
        Assert.Equal("kelime_cevir", call?.Name);
        Assert.Equal("serendipity", call?.Arguments["kelime"]);
    }

    [Fact]
    public void KnowsItsOwnModels()
    {
        var stack = SystemPrompt.Stack(new FridaySettings { OllamaModel = FridaySettings.SmartTextModel, SmartModel = "gemma4:12b", SpeechEngine = "xtts" });
        Assert.Contains("Whisper Large v3 Turbo", stack);
        Assert.Contains("Google Gemma 4 12B", stack);
        Assert.Contains("Google Gemma 4 E4B", stack);
        Assert.Contains("XTTS v2", stack);
        Assert.Equal("Alibaba Qwen 3 14B", SystemPrompt.ModelLabel("qwen3:14b"));
        Assert.Equal("friday-smart", SystemPrompt.ModelLabel("friday-smart:latest"));
    }

    [Theory]
    [InlineData("Hangi yapay zekâ modellerini kullanıyorsun?", true)]
    [InlineData("Sen kimsin, neler yapabilirsin?", true)]
    [InlineData("Seni kim yaptı?", true)]
    [InlineData("ekmek bitmiş, bir de deterjan lazım", false)]
    [InlineData("Kara delik nedir?", false)]
    public void AddsItsStackOnlyWhenAskedAboutItself(string question, bool expected) =>
        Assert.Equal(expected, SystemPrompt.SelfContext(question, new FridaySettings()).Contains("Whisper", StringComparison.Ordinal));
}
