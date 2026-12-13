using Friday.Core;

namespace Friday.UnitTests;

/// <summary>
/// Yetenekler sayfası: kartta "Anında" yazan cümle gerçekten modele gitmeden, söylenen araçla cevaplanmalı; "Düşünerek"
/// yazan cümle hızlı yola takılmamalı. Sunumda tıklanan bir örneğin başka bir işi yapması en kötü sürpriz olurdu.
/// </summary>
public sealed class SkillCatalogTests
{
    /// <summary>Uygulama adı açılışta bilgisayardaki listeden çözüldüğü için hızlı yolda geçici sayılır, yine de modele gitmez.</summary>
    private static readonly HashSet<string> ResolvedLater = new(StringComparer.Ordinal) { "uygulama_ac" };

    private static readonly HashSet<string> NetworkTools = new(StringComparer.Ordinal) { "hava_durumu", "doviz", "baglanti", "haber" };

    public static TheoryData<string, string?> Examples()
    {
        var data = new TheoryData<string, string?>();
        foreach (var skill in SkillCatalog.Skills)
        {
            data.Add(skill.Example, skill.Tool);
        }

        return data;
    }

    public static TheoryData<string, string?> TourSentences()
    {
        var data = new TheoryData<string, string?>();
        foreach (var step in SkillCatalog.Tour)
        {
            data.Add(step.Say, step.Tool);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Examples))]
    public void ExamplesTakeTheAdvertisedPath(string example, string? tool) => AssertPath(example, tool);

    [Theory]
    [MemberData(nameof(TourSentences))]
    public void TourStepsTakeTheAdvertisedPath(string sentence, string? tool) => AssertPath(sentence, tool);

    [Fact]
    public void EverySkillBelongsToAListedCategory()
    {
        Assert.Equal(SkillCatalog.All, SkillCatalog.Categories[0]);
        foreach (var skill in SkillCatalog.Skills)
        {
            Assert.Contains(skill.Category, SkillCatalog.Categories.Skip(1));
        }

        foreach (var category in SkillCatalog.Categories.Skip(1))
        {
            Assert.NotEmpty(SkillCatalog.In(category));
        }

        Assert.Equal(SkillCatalog.Skills.Count, SkillCatalog.In(SkillCatalog.All).Count());
        Assert.Equal(SkillCatalog.Skills.Count, SkillCatalog.Categories.Skip(1).Sum(category => SkillCatalog.In(category).Count()));
    }

    [Fact]
    public void TitlesAndExamplesAreNotRepeated()
    {
        Assert.Equal(SkillCatalog.Skills.Count, SkillCatalog.Skills.Select(skill => skill.Title).Distinct().Count());
        Assert.Equal(SkillCatalog.Skills.Count, SkillCatalog.Skills.Select(skill => skill.Example).Distinct().Count());
        Assert.Equal(SkillCatalog.Tour.Count, SkillCatalog.Tour.Select(step => step.Say).Distinct().Count());
    }

    /// <summary>"İnternet" etiketi yalnızca gerçekten dışarı çıkan araçlarda; dışarı çıkan araç da etiketsiz kalmaz.</summary>
    [Fact]
    public void OnlineBadgeMatchesNetworkTools()
    {
        foreach (var skill in SkillCatalog.Skills)
        {
            Assert.Equal(skill.Tool is not null && NetworkTools.Contains(skill.Tool), skill.Online);
        }
    }

    /// <summary>Simgeler Segoe Fluent/MDL2 harflerinden tek bir harf olmalı (boş kutu ya da harf dizisi görünmesin).</summary>
    [Fact]
    public void GlyphsAreSingleIconCharacters()
    {
        foreach (var skill in SkillCatalog.Skills)
        {
            Assert.Single(skill.Glyph);
            Assert.InRange(skill.Glyph[0], '\uE000', '\uF8FF');
        }
    }

    /// <summary>Tur önce anında cevaplarla başlar, dil modeline giden adımlar sona doğru gelir; kapanışta kendini tanıtır.</summary>
    [Fact]
    public void TourOpensInstantAndClosesWithIntroduction()
    {
        Assert.NotNull(SkillCatalog.Tour[0].Tool);
        Assert.Equal("Seni kim yaptı?", SkillCatalog.Tour[^1].Say);
        Assert.InRange(SkillCatalog.Tour.Count, 6, 12);
    }

    private static void AssertPath(string sentence, string? tool)
    {
        var command = QuickIntents.Match(sentence);
        if (tool is null)
        {
            Assert.Null(command);
            return;
        }

        Assert.NotNull(command);
        Assert.Equal(tool, command.Tool);
        Assert.True(!command.Tentative || ResolvedLater.Contains(tool), $"\"{sentence}\" hızlı yolda yalnızca geçici eşleşti.");
    }
}
