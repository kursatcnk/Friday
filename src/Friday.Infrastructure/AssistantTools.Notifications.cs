using Friday.Core;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

namespace Friday.Infrastructure;

/// <summary>
/// Windows bildirim merkezindeki bildirimler: "ben yokken ne geldi" sorusu ve odak bitince odakta gelenlerin özeti
/// (bkz. NotificationDigest). Bildirimler bilgisayardan çıkmaz; içerikleri sesli okunmaz.
/// </summary>
public sealed partial class AssistantTools
{
    private async Task<QuickReply> NotificationsAsync()
    {
        var now = DateTime.Now;
        var away = Rhythm?.LastAway is { } last && now - last.To < TimeSpan.FromHours(12) ? last : ((DateTime From, DateTime To)?)null;
        if (await ReadNotificationsAsync(away?.From ?? now.AddHours(-3), away?.To ?? now).ConfigureAwait(false) is not { } seen)
        {
            return new QuickReply("Bildirimleri okuma izni kapalı. Windows Ayarları › Gizlilik ve güvenlik › Bildirimler bölümünden uygulamaların bildirimlere erişimini açabilirsin.");
        }

        ShowListCard("Bildirimler", "", seen.OrderByDescending(item => item.At).Take(MaxCardRows)
            .Select(item => new CardRow($"{item.At:HH:mm} · {item.App}", item.Body.Length > 0 ? $"{item.Title}: {item.Body}" : item.Title)));
        return new QuickReply(NotificationDigest.Summarize(seen, away is not null ? "Sen yokken" : "Son 3 saatte"));
    }

    /// <summary>
    /// Odak oturumu bitince: odaktayken gelen bildirimlerin tek cümlelik özeti; bildirim yoksa ya da okunamıyorsa null
    /// (o zaman hiçbir şey söylenmez). Odaktayken bildirimler yine ekrana düşer; Friday onları sonradan toparlar.
    /// </summary>
    public async Task<string?> FocusNotificationsAsync(DateTime from)
    {
        if (!Settings.FocusNotifications)
        {
            return null;
        }

        var seen = await ReadNotificationsAsync(from, DateTime.Now).ConfigureAwait(false);
        return seen is { Count: > 0 } ? NotificationDigest.Summarize(seen, "Odaktayken") : null;
    }

    /// <summary>Aralıkta gelen bildirimler; izin yoksa ya da okunamıyorsa null.</summary>
    private async Task<IReadOnlyList<SeenNotification>?> ReadNotificationsAsync(DateTime since, DateTime until)
    {
        IReadOnlyList<UserNotification> all;
        try
        {
            var listener = UserNotificationListener.Current;
            if (listener.GetAccessStatus() != UserNotificationListenerAccessStatus.Allowed)
            {
                return null;
            }

            all = await listener.GetNotificationsAsync(NotificationKinds.Toast);
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or System.Runtime.InteropServices.COMException or InvalidOperationException)
        {
            return null;
        }

        var seen = new List<SeenNotification>();
        foreach (var notification in all)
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
        return seen;
    }
}
