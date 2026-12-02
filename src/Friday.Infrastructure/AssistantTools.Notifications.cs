using Friday.Core;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

namespace Friday.Infrastructure;

/// <summary>"Ben yokken ne geldi": Windows bildirim merkezindeki bildirimlerin özeti (bkz. NotificationDigest).</summary>
public sealed partial class AssistantTools
{
    private async Task<QuickReply> NotificationsAsync()
    {
        UserNotificationListener listener;
        try
        {
            listener = UserNotificationListener.Current;
            if (listener.GetAccessStatus() != UserNotificationListenerAccessStatus.Allowed)
            {
                return new QuickReply("Bildirimleri okuma izni kapalı. Windows Ayarları › Gizlilik ve güvenlik › Bildirimler bölümünden uygulamaların bildirimlere erişimini açabilirsin.");
            }
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or System.Runtime.InteropServices.COMException or InvalidOperationException)
        {
            return new QuickReply("Bu bilgisayarda Windows bildirimlerini okuyamıyorum.");
        }

        var now = DateTime.Now;
        var away = Rhythm?.LastAway is { } last && now - last.To < TimeSpan.FromHours(12) ? last : ((DateTime From, DateTime To)?)null;
        var since = away?.From ?? now.AddHours(-3);
        var until = away?.To ?? now;
        var seen = new List<SeenNotification>();
        foreach (var notification in await listener.GetNotificationsAsync(NotificationKinds.Toast))
        {
            var at = notification.CreationTime.LocalDateTime;
            if (at < since || at > until.AddMinutes(1))
            {
                continue;
            }

            var texts = notification.Notification?.Visual?.GetBinding(KnownNotificationBindings.ToastGeneric)?.GetTextElements()
                .Select(element => element.Text).Where(text => !string.IsNullOrWhiteSpace(text)).ToList() ?? [];
            string app;
            try
            {
                app = notification.AppInfo?.DisplayInfo?.DisplayName ?? "Bir uygulama";
            }
            catch (Exception exception) when (exception is System.Runtime.InteropServices.COMException or InvalidOperationException)
            {
                app = "Bir uygulama";
            }

            seen.Add(new SeenNotification(app, texts.FirstOrDefault() ?? "", string.Join(" ", texts.Skip(1)), at));
        }

        ledger.Record(DataFlow.Local, "Bildirimler", $"{seen.Count} Windows bildirimi okundu ve özetlendi; hiçbiri bilgisayardan çıkmadı");
        ShowListCard("Bildirimler", "\uEA8F", seen.OrderByDescending(item => item.At).Take(MaxCardRows)
            .Select(item => new CardRow($"{item.At:HH:mm} · {item.App}", item.Body.Length > 0 ? $"{item.Title}: {item.Body}" : item.Title)));
        return new QuickReply(NotificationDigest.Summarize(seen, away is not null));
    }
}
