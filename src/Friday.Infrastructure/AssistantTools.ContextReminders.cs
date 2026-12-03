using Friday.Core;

namespace Friday.Infrastructure;

/// <summary>
/// Bağlamlı hatırlatma: "buna yarın akşam tekrar bakmamı hatırlat" denince öndeki dosya, sayfa ya da pencere hatırlatmayla
/// saklanır; vakti gelince Friday "açayım mı?" diye sorar, "evet" denirse onu yeniden açar.
/// </summary>
public sealed partial class AssistantTools
{
    /// <summary>Cevap beklenen kendiliğinden konuşma (ör. "… açayım mı?"); FridayAssistant söyleyip dinlemeye geçer.</summary>
    public event EventHandler<string>? ReminderQuestion;

    /// <summary>Testler için: öndeki şeyi gerçek pencereye bakmadan verir.</summary>
    internal Func<ReminderContext?>? ContextProbe { get; set; }

    /// <summary>Hatırlatma öndeki bir şeye işaret ediyorsa ve ayar açıksa o şey; değilse null.</summary>
    private ReminderContext? ReminderContextFor(string text) =>
        Settings.ContextReminders && ReminderContexts.PointsAtFront(text) ? (ContextProbe ?? CaptureContext)() : null;

    /// <summary>Kısayola basıldığında öndeki pencere: dosya, tarayıcı sayfası ya da uygulamanın kendisi.</summary>
    private ReminderContext? CaptureContext()
    {
        if (ActiveWindow is not { } window || window.ProcessId == Environment.ProcessId)
        {
            return null;
        }

        try
        {
            if (FrontDocument.FileName(window.Title) is { } name && FindFrontFile(name) is { } file)
            {
                return new ReminderContext("dosya", file, Path.GetFileName(file));
            }

            if (Desktop.BrowserAddress(window) is { } address && WebAddress(address) is { } link)
            {
                var title = ReminderContexts.PageTitle(window.Title);
                return new ReminderContext("sayfa", link, title.Length > 0 ? title : new Uri(link).Host);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or System.Runtime.InteropServices.COMException)
        {
            FridayLog.Warn($"Hatırlatmanın bağlamı alınamadı: {exception.Message}");
        }

        return window.Title.Trim().Length > 0 ? new ReminderContext("pencere", window.Process, ReminderContexts.PageTitle(window.Title)) : null;
    }

    /// <summary>Bağlamlı hatırlatmanın vakti geldi: soru sorulur, "evet" denince açılır.</summary>
    private void AskToReopen(Reminder reminder, ReminderContext context)
    {
        Ask("baglamli_hatirlatma", _ => Task.FromResult(Reopen(context)));
        var question = ReminderContexts.Question(reminder, context);
        if (ReminderQuestion is { } handler)
        {
            handler(this, question);
        }
        else
        {
            TimerElapsed?.Invoke(this, question);
        }
    }

    /// <summary>Saklanan bağlamı açar: dosyayı, sayfayı ya da pencereyi öne getirir.</summary>
    internal QuickReply Reopen(ReminderContext context)
    {
        switch (context.Kind)
        {
            case "dosya":
                if (!File.Exists(context.Target))
                {
                    return new QuickReply($"{context.Label} artık eski yerinde değil; taşınmış ya da silinmiş olabilir.");
                }

                OpenFile(context.Target);
                ledger.Record(DataFlow.Local, "Bağlamlı hatırlatma", $"{context.Label} açıldı");
                return new QuickReply("Açtım.", Silent: true);
            case "sayfa":
                if (WebAddress(context.Target) is not { } link)
                {
                    return new QuickReply("Sayfanın adresini açamadım.");
                }

                Launch(link);
                ledger.Record(DataFlow.Outbound, "Bağlamlı hatırlatma", $"{new Uri(link).Host} tarayıcıda açıldı");
                return new QuickReply("Sayfayı açtım.", Silent: true);
            default:
                if ((Desktop.FindWindow(context.Label) ?? Desktop.FindWindow(context.Target)) is { } window)
                {
                    Desktop.BringToFront(window.Handle);
                    return new QuickReply("Pencereyi öne getirdim.", Silent: true);
                }

                return new QuickReply($"{context.Label} penceresi artık açık değil.");
        }
    }
}
