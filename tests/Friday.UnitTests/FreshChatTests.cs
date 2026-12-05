using Friday.Infrastructure;

namespace Friday.UnitTests;

/// <summary>"Hey Friday" dendiğinde ekranda açık sohbet yoksa yeni sohbet açılır (bkz. FridayAssistant.StartsFreshChat).</summary>
public sealed class FreshChatTests
{
    [Fact]
    public void OpensANewChatWhenNoChatIsOnScreen() =>
        Assert.True(FridayAssistant.StartsFreshChat(chatOnScreen: false, hasCurrentChat: true, TimeSpan.FromMinutes(10)));

    [Fact]
    public void ContinuesTheChatThatIsOnScreen() =>
        Assert.False(FridayAssistant.StartsFreshChat(chatOnScreen: true, hasCurrentChat: true, TimeSpan.FromMinutes(10)));

    [Fact]
    public void AQuickFollowUpStaysInTheSameChat() =>
        Assert.False(FridayAssistant.StartsFreshChat(chatOnScreen: false, hasCurrentChat: true, TimeSpan.FromSeconds(40)));

    [Fact]
    public void NothingToDoWithoutAChatOrScreenState()
    {
        Assert.False(FridayAssistant.StartsFreshChat(chatOnScreen: false, hasCurrentChat: false, TimeSpan.FromMinutes(10)));
        Assert.False(FridayAssistant.StartsFreshChat(chatOnScreen: null, hasCurrentChat: true, TimeSpan.FromMinutes(10)));
    }
}
