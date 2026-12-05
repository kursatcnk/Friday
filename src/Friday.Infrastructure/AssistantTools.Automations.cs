using Friday.Core;

namespace Friday.Infrastructure;

/// <summary>
/// Otomasyonlar: "Spotify açılınca sesi 30 yap" gibi olunca-yap kuralları. Kural kaydedilmeden önce kullanıcıya okunur;
/// aynısı, aynı olayda ters iş yapan ya da döngü kurabilecek kurallar söylenir ve "evet" beklenir.
/// </summary>
public sealed partial class AssistantTools
{
    /// <summary>Kurallar (data\automations.json); asistan kurulurken verilir.</summary>
    public AutomationBook? Automations { get; set; }

    /// <summary>Söz kuralı çalışırken bir komut cümlesini Friday'e söylenmiş gibi işletir (bu tur bitince).</summary>
    public Action<AutomationRule>? RunAutomationCommand { get; set; }

    /// <summary>Söz kuralı izni: bekleme süresi ve döngü koruması (motor yoksa her zaman çalışır).</summary>
    public Func<string, AutomationRule?>? PhraseAutomation { get; set; }

    /// <summary>Açık söz kurallarının sözleri: hızlı yolda tetik olarak aranır.</summary>
    public IEnumerable<string> AutomationPhrases =>
        Automations?.Active(AutomationTrigger.Phrase).Select(rule => rule.Value) ?? [];

    private QuickReply AutomationCommand(string action, string trigger, string value, string act, string silent)
    {
        if (Automations is not { } book)
        {
            return new QuickReply("Otomasyonlar şu an kullanılamıyor.");
        }

        switch (Simplify(action))
        {
            case "ekle" or "kur" or "olustur":
                return AddAutomation(trigger, value, act, Simplify(silent) is "evet" or "true" or "1");
            case "sil" or "kaldir":
                return ChangeAutomation(book, value, rule => book.Remove(rule.Id) ? $"Sildim: {rule.Spoken()}." : null);
            case "kapat" or "durdur":
                return ChangeAutomation(book, value, rule => book.SetEnabled(rule.Id, enabled: false) is null ? null : $"Kapattım: {rule.Spoken()}.");
            case "ac" or "etkinlestir":
                return ChangeAutomation(book, value, rule => book.SetEnabled(rule.Id, enabled: true) is null ? null : $"Açtım: {rule.Spoken()}.");
            default:
                var rules = book.Rules;
                if (rules.Count == 0)
                {
                    return new QuickReply("Henüz bir otomasyonun yok. \"Spotify açılınca sesi 30 yap\" ya da \"pil yüzde 20'nin altına inince haber ver\" diyebilirsin.");
                }

                var on = rules.Where(rule => rule.Enabled).ToList();
                var text = $"{rules.Count} otomasyonun var{(on.Count < rules.Count ? $", {on.Count} tanesi açık" : "")}: "
                           + string.Join("; ", rules.Take(6).Select(rule => rule.Spoken() + (rule.Enabled ? "" : " (kapalı)"))) + ".";
                return new QuickReply(rules.Count > 6 ? text + " Hepsi Otomasyonlar sayfasında." : text);
        }
    }

    /// <summary>Sözle anılan tek kuralı değiştirir; birden çok kural uyuyorsa hangisi olduğunu sorar.</summary>
    private static QuickReply ChangeAutomation(AutomationBook book, string words, Func<AutomationRule, string?> change)
    {
        var matches = book.Matching(words);
        return matches.Count switch
        {
            0 => new QuickReply($"\"{words}\" geçen bir otomasyon bulamadım."),
            1 => new QuickReply(change(matches[0]) ?? "Kural değişmedi."),
            _ => new QuickReply($"{matches.Count} kural uyuyor: {string.Join("; ", matches.Take(4).Select(rule => rule.Spoken()))}. Hangisi olduğunu biraz daha açık söyler misin?")
        };
    }

    /// <summary>Kuralı okur, çakışmaları söyler ve onay ister; "evet" denince kaydeder.</summary>
    private QuickReply AddAutomation(string trigger, string value, string act, bool silent)
    {
        if (Automations is not { } book)
        {
            return new QuickReply("Otomasyonlar şu an kullanılamıyor.");
        }

        if (AutomationText.ParseKind(trigger) is not { } kind)
        {
            return new QuickReply("Kuralın neye bağlı olduğunu anlayamadım. Saat, uygulama açılınca ya da kapanınca, ekranda yazı, pencere başlığı, söz, pil, işlemci ya da internet olabilir.");
        }

        if (AutomationText.NormalizeValue(kind, value) is not { } normalized)
        {
            return new QuickReply(kind switch
            {
                AutomationTrigger.Time => "Saati anlayamadım; \"her gün 9'da\" ya da \"hafta içi 08.30'da\" gibi söyler misin?",
                AutomationTrigger.BatteryBelow => "Pil sınırı 1 ile 99 arasında bir yüzde olmalı.",
                AutomationTrigger.CpuAbove => "İşlemci sınırı 10 ile 100 arasında bir yüzde olmalı.",
                _ => "Kuralın neyi beklediğini anlayamadım."
            });
        }

        var step = act.Trim();
        if (step.Length > 0 && !step.StartsWith(AutomationRule.CommandPrefix, StringComparison.Ordinal) && !AutomationText.IsValidAction(step))
        {
            step = AutomationRule.CommandPrefix + step;
        }

        if (!AutomationText.IsValidAction(step))
        {
            return new QuickReply("Kural çalışınca ne yapacağımı anlayamadım.");
        }

        var rule = new AutomationRule { Trigger = kind, Value = normalized, Action = step, Silent = silent, Created = DateTime.Now };
        var conflicts = AutomationConflicts.Find(rule, book.Rules);
        if (conflicts.FirstOrDefault(conflict => conflict.Kind == AutomationConflictKind.Duplicate) is { Other.Enabled: true })
        {
            return new QuickReply($"Bu kural zaten var: {rule.Spoken()}.");
        }

        var parts = new List<string> { $"Şöyle anladım: {rule.When}, {AutomationText.WhatInSentence(rule.Action)}{(silent ? ", hiçbir şey demeden" : "")}." };
        parts.AddRange(conflicts.Select(conflict => conflict.Message));
        if (kind == AutomationTrigger.ScreenText)
        {
            parts.Add("Bunun için öndeki pencereyi 10 saniyede bir bu bilgisayarda okuyacağım; görüntü saklanmaz.");
        }

        parts.Add("Kaydedeyim mi?");
        Ask("otomasyon", _ =>
        {
            var saved = book.Add(rule with { Created = DateTime.Now });
            ledger.Record(DataFlow.Local, "Otomasyon", $"Kural eklendi: {saved.Describe()}");
            return Task.FromResult(new QuickReply($"Kaydettim. {saved.Spoken()}. Otomasyonlar sayfasından kapatabilir ya da silebilirsin."));
        });
        return new QuickReply(string.Join(" ", parts));
    }

    /// <summary>Söz kuralı ("Baha deyince …"): eylemi bu turun cevabı olur. Kural yoksa ya da beklemedeyse null.</summary>
    private async Task<QuickReply?> PhraseAutomationReplyAsync(string phrase, CancellationToken cancellationToken)
    {
        if (Automations is not { } book)
        {
            return null;
        }

        var rule = PhraseAutomation is { } allow
            ? allow(phrase)
            : book.Active(AutomationTrigger.Phrase).FirstOrDefault(rule => string.Equals(rule.Value, phrase, StringComparison.OrdinalIgnoreCase));
        if (rule is null)
        {
            return null;
        }

        if (rule.IsCommand)
        {
            if (QuickIntents.Match(rule.Command) is { Tentative: false } quick && quick.Tool is not ("tetik" or "otomasyon" or "ozel_komut"))
            {
                var reply = await RunQuickAsync(quick, cancellationToken).ConfigureAwait(false);
                return rule.Silent ? new QuickReply("", Silent: true) : reply ?? new QuickReply("Tamam.");
            }

            // Hızlı yolda karşılığı olmayan komut bu tur bittikten sonra Friday'e söylenmiş gibi işlenir.
            RunAutomationCommand?.Invoke(rule);
            return new QuickReply(rule.Silent ? "" : "Tamam.", Silent: rule.Silent);
        }

        var steps = await RunStepsAsync([rule.Action], cancellationToken).ConfigureAwait(false) ?? new QuickReply("Tamam.");
        return rule.Silent ? new QuickReply("", Silent: true) : steps.Text.Length > 0 || steps.Script is not null ? steps : steps with { Text = "Tamam." };
    }

    /// <summary>Motorun çalıştırdığı adım eylemi (söyle, uygulama aç, site aç…); söylenecek metni döndürür.</summary>
    public async Task<string> RunAutomationStepAsync(AutomationRule rule, CancellationToken cancellationToken)
    {
        var reply = await RunStepsAsync([rule.Action], cancellationToken).ConfigureAwait(false);
        return reply?.Text ?? "";
    }
}
