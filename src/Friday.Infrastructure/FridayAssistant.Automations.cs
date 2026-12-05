using Friday.Core;

namespace Friday.Infrastructure;

/// <summary>Otomasyonlar: motor etkinlik izleyicisine bağlanır, zamanı gelen kuralın eylemi burada yapılır.</summary>
public sealed partial class FridayAssistant
{
    private AutomationEngine? _automation;

    /// <summary>Kurallar varsa motoru kurar (etkinlik izleyicisi ilk kez açıldığında, bir kez).</summary>
    private void StartAutomations(ActivityTracker activity)
    {
        if (_tools.Automations is not { } book || _automation is not null)
        {
            return;
        }

        var engine = new AutomationEngine(book, _ledger) { UserPresent = () => RhythmCoach.IdleTime() < TimeSpan.FromMinutes(2) };
        _automation = engine;
        activity.AppFocused += (_, app) => engine.AppFocused(app.Label, app.Process);
        activity.Looked += (_, title) => engine.WindowTitle(title);
        engine.Due += (_, rule) => _ = RunAutomationAsync(rule);
        engine.Stopped += (_, message) => Announce(message);
        _tools.PhraseAutomation = engine.Phrase;
        _tools.RunAutomationCommand = rule => _ = RunAutomationAsync(rule);
        engine.Start();
    }

    /// <summary>Panelden "Şimdi dene": kuralın eylemi hemen yapılır (çalışma sayısına eklenmez).</summary>
    public void RunAutomationNow(AutomationRule rule) => _ = RunAutomationAsync(rule);

    /// <summary>
    /// Kuralın eylemi: adım (söyle, uygulama ya da site aç…) hemen yapılır; komut, Friday boşa düşünce yazılmış gibi
    /// işlenir. Sessiz kuralda ve rahatsız etme açıkken cevap sesli okunmaz.
    /// </summary>
    private async Task RunAutomationAsync(AutomationRule rule)
    {
        try
        {
            if (!rule.IsCommand)
            {
                var said = await _tools.RunAutomationStepAsync(rule, CancellationToken.None).ConfigureAwait(false);
                if (!rule.Silent && !Muted && said.Trim().Length > 0)
                {
                    Announce(said);
                }

                return;
            }

            // Kullanıcının sözü kesilmez: Friday boşa düşene kadar (en çok 2 dakika) beklenir.
            for (var wait = 0; wait < 240; wait++)
            {
                lock (_gate)
                {
                    if (State is AssistantState.Idle or AssistantState.Error)
                    {
                        break;
                    }
                }

                await Task.Delay(500).ConfigureAwait(false);
            }

            if (rule.Silent || Muted)
            {
                await RunTextAsync(rule.Command, speak: false, CancellationToken.None).ConfigureAwait(false);
            }
            else
            {
                SubmitText(rule.Command);
            }
        }
        catch (Exception exception) when (exception is InvalidOperationException or IOException or OperationCanceledException
                                              or TimeoutException or UnauthorizedAccessException)
        {
            FridayLog.Warn($"Otomasyon eylemi yapılamadı ({rule.Describe()}): {exception.Message}");
        }
    }
}
