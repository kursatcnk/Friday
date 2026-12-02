using Friday.Core;

namespace Friday.UnitTests;

/// <summary>Alışkanlıktan rutin önerisi: sabah ilk saatte tekrarlanan uygulamalar.</summary>
public class RoutineSuggestionTests
{
    private static readonly DateTime Now = new(2026, 12, 2, 11, 0, 0);

    /// <summary>Her gün 9-10 arası Teams, Outlook, Chrome; Friday sayılmaz.</summary>
    private static IReadOnlyList<(string App, int Seconds)> Mornings(DateTime from, DateTime to) =>
        from.Hour == 9 ? [("Teams", 900), ("Outlook", 600), ("Chrome", 400), ("Friday", 900)] : [];

    [Fact]
    public void SuggestsTheMorningApps()
    {
        var idea = RoutineSuggestion.Suggest(Mornings, Now, []);
        Assert.NotNull(idea);
        Assert.Equal(["Chrome", "Outlook", "Teams"], idea.Apps.Order(StringComparer.Ordinal));
        Assert.Contains("sabah rutini", idea.Speech, StringComparison.Ordinal);
    }

    [Fact]
    public void NotWhenAlreadyInARoutine() =>
        Assert.Null(RoutineSuggestion.Suggest(Mornings, Now, ["Teams", "Outlook"]));

    [Fact]
    public void NotWithoutARepeatingPattern() =>
        Assert.Null(RoutineSuggestion.Suggest((from, _) => from.Hour == 9 && from.Day % 3 == 0 ? [("Teams", 900), ("Outlook", 900)] : [], Now, []));
}
