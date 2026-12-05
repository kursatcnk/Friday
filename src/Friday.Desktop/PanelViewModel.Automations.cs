using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Friday.Core;

namespace Friday.Desktop;

/// <summary>Otomasyonlar sayfasında bir kural: açık/kapalı anahtarı değişince kitaba yazılır.</summary>
public sealed partial class AutomationView : ObservableObject
{
    private readonly Action<string, bool> _toggled;
    private bool _loading = true;

    public AutomationView(AutomationRule rule, DateTime now, Action<string, bool> toggled)
    {
        _toggled = toggled;
        Id = rule.Id;
        Glyph = AutomationGlyph(rule.Trigger);
        Kind = AutomationText.Kinds.First(kind => kind.Trigger == rule.Trigger).Label;
        When = rule.When;
        What = rule.What + (rule.Silent ? " · sessizce" : "");
        Stopped = rule.Stopped is { } reason ? $"Döngü koruması durdurdu: {reason}. Açarsan yeniden izlenir." : "";
        Status = rule.LastFired is { } last
            ? $"Son çalışma {ClipKinds.Ago(last, now)} · toplam {rule.FireCount} kez"
            : "Henüz çalışmadı";
        IsOn = rule.Enabled;
        _loading = false;
    }

    public string Id { get; }

    public string Glyph { get; }

    public string Kind { get; }

    public string When { get; }

    public string What { get; }

    public string Status { get; }

    public string Stopped { get; }

    [ObservableProperty]
    private bool _isOn;

    partial void OnIsOnChanged(bool value)
    {
        if (!_loading)
        {
            _toggled(Id, value);
        }
    }

    private static string AutomationGlyph(AutomationTrigger trigger) => trigger switch
    {
        AutomationTrigger.Time => "",
        AutomationTrigger.AppOpened => "",
        AutomationTrigger.AppClosed => "",
        AutomationTrigger.WindowTitle => "",
        AutomationTrigger.ScreenText => "",
        AutomationTrigger.Phrase => "",
        AutomationTrigger.BatteryBelow => "",
        AutomationTrigger.CpuAbove => "",
        _ => ""
    };
}

/// <summary>
/// "Otomasyonlar" sayfası: olunca-yap kuralları, son çalışmaları, aç/kapat anahtarları; yazarken kural canlı olarak
/// okunur ("Şöyle anladım: …"), çakışmalar kaydetmeden önce gösterilir.
/// </summary>
public sealed partial class PanelViewModel
{
    /// <summary>Boş sayfada ve öneri olarak gösterilen örnek kurallar (tıklayınca yazı kutusuna gelir).</summary>
    public static IReadOnlyList<string> AutomationExamples { get; } =
    [
        "Spotify açılınca sesi 30 yap",
        "Discord kapanınca odak modunu aç",
        "ekranda hata yazısı çıkınca haber ver",
        "her sabah 9'da günün özetini oku",
        "pil yüzde 20'nin altına düşünce parlaklığı azalt",
        "internet gidince bana söyle"
    ];

    public ObservableCollection<AutomationView> Automations { get; } = [];

    private AutomationRule? _draftRule;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PageTitle), nameof(PageSubtitle))]
    private bool _isAutomations;

    [ObservableProperty]
    private string _automationDraft = "";

    [ObservableProperty]
    private string _draftPreview = "";

    [ObservableProperty]
    private string _draftNotes = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveAutomationCommand))]
    private bool _canSaveDraft;

    [ObservableProperty]
    private string _automationSummary = "";

    [ObservableProperty]
    private string _automationMessage = "";

    [ObservableProperty]
    private bool _automationsEmpty = true;

    partial void OnIsAutomationsChanged(bool value)
    {
        if (value)
        {
            AutomationMessage = "";
            RefreshAutomations();
        }
    }

    partial void OnAutomationDraftChanged(string value) => PreviewAutomation();

    /// <summary>Kurallar değişti (sesle eklendi, motor çalıştırdı ya da durdurdu); sayfa açıksa liste yenilenir.</summary>
    public void RefreshAutomations()
    {
        if (!IsAutomations || _actions.Automations is not { } book)
        {
            return;
        }

        var now = DateTime.Now;
        var rules = book.Rules;
        Fill(Automations, rules.OrderByDescending(rule => rule.Enabled).ThenByDescending(rule => rule.LastFired ?? rule.Created)
            .Select(rule => new AutomationView(rule, now, ToggleAutomation)));
        AutomationsEmpty = Automations.Count == 0;
        var on = rules.Count(rule => rule.Enabled);
        var runs = rules.Sum(rule => rule.FireCount);
        AutomationSummary = rules.Count == 0
            ? ""
            : $"{rules.Count} kural · {on} açık · toplam {runs} kez çalıştı";
        PreviewAutomation();
    }

    /// <summary>Yazılan cümle kural olarak okunur; çakışma ya da döngü varsa kaydetmeden önce söylenir.</summary>
    private void PreviewAutomation()
    {
        _draftRule = null;
        DraftNotes = "";
        CanSaveDraft = false;
        var text = AutomationDraft.Trim();
        if (text.Length == 0)
        {
            DraftPreview = "";
            return;
        }

        if (QuickIntents.Automation(text) is not { } draft)
        {
            DraftPreview = "Henüz kural olarak anlamadım. “… açılınca …”, “her sabah 9'da …”, “ekranda … görünce …” gibi yaz.";
            return;
        }

        var rule = draft.ToRule(DateTime.Now);
        DraftPreview = $"Şöyle anladım: {rule.When}, {AutomationText.WhatInSentence(rule.Action)}{(rule.Silent ? ", hiçbir şey demeden" : "")}.";
        var conflicts = _actions.Automations is { } book ? AutomationConflicts.Find(rule, book.Rules) : [];
        var notes = conflicts.Select(conflict => conflict.Message).ToList();
        if (rule.Trigger == AutomationTrigger.ScreenText)
        {
            notes.Add("Öndeki pencere 10 saniyede bir bu bilgisayarda okunur; görüntü saklanmaz.");
        }

        DraftNotes = string.Join(" ", notes);
        _draftRule = rule;
        CanSaveDraft = _actions.Automations is not null
                       && !conflicts.Any(conflict => conflict is { Kind: AutomationConflictKind.Duplicate, Other.Enabled: true });
    }

    [RelayCommand(CanExecute = nameof(CanSaveDraft))]
    private void SaveAutomation()
    {
        if (_draftRule is not { } rule || _actions.Automations is not { } book)
        {
            return;
        }

        var saved = book.Add(rule with { Created = DateTime.Now });
        AutomationDraft = "";
        AutomationMessage = $"Kaydedildi: {saved.When}, {AutomationText.WhatInSentence(saved.Action)}.";
        RefreshAutomations();
    }

    [RelayCommand]
    private void UseAutomationExample(string example) => AutomationDraft = example;

    [RelayCommand]
    private void DeleteAutomation(string id)
    {
        if (_actions.Automations?.Find(id) is { } rule && _actions.Automations.Remove(id))
        {
            AutomationMessage = $"Silindi: {rule.When}.";
            RefreshAutomations();
        }
    }

    [RelayCommand]
    private void RunAutomationNow(string id)
    {
        if (_actions.Automations?.Find(id) is { } rule)
        {
            _actions.RunAutomation(rule);
            AutomationMessage = $"Şimdi çalıştırıldı: {rule.What}.";
        }
    }

    private void ToggleAutomation(string id, bool on)
    {
        if (_actions.Automations?.SetEnabled(id, on) is { } rule)
        {
            AutomationMessage = on ? $"Açıldı: {rule.When}." : $"Kapatıldı: {rule.When}.";
        }
    }
}
