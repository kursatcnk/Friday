using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Friday.Core;
using Friday.Infrastructure;

namespace Friday.Desktop;

/// <summary>Yetenekler sayfasında bir kart.</summary>
public sealed record SkillView(string Title, string Description, string Example, string Glyph, string Badge, bool IsInstant, bool IsOnline);

/// <summary>"Nasıl çalışıyor" şemasında bir halka: o an çalışıyorsa yanar.</summary>
public sealed partial class FlowNodeView(string glyph, string title, string name, string detail, bool isFirst, bool isLast) : ObservableObject
{
    public string Glyph { get; } = glyph;

    public string Title { get; } = title;

    public string Detail { get; } = detail;

    /// <summary>Halkaları birleştiren çizginin sol yarısı ilk halkada, sağ yarısı son halkada çizilmez.</summary>
    public bool HasPrevious { get; } = !isFirst;

    public bool HasNext { get; } = !isLast;

    [ObservableProperty]
    private string _name = name;

    [ObservableProperty]
    private bool _isActive;
}

/// <summary>Tanıtım turunda bir adım.</summary>
public sealed partial class TourStepView(int number, TourStep step) : ObservableObject
{
    public int Number { get; } = number;

    public string Say { get; } = step.Say;

    public string Shows { get; } = step.Shows;

    public string Badge { get; } = step.Tool is null ? "Düşünerek" : "Anında";

    public bool IsInstant { get; } = step.Tool is not null;

    [ObservableProperty]
    private bool _isCurrent;

    [ObservableProperty]
    private bool _isDone;
}

/// <summary>
/// "Yetenekler" sayfası: Friday'in neler yapabildiği, bir isteğin bilgisayarın içinde hangi halkalardan geçtiği (Friday
/// dinlerken, düşünürken, konuşurken o halka canlı yanar) ve sunum için tek tıkla ilerleyen bir tanıtım turu. Kartlardaki
/// ve turdaki cümleler gerçek cevap hattına gider; yazıyla sorulmuş gibi.
/// </summary>
public sealed partial class PanelViewModel
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PageTitle), nameof(PageSubtitle))]
    private bool _isSkills;

    public ObservableCollection<FlowNodeView> FlowNodes { get; } = [];

    public ObservableCollection<SkillView> SkillCards { get; } = [];

    public ObservableCollection<TourStepView> TourSteps { get; } = [];

    [ObservableProperty]
    private string _skillCategory = SkillCatalog.All;

    [ObservableProperty]
    private string _skillsHeadline = "";

    [ObservableProperty]
    private string _skillsSummary = "";

    [ObservableProperty]
    private string _skillsLocalNote = "";

    [ObservableProperty]
    private string _skillsInstant = "";

    [ObservableProperty]
    private string _skillsTools = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSkillsExchange))]
    private string _skillsAsked = "";

    [ObservableProperty]
    private string _skillsReply = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TourProgress), nameof(TourHasPrevious), nameof(TourHasNext))]
    private TourStepView? _currentTour;

    public bool HasSkillsExchange => SkillsAsked.Length > 0;

    public string TourProgress => CurrentTour is null ? "" : $"{CurrentTour.Number} / {TourSteps.Count}";

    public bool TourHasPrevious => CurrentTour is { Number: > 1 };

    public bool TourHasNext => CurrentTour is not null && CurrentTour.Number < TourSteps.Count;

    partial void OnIsSkillsChanged(bool value)
    {
        if (value)
        {
            RefreshSkills();
        }
    }

    partial void OnSkillCategoryChanged(string value) => FillSkillCards();

    partial void OnStateChanged(AssistantState value) => LightFlow(value, tool: false);

    /// <summary>Bir araç çalışmaya başladı: "Araçlar" halkası yanar.</summary>
    public void OnToolStarted() => LightFlow(State, tool: true);

    /// <summary>Halka adları ayarlardan (model, ses, uyandırma kelimesi) yeniden çıkarılır; sayılar tazelenir.</summary>
    public void RefreshSkills()
    {
        var tools = _actions.ToolCount();
        var instant = SkillCatalog.Skills.Count(skill => skill.Tool is not null);
        // Azure sesi seçiliyse cevap metni seslendirilmek üzere Azure'a gider; o zaman "konuşma da burada" denmez.
        var cloudVoice = _settings.SpeechEngine.Trim().Equals("azure", StringComparison.OrdinalIgnoreCase);
        SkillsHeadline = cloudVoice ? "Dinleme ve anlama bu bilgisayarda." : "Dinleme, anlama ve konuşma bu bilgisayarda.";
        SkillsLocalNote = cloudVoice
            ? "Kulak ve beyin bu bilgisayarda çalışır; cevabın sesi Azure'da üretilir."
            : "Hepsi bu bilgisayarda: modeller Ollama ve yerel motorlarla, sesin ve sözlerin dışarı gönderilmeden çalışır.";
        SkillsSummary = "İnternete yalnızca hava, kur gibi dışarıdan gelmesi gereken bilgiler için çıkılır. Bir örneğe tıkla; "
                        + "Friday onu sesle sorulmuş gibi cevaplar, aşağıdaki halkalar da o an hangi adımda olduğunu gösterir.";
        SkillsInstant = $"{instant} / {SkillCatalog.Skills.Count}";
        SkillsTools = tools > 0 ? tools.ToString(Turkish) : "—";

        var wake = _settings.WakeWord.Length > 0 ? $"\"{WakeLabel}\"" : Hotkey;
        var nodes = new (string Glyph, string Title, string Name, string Detail)[]
        {
            ("\uE720", "Dinleme", wake, "Uyandırma sözünü bekler"),
            ("\uE8D2", "Kulak", SystemPrompt.HearingModel(_settings), "Sesi yazıya döker"),
            ("\uEA80", "Anlama", SystemPrompt.ModelLabel(_settings.TextModelSource()), "Önce hızlı yol; gerekirse model düşünür"),
            ("\uE90F", "Araçlar", tools > 0 ? $"{tools} araç" : "Araçlar", "Takvim, hafıza, dosyalar…"),
            ("\uE767", "Ses", SystemPrompt.VoiceModel(_settings), "Cevabı seslendirir"),
        };
        if (FlowNodes.Count != nodes.Length)
        {
            FlowNodes.Clear();
            for (var index = 0; index < nodes.Length; index++)
            {
                var (glyph, title, name, detail) = nodes[index];
                FlowNodes.Add(new FlowNodeView(glyph, title, name, detail, index == 0, index == nodes.Length - 1));
            }
        }
        else
        {
            for (var index = 0; index < nodes.Length; index++)
            {
                FlowNodes[index].Name = nodes[index].Name;
            }
        }

        LightFlow(State, tool: false);
        FillSkillCards();
        if (TourSteps.Count == 0)
        {
            var number = 0;
            foreach (var step in SkillCatalog.Tour)
            {
                TourSteps.Add(new TourStepView(++number, step));
            }

            SelectTour(TourSteps[0]);
        }
    }

    private void FillSkillCards()
    {
        SkillCards.Clear();
        foreach (var skill in SkillCatalog.In(SkillCategory))
        {
            SkillCards.Add(new SkillView(skill.Title, skill.Description, skill.Example, skill.Glyph,
                skill.Online ? "İnternet" : skill.Tool is null ? "Düşünerek" : "Anında", skill.Tool is not null && !skill.Online, skill.Online));
        }
    }

    /// <summary>Dinlerken kulak, düşünürken anlama (araç çalışıyorsa araçlar da), konuşurken ses halkası yanar.</summary>
    private void LightFlow(AssistantState state, bool tool)
    {
        if (FlowNodes.Count < 5)
        {
            return;
        }

        var active = state switch
        {
            AssistantState.Listening => new[] { 0, 1 },
            AssistantState.Thinking => tool || FlowNodes[3].IsActive ? new[] { 2, 3 } : new[] { 2 },
            AssistantState.Speaking => new[] { 4 },
            _ => Array.Empty<int>()
        };
        for (var index = 0; index < FlowNodes.Count; index++)
        {
            FlowNodes[index].IsActive = active.Contains(index);
        }
    }

    [RelayCommand]
    private void TrySkill(string example)
    {
        if (!string.IsNullOrWhiteSpace(example))
        {
            _actions.Send(example);
        }
    }

    [RelayCommand]
    private void RunTour()
    {
        if (CurrentTour is not { } step)
        {
            return;
        }

        step.IsDone = true;
        _actions.Send(step.Say);
    }

    [RelayCommand]
    private void NextTour()
    {
        if (CurrentTour is { } step && step.Number < TourSteps.Count)
        {
            SelectTour(TourSteps[step.Number]);
        }
    }

    [RelayCommand]
    private void PreviousTour()
    {
        if (CurrentTour is { Number: > 1 } step)
        {
            SelectTour(TourSteps[step.Number - 2]);
        }
    }

    [RelayCommand]
    private void SelectTour(TourStepView? step)
    {
        if (step is null)
        {
            return;
        }

        foreach (var item in TourSteps)
        {
            item.IsCurrent = ReferenceEquals(item, step);
        }

        CurrentTour = step;
    }

    [RelayCommand]
    private void ResetTour()
    {
        foreach (var item in TourSteps)
        {
            item.IsDone = false;
        }

        if (TourSteps.Count > 0)
        {
            SelectTour(TourSteps[0]);
        }
    }
}
