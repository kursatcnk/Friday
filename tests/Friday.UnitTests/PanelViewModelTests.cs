using Friday.Core;
using Friday.Desktop;

namespace Friday.UnitTests;

/// <summary>Panelin görünüm modeli: sayfalar arası tutarlılık ve zamanla yenilenen yazılar.</summary>
public sealed class PanelViewModelTests
{
    private static readonly DateTime Noon = new(2026, 12, 18, 12, 0, 0);

    private static PanelViewModel Panel(FridaySettings? settings = null) => new(settings ?? new FridaySettings { UserName = "Ela" }, new PanelActions());

    [Fact]
    public void TodayIsTheStartPage()
    {
        var panel = Panel();
        Assert.True(panel.IsToday);
        Assert.Equal("Bugün", panel.PageTitle);
    }

    // ---------- Sohbet listesi ----------

    /// <summary>"Dün" grubunun altında her satırın yeniden "Dün" yazması bilgi taşımıyordu; grupta saat yazılır.</summary>
    [Fact]
    public void YesterdaysChatsShowTheirTimeUnderTheDayHeading()
    {
        var yesterday = Noon.AddDays(-1).AddHours(3).AddMinutes(20);
        Assert.Equal("15:20", PanelViewModel.When(yesterday, Noon, underDayGroup: true));
        Assert.Equal("Dün", PanelViewModel.When(yesterday, Noon));
        Assert.Equal("12:00", PanelViewModel.When(Noon, Noon));
    }
}
