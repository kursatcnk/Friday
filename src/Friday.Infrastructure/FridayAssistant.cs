using System.Diagnostics;
using System.Globalization;
using System.Text;
using Friday.Core;

namespace Friday.Infrastructure;

public enum AssistantState
{
    Starting,
    Idle,
    Listening,
    Thinking,
    Speaking,
    Error
}

public sealed record AssistantStatus(AssistantState State, string Message);

/// <summary>
/// Sesli turu yönetir: kısayol → mikrofon açılır → konuşma bitince kapanır → Whisper yazıya döker → yerel dil
/// modeli cevaplar (gerekirse araç kullanır) → Piper cümle cümle seslendirir → kısa bir süre devam sorusu beklenir.
/// </summary>
public sealed partial class FridayAssistant : IDisposable
{
    private const int MaxToolRounds = 4;
    private static readonly HashSet<string> SlowTools =
        ["internette_ara", "sayfayi_oku", "ekrana_bak", "sistem_durumu", "dosya_bul", "pano", "gunluk_ozet", "video_ac"];

    private static readonly string[] Fillers = ["Hemen bakıyorum.", "Bir saniye, bakıyorum.", "Hemen kontrol ediyorum.", "Bakayım."];
    private static readonly TimeSpan FirstListenTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan FollowUpGap = TimeSpan.FromMilliseconds(450);

    private readonly FridayPaths _paths;
    private readonly MicrophoneRecorder _microphone;
    private readonly WhisperTranscriber _whisper;
    private readonly OllamaServer _ollama;
    private readonly OllamaChatClient _chat;
    private readonly Speaker _speaker;
    private readonly AssistantTools _tools;
    private readonly MemoryStore _longTermMemory;
    private readonly PrivacyLedger _ledger;
    private readonly ChatStore _chats;
    private readonly WakeWordListener _wakeWord;
    private readonly RhythmCoach _rhythm;
    private readonly object _gate = new();

    private FridaySettings _settings = new();
    private ConversationMemory _memory = new(TimeSpan.FromMinutes(10));
    private CancellationTokenSource? _turn;
    private CancellationTokenSource? _stopListening;
    private Task _currentTurn = Task.CompletedTask;
    private Timer? _idleTimer;
    private OpenWindow? _activeWindow;
    private DateTime _homeworkAt;
    private string? _wakeDevice;
    private CancellationTokenSource? _announcement;

    /// <summary>1: sohbet ekranda açık değilken "Hey Friday" dendi; söylenen söz yeni bir sohbette başlar.</summary>
    private int _freshChat;

    /// <summary>
    /// Sohbet şu an ekranda açık mı (pencere görünür, küçültülmemiş ve sohbet sayfasında)? Masaüstü uygulaması verir;
    /// verilmezse (ölçüm düzeneği) sohbetler eskisi gibi süreyle ayrılır.
    /// </summary>
    public Func<bool?>? ChatOnScreen { get; set; }

    /// <summary>Ekranda sohbet yokken bile bu kadar yakın zamanda konuşulduysa aynı konuşmanın devamı sayılır ("peki yarın?").</summary>
    internal static readonly TimeSpan SameConversation = TimeSpan.FromMinutes(2);

    /// <summary>
    /// "Hey Friday" dendiğinde yeni sohbet açılmalı mı: ekranda açık bir sohbet yoksa ve son konuşmanın üstünden
    /// <see cref="SameConversation"/> geçtiyse evet. Ekran durumu bilinmiyorsa (null) hayır.
    /// </summary>
    internal static bool StartsFreshChat(bool? chatOnScreen, bool hasCurrentChat, TimeSpan sinceLastTurn) =>
        chatOnScreen == false && hasCurrentChat && sinceLastTurn >= SameConversation;

    /// <summary>Başka bir sohbete geçildi; bir sonraki turda sohbet hafızası bu turlarla yeniden kurulur.</summary>
    private IReadOnlyList<ConversationTurn>? _reload;

    /// <summary>Friday meşgulken gelen duyurular (hatırlatma, nöbet haberi); boşa düşünce sırayla okunur, kaybolmaz.</summary>
    private readonly Queue<IReadOnlyList<CoachStep>> _queued = new();

    /// <summary>Bu turda o ana kadar gösterilen cevap; tur yarıda kesilirse sohbete bu kadarı yazılır.</summary>
    private string _shown = "";

    /// <summary>"Teşekkürler", "bu kadar": devam sorusu beklenmez, konuşma biter.</summary>
    private bool _endConversation;

    /// <summary>"Dikte modu": bu turdan sonra söylenenler etkin pencereye yazılır.</summary>
    private bool _dictation;

    /// <summary>Son söylenen cevap ("tekrar et" için).</summary>
    private string _lastReply = "";

    /// <summary>Son sesli söz ve zamanı: hemen ardından yazıyla düzeltilirse kulak yanlış duyduğu adı öğrenir.</summary>
    private string? _lastHeard;

    private DateTime _lastHeardAt;

    /// <summary>Bu turda dil modelinin çağırdığı araçlar (kısayol öğrenimi için).</summary>
    private readonly List<ToolCall> _turnCalls = [];

    /// <summary>"Yanlış anladın" bu kadar süre içinde son isteğe uygulanır.</summary>
    private static readonly TimeSpan CorrectionWindow = TimeSpan.FromMinutes(3);

    /// <summary>Düşünme kapalı sıcak modelde ilk belirtecin en geç gelmesi gereken süre (bkz. AnswerAsync).</summary>
    private static readonly TimeSpan SilenceLimit = TimeSpan.FromSeconds(4);

    /// <summary>Son model çağrısından bu kadar süre geçmediyse model GPU'da yüklü sayılır.</summary>
    private static readonly TimeSpan WarmWindow = TimeSpan.FromMinutes(10);

    /// <summary>Son istek: söz, hızlı yolda çalıştıysa aracı, cevap ve kayıtlarda yaptığı değişiklik.</summary>
    private LastTurn? _lastTurn;

    /// <summary>Sorunlu turların yerel kaydı (bkz. <see cref="IssueLog"/>).</summary>
    private IssueLog? _issues;

    /// <summary>Bu turda olan aksilikler ("boş döndü", "yapamam dedi"…); tur sonunda sorun kaydına yazılır.</summary>
    private readonly List<string> _turnNotes = [];

    /// <summary>Son çalışan hızlı komut ve söylenişi; "peki euro?", "yumurta da" gibi devam sözleri bunun üzerine kurulur.</summary>
    private (string Text, QuickCommand Command, DateTime At)? _lastQuick;

    /// <summary>Alışkanlık önerilerini 5 dk'da bir yoklar.</summary>
    private Timer? _habitTimer;

    /// <summary>Zamanlanmış rutin varken 20 sn'de bir bakar; yoksa hiç çalışmaz.</summary>
    private Timer? _routineTimer;

    /// <summary>Rutinlerin bugün en son ne zaman kendiliğinden çalıştığı (aynı saatte iki kez çalışmasın).</summary>
    private readonly Dictionary<string, DateTime> _routineRuns = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Dil modelinin hazırlığı (sunucu, model, GPU'ya yükleme). Modeller yavaş bir diskteyse ilk açılışta bir dakikayı
    /// bulabilir; Friday bunu beklemeden hazır olur, hızlı komutlar hemen çalışır, modele giden soru hazırlığın bitmesini bekler.
    /// </summary>
    private Task _brainReady = Task.CompletedTask;

    private bool _yielding;

    private DateTime _quietUntil;

    /// <summary>Zamanlanmış rahatsız etmenin başlangıcı ("bu akşam 9'dan sonra"); hemen başlayanlarda MinValue.</summary>
    private DateTime _quietFrom = DateTime.MinValue;

    /// <summary>Rahatsız etme modu açıksa bitiş zamanı.</summary>
    public DateTime? QuietUntil => Muted ? _quietUntil : null;

    /// <summary>Rahatsız etme modu açıldı ya da kapandı.</summary>
    public event EventHandler? QuietChanged;

    /// <summary>Kendiliğinden konuşmalar (ritim, alışkanlık, odak bekçisi, sabah selamı) susar; hatırlatmalar susmaz.</summary>
    private bool Muted => _quietUntil > DateTime.Now && DateTime.Now >= _quietFrom;

    /// <summary>
    /// Rahatsız etmeyi ileri bir zamana kurar: "bu akşam 9'dan sonra bildirim gelmesin". Ölçümde model bunun yerine
    /// "bildirim gelmesin" diye bir hatırlatma kuruyordu.
    /// </summary>
    public string SetQuietFrom(DateTime from, DateTime until)
    {
        (_quietFrom, _quietUntil) = (from, until);
        _meetingQuiet = false;
        QuietChanged?.Invoke(this, EventArgs.Empty);
        FridayLog.Info($"Rahatsız etme zamanlandı: {from:dd.MM HH:mm} - {until:dd.MM HH:mm}");
        var now = DateTime.Now;
        return $"Tamam, {TurkishTime.Describe(from, now)} ile {TurkishTime.Describe(until, now)} arasında kendiliğinden konuşmayacağım. "
               + "Windows bildirimlerini kapatamıyorum; kurduğun hatırlatmalar da yine gelir.";
    }

    /// <summary>Rahatsız etmeyi açar (süreyle) ya da kapatır (null).</summary>
    public string SetQuiet(TimeSpan? duration)
    {
        _quietFrom = DateTime.MinValue;
        _quietUntil = duration is { } span ? DateTime.Now + span : DateTime.MinValue;
        _meetingQuiet = false;
        QuietChanged?.Invoke(this, EventArgs.Empty);
        if (duration is null)
        {
            FridayLog.Info("Rahatsız etme kapandı");
            return "Rahatsız etme kapandı; yine öneride bulunabilirim.";
        }

        FridayLog.Info($"Rahatsız etme: {_quietUntil:HH:mm} olana kadar");
        return string.Create(System.Globalization.CultureInfo.GetCultureInfo("tr-TR"),
            $"Tamam, saat {_quietUntil:HH:mm} olana kadar kendiliğinden konuşmayacağım. Kurduğun hatırlatmalar yine gelir.");
    }

    /// <summary>Konuşmanın bittiği (ya da yazının gönderildiği) an; ilk cümle sese gidince gecikme ölçülür.</summary>
    private long _turnStart;

    private long _transcribeMs = -1;

    /// <summary>Telefondan gelen ve sessiz cevaplanacak tur.</summary>
    private volatile bool _quiet;

    private RemotePanel? _remote;

    /// <summary>Her tur bittiğinde: soru ve cevap.</summary>
    public event EventHandler<TurnResult>? TurnFinished;

    /// <summary>Son cevabın gecikmesi ölçüldü (Ayarlar'da gösterilir).</summary>
    public event EventHandler<string>? LatencyMeasured;

    /// <summary>Belge hafızasının durumu değişti.</summary>
    public event EventHandler<string>? DocumentsChanged;

    public string LastLatency { get; private set; } = "Henüz ölçülmedi; ilk sorudan sonra burada görünür.";

    public string DocumentStatus => _tools.Documents?.Status ?? "Kapalı";

    public Task ScanDocumentsAsync() => _tools.Documents?.ScanAsync() ?? Task.CompletedTask;

    /// <summary>Belge hafızasını ayara göre açar, kapatır ya da klasörlerini günceller.</summary>
    private void UpdateDocuments()
    {
        if (_settings.DocumentMemory && _tools.Documents is null)
        {
            var library = new DocumentLibrary(_paths.Data) { Folders = _settings.DocumentFolders };
            library.Changed += (_, status) => DocumentsChanged?.Invoke(this, status);
            library.Start();
            _tools.Documents = library;
            _ledger.Record(DataFlow.Local, "Belge hafızası", "Belgeler bu bilgisayarda dizinleniyor; hiçbir şey dışarı gönderilmiyor");
        }
        else if (!_settings.DocumentMemory && _tools.Documents is { } running)
        {
            _tools.Documents = null;
            running.Dispose();
            DocumentsChanged?.Invoke(this, "Kapalı");
        }
        else if (_tools.Documents is { } library)
        {
            library.Folders = _settings.DocumentFolders;
        }
    }

    /// <summary>Telefondan erişimi ayara göre açar ya da kapatır; anahtar yoksa üretir.</summary>
    private void UpdateRemote()
    {
        if (!_settings.RemoteAccess)
        {
            _remote?.Stop();
            return;
        }

        if (_settings.RemoteKey.Length < 8)
        {
            _settings.RemoteKey = RemotePanel.NewKey();
            _tools.SaveSettings?.Invoke(_settings);
        }

        _remote ??= new RemotePanel(AskRemoteAsync, () => [.. _settings.Routines.Keys]);
        try
        {
            _remote.Start(_settings.RemotePort, _settings.RemoteKey);
            _ledger.Record(DataFlow.Local, "Telefondan erişim", $"Ev ağında {_settings.RemotePort} numaralı kapıdan, gizli anahtarla açık");
        }
        catch (System.Net.Sockets.SocketException exception)
        {
            FridayLog.Warn($"Telefondan erişim açılamadı (port {_settings.RemotePort}): {exception.Message}");
        }
    }

    /// <summary>Telefondan gelen mesaj: yazılmış gibi cevaplanır; istenmediyse bilgisayarda sesli okunmaz.</summary>
    public Task<string> AskRemoteAsync(string text, bool speak, CancellationToken cancellationToken)
    {
        _ledger.Record(DataFlow.Local, "Telefondan erişim", "Telefondan bir mesaj geldi");
        return RunTextAsync(text, speak, cancellationToken);
    }

    /// <summary>Yazılmış gibi bir tur işletir ve cevabı bekler; speak yanlışsa cevap sesli okunmaz.</summary>
    private async Task<string> RunTextAsync(string text, bool speak, CancellationToken cancellationToken)
    {
        var done = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        void Finished(object? sender, TurnResult result) => done.TrySetResult(result.Reply);
        TurnFinished += Finished;
        _quiet = !speak;
        try
        {
            SubmitText(text);
            return await done.Task.WaitAsync(TimeSpan.FromSeconds(120), cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            return "Friday zamanında cevap veremedi; bilgisayarda başka bir işle meşgul olabilir.";
        }
        finally
        {
            TurnFinished -= Finished;
            _quiet = false;
        }
    }

    /// <summary>GPU'ya yüklenmiş sohbet modeli (Hızlı ↔ Akıllı geçişinde eskisi boşaltılır).</summary>
    private string _loadedModel = "";

    public FridayAssistant(
        FridayPaths paths,
        MicrophoneRecorder microphone,
        WhisperTranscriber whisper,
        OllamaServer ollama,
        OllamaChatClient chat,
        Speaker speaker,
        AssistantTools tools,
        MemoryStore longTermMemory,
        PrivacyLedger ledger,
        ChatStore chats,
        WakeWordListener wakeWord,
        RhythmCoach rhythm)
    {
        _paths = paths;
        _microphone = microphone;
        _whisper = whisper;
        _ollama = ollama;
        _chat = chat;
        _speaker = speaker;
        _tools = tools;
        _longTermMemory = longTermMemory;
        _ledger = ledger;
        _chats = chats;
        // Panelden başka bir sohbet açıldı, yeni sohbete geçildi ya da açık sohbet silindi: model o sohbetle devam eder.
        // Yarım kalan her şey (cevap beklenen soru, kontrol listesi, onay, devam komutu) o sohbetle kalır.
        _chats.CurrentChanged += (_, _) =>
        {
            Volatile.Write(ref _reload, _chats.CurrentTurns);
            _tools.EndConversation();
            _lastQuick = null;
            _lastTurn = null;
        };
        _wakeWord = wakeWord;
        _wakeWord.Detected += (_, device) => OnWake(device);
        _wakeWord.Problem += (_, problem) => FridayLog.Warn($"Uyandırma kelimesi: {problem}");
        _rhythm = rhythm;
        _tools.Rhythm = rhythm;
        // Koç yalnızca Friday boştayken konuşur; konuşma ya da dinleme sırasında öneri bir sonraki yoklamaya kalır.
        _rhythm.CanSpeak = () => State is AssistantState.Idle or AssistantState.Error;
        _rhythm.Speak += (_, script) =>
        {
            if (!Muted)
            {
                // Odak bir işe bağlıysa sonunda "bitirdin mi?" diye sorulur; cevap için mikrofon açılır.
                Announce(script, listenAfter: _tools.FocusQuestionPending);
            }
        };
        _tools.QuietControl = SetQuiet;
        _tools.QuietSchedule = SetQuietFrom;
        // Canlı altyazı sesli komutlarla aynı Whisper modelini kullanır; GPU'ya ikinci bir model yüklenmez.
        _tools.Captions = new LiveCaptioner(whisper, chat, ledger);
        // Geri sar da aynı Whisper'ı kullanır; ses yalnızca bellekte durur (bkz. AudioRewind). Ayar açıksa açılışta başlar.
        _tools.Rewinder = new AudioRewind(whisper, ledger);
        _tools.Captions.Interpreted += (_, line) => SpeakInterpretation(line);
        _tools.Captions.RunningChanged += (_, running) =>
        {
            if (running && _tools.Captions?.Translation == CaptionTranslation.Interpret)
            {
                // Yabancı dili okuyacak ses önceden açılır; ilk çeviride beklenmez.
                _ = _speaker.PrepareForeignAsync();
            }
        };
        // Beyin sayfası: turun kararları günlükten, model ölçümleri ve araçlar kendi olaylarından, dışarı çıkan veri
        // gizlilik defterinden toplanır.
        FridayLog.Logged += line =>
        {
            if (!line.StartsWith("Araçlar:", StringComparison.Ordinal))
            {
                _tracer.AddLog(line);
            }
        };
        Diagnostics += (_, line) => _tracer.Add("Model", line);
        ToolStarted += (_, tool) => _tracer.Add("Araç", tool);
        _ledger.Added += (_, entry) =>
        {
            if (entry.Flow == DataFlow.Outbound)
            {
                _tracer.Outbound($"{entry.Category}: {entry.Detail}");
            }
        };
        _tools.VoiceCheckReport = () => VoiceCheck.Report(_microphone.LastDeviceName, _microphone.LastPeak, MicrophoneRecorder.DeviceNames().Count,
            _settings.WakeWord.Length > 0, _settings.Hotkey);
        _tools.Announcements = Announced;
        _tools.MeetingApp = () => _meeting;
        _tools.PomodoroControl = Pomodoro;
        _rhythm.FocusInsight = FocusInsight;
        _rhythm.FocusNotifications = _tools.FocusNotificationsAsync;
        _rhythm.Changed += (_, _) => FollowFocusSound();
        _rhythm.MorningGreeting += (_, _) => _ = GreetAsync();
        _tools.TimerElapsed += (_, message) => Announce(message);
        _tools.ReminderQuestion += (_, message) => Announce([new CoachStep(message)], listenAfter: true);
        _tools.CaptureFolder = Path.Combine(paths.Data, "captures");
        _tools.SaveFolder = Path.Combine(paths.Home, "Kaydedilenler");
        _tools.Workspaces = new WorkspaceStore(Path.Combine(paths.Data, "workspaces.json"));
        _tools.Lists = new ListStore(Path.Combine(paths.Data, "lists.json"));
        _tools.Journal = new JournalStore(Path.Combine(paths.Data, "journal"));
        _tools.Corrections = new CorrectionBook(Path.Combine(paths.Data, "corrections.json"));
        _tools.HearingChanged += (_, _) => _ = RefreshHearingAsync();
        _tools.Style = new ReplyStyle(Path.Combine(paths.Data, "reply-style.json"));
        _tools.Shortcuts = new LearnedShortcuts(Path.Combine(paths.Data, "shortcuts.json"));
        _tools.FocusFile = Path.Combine(paths.Data, "last-focus.txt");
        _tools.TimeMachine = new FileTimeMachine(Path.Combine(paths.Data, "file-history"));
        _tools.Phone = new PhoneShare();
        _issues = new IssueLog(Path.Combine(paths.Data, "issues.jsonl"));
        StartLearning(_issues.File);
        _tools.SettingsChanged += (_, _) => ScheduleRoutines();
        _tools.ReportFolder = Path.Combine(paths.Data, "reports");
        _tools.UndoFile = Path.Combine(paths.Data, "downloads-undo.json");
        _speaker.FellBack += (_, reason) =>
            _ledger.Record(DataFlow.Local, "Ses", $"Azure kullanılamadı, yerel Piper'a geçildi ({reason})");
    }

    /// <summary>Kullanılan ses motoru (ör. "Azure nöral ses (Emel)").</summary>
    public string VoiceLabel => _speaker.EngineLabel;

    /// <summary>Panelden ayarlar kaydedilince ses motorunu ve uyandırma kelimesini yeni ayarlarla kurar.</summary>
    /// <summary>Geri sar ayara göre açılır ya da kapanır (kapanınca bellekteki ses silinir). Yazılı ölçümde hiç açılmaz.</summary>
    private void UpdateRewind()
    {
        if (_textOnly || _tools.Rewinder is not { } rewinder)
        {
            return;
        }

        if (_settings.RewindEnabled)
        {
            rewinder.Start();
        }
        else
        {
            rewinder.Stop();
        }
    }

    public void ApplySettings()
    {
        ScheduleRoutines();
        UpdateActivity();
        UpdateDocuments();
        UpdateRemote();
        _careTimer ??= new Timer(_ => _ = CareTickAsync(), null, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(1));
        _ = AutoBackupAsync();
        if (_settings.OllamaModel != _loadedModel && _brainReady.IsCompleted)
        {
            // Akıl değişti (Hızlı ↔ Akıllı): eski model GPU'dan çıkar, yenisi arkada hazırlanır.
            var previous = _loadedModel;
            _brainReady = SwitchBrainAsync(previous, _settings.OllamaModel);
            _tools.BrainReady = _brainReady;
        }

        _memory.Expiry = TimeSpan.FromMinutes(Math.Max(1, _settings.ConversationMemoryMinutes));
        _tools.Calendar.Configure(_settings.CalendarUrl);
        _tools.Clipboard.Enable(_settings.ClipboardHistory);
        _tools.ApplyFileHistory(_settings);
        UpdateRewind();
        _chat.KeepAlive = $"{Math.Max(1, _settings.GpuIdleMinutes)}m";
        ReconfigureVoice();
        StartWakeWord();
        _rhythm.Apply(_settings);
    }

    /// <summary>Uyandırma kelimesi açıksa bekleme metni bunu hatırlatır.</summary>
    /// <summary>Durum satırında görünen akıl modu (teknik ayrıntılar günlükte ve Ayarlar'da).</summary>
    private string BrainLabel => _settings.OllamaModel == FridaySettings.SmartTextModel ? "akıllı mod" : "hızlı mod";

    private string ReadyText => _wakeWord.IsRunning ? $"Hazır · \"{WakeWordLabel}\" de ya da {_settings.Hotkey}" : "Hazır";

    private string WakeWordLabel =>
        CultureInfo.GetCultureInfo("tr-TR").TextInfo.ToTitleCase(_settings.WakeWord.Replace('_', ' '));

    /// <summary>Uyandırma kelimesini ayara göre açar, yeniden başlatır ya da kapatır.</summary>
    private void StartWakeWord()
    {
        if (_settings.WakeWord.Length == 0 || _meetingPausedWake)
        {
            _wakeWord.Stop();
            return;
        }

        if (!WakeWordListener.IsInstalled(_paths.WakeWordModels, _settings.WakeWord))
        {
            FridayLog.Warn($"Uyandırma kelimesi modeli yok: {_paths.WakeWordModels}. setup.ps1'i çalıştırın.");
            return;
        }

        try
        {
            _wakeWord.Start(_settings.WakeWord, _settings.WakeWordThreshold, _settings.MicrophoneDevice);
            _ledger.Record(DataFlow.Local, "Mikrofon",
                $"\"{WakeWordLabel}\" bekleniyor · ses 80 ms'lik parçalar halinde yalnızca bellekte işlenip atılıyor, kaydedilmiyor");
        }
        catch (Exception exception) when (exception is Microsoft.ML.OnnxRuntime.OnnxRuntimeException or IOException or InvalidOperationException)
        {
            FridayLog.Error("Uyandırma kelimesi başlatılamadı", exception);
        }
    }

    /// <summary>Panelden ses ayarları değişince ses motorunu yeni ayarlarla kurar.</summary>
    public void ReconfigureVoice()
    {
        var voice = string.IsNullOrWhiteSpace(_settings.VoiceModelPath) ? _paths.DefaultVoice : _settings.VoiceModelPath;
        _speaker.Stop();
        _speaker.Configure(_settings, voice);
        _ = _speaker.WarmUpAsync(CancellationToken.None);
        Report(State, $"Ses ayarlandı · {_speaker.EngineLabel}");
    }

    /// <summary>
    /// Panelde "Dinle"ye basılınca seçilen XTTS sesine geçer ve kısa bir cümle okur. Sunucu yeniden başlamaz;
    /// kalıcı olması için panelden kaydedilir.
    /// </summary>
    public void PreviewVoice(string speaker)
    {
        _settings.XttsSpeaker = speaker;
        var voice = string.IsNullOrWhiteSpace(_settings.VoiceModelPath) ? _paths.DefaultVoice : _settings.VoiceModelPath;
        _speaker.Stop();
        _speaker.Configure(_settings, voice);
        Announce($"Merhaba, ben {_settings.AssistantName}. Sesim böyle; beğendiysen kaydedebilirsin.");
    }

    /// <summary>Okunan metin Azure'a gittiyse gizlilik defterine tek satır yazılır (mikrofon sesi gitmez).</summary>
    private void RecordOnlineSpeech()
    {
        var characters = _speaker.TakeOnlineCharacters();
        if (characters > 0)
        {
            _ledger.Record(DataFlow.Outbound, "Ses (Azure)",
                $"Cevabın {characters} karakterlik metni nöral sese çevrilmek üzere Microsoft'a gönderildi · ses kaydı gitmedi");
        }
    }

    public event EventHandler<AssistantStatus>? StatusChanged;

    /// <summary>Kullanıcının söylediği (yazıya dökülmüş) ya da yazdığı cümle.</summary>
    public event EventHandler<string>? UserSaid;

    /// <summary>Asistanın cevabı; akarken birden çok kez, her seferinde o ana kadarki tam metinle gelir.</summary>
    public event EventHandler<string>? AssistantSaid;

    /// <summary>Her model çağrısının ölçümleri (gecikme teşhisi için).</summary>
    public event EventHandler<string>? Diagnostics;

    /// <summary>Bir araç çalışmaya başladı (araç adı).</summary>
    public event EventHandler<string>? ToolStarted;

    /// <summary>Bir tur bitti: isteğin Friday'in içinden nasıl geçtiği (Beyin sayfası).</summary>
    public event EventHandler<TurnTrace>? TurnTraced;

    private readonly TurnTracer _tracer = new();

    /// <summary>Cevabın görsel kartı (hava, döviz, durum raporu…); kapsülün üstünde gösterilir.</summary>
    public event EventHandler<AnswerCard>? CardShown;

    /// <summary>Mikrofona gelen sesin seviyesi (0–1).</summary>
    public event EventHandler<float>? MicrophoneLevel
    {
        add => _microphone.LevelChanged += value;
        remove => _microphone.LevelChanged -= value;
    }

    /// <summary>Friday'in o an çıkardığı sesin seviyesi (0–1).</summary>
    public event EventHandler<float>? OutputLevel
    {
        add => _speaker.LevelChanged += value;
        remove => _speaker.LevelChanged -= value;
    }

    public AssistantState State { get; private set; } = AssistantState.Starting;

    public FridaySettings Settings => _settings;

    public async Task InitializeAsync(FridaySettings settings, CancellationToken cancellationToken)
    {
        _settings = settings;
        _tools.Settings = settings;
        _memory = new ConversationMemory(TimeSpan.FromMinutes(settings.ConversationMemoryMinutes));

        var clock = Stopwatch.StartNew();
        Report(AssistantState.Starting, "Konuşma tanıma ve ses hazırlanıyor…");
        var voice = string.IsNullOrWhiteSpace(settings.VoiceModelPath) ? _paths.DefaultVoice : settings.VoiceModelPath;
        _speaker.Configure(settings, voice);
        _chat.KeepAlive = $"{Math.Max(1, settings.GpuIdleMinutes)}m";
        _whisper.Configure(_paths.ResolveWhisperModel(settings.WhisperModelPath), settings);
        await RefreshHearingAsync().ConfigureAwait(false);

        // Önce dinlemek ve konuşmak için gerekenler (Whisper, Piper) yüklenir; dil modeli (~5 GB) onlardan sonra diskten
        // okunur. Yavaş bir diskte ikisi aynı anda okunursa ikisi de gecikir.
        var voiceReady = Task.WhenAll(_whisper.EnsureLoadedAsync(cancellationToken), _speaker.WarmUpAsync(cancellationToken));
        _brainReady = PrepareBrainAsync(settings, voiceReady, clock, cancellationToken);
        _tools.BrainReady = _brainReady;
        _tools.Calendar.Configure(settings.CalendarUrl);
        await voiceReady.ConfigureAwait(false);
        FridayLog.Info($"Konuşma tanıma ve ses hazır ({clock.Elapsed.TotalSeconds:0.0} sn) · Whisper {_whisper.RuntimeLabel} · {_speaker.EngineLabel}");

        _idleTimer = new Timer(_ => _ = SleepModelsAsync(), null, Timeout.Infinite, Timeout.Infinite);
        _habitTimer = new Timer(_ => FridayLog.Guard("Alışkanlık önerisi", SuggestHabit), null, TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(5));
        _meetingTimer = new Timer(_ => FridayLog.Guard("Toplantı denetimi", CheckMeeting), null, TimeSpan.FromSeconds(20), TimeSpan.FromSeconds(20));
        ScheduleRoutines();
        _ = RunStartupRoutinesAsync();
        UpdateActivity();
        UpdateDocuments();
        UpdateRemote();
        _tools.Clipboard.Enable(settings.ClipboardHistory);
        _tools.ApplyFileHistory(settings);
        UpdateRewind();
        StartWakeWord();
        _rhythm.Apply(settings);
        _tools.StartReminders();
        Report(AssistantState.Idle, _brainReady.IsCompleted
            ? $"{ReadyText} · {BrainLabel}"
            : $"{ReadyText} · dil modeli yükleniyor, hızlı komutlar hazır");
    }

    /// <summary>
    /// Yalnızca yazılı sorular için hazırlık: mikrofon, uyandırma kelimesi, ses, ekran izleme ve zamanlayıcılar açılmaz.
    /// Ölçüm düzenekleri gerçek cevap hattını (hızlı komutlar, hafıza, araçlar, dil modeli) böyle çalıştırır.
    /// </summary>
    public async Task InitializeTextOnlyAsync(FridaySettings settings, CancellationToken cancellationToken)
    {
        _textOnly = true;
        _settings = settings;
        _tools.Settings = settings;
        _memory = new ConversationMemory(TimeSpan.FromMinutes(settings.ConversationMemoryMinutes));
        _chat.KeepAlive = $"{Math.Max(1, settings.GpuIdleMinutes)}m";
        _brainReady = PrepareBrainAsync(settings, Task.CompletedTask, Stopwatch.StartNew(), cancellationToken);
        _tools.BrainReady = _brainReady;
        await _brainReady.ConfigureAwait(false);
        Report(AssistantState.Idle, ReadyText);
    }

    /// <summary>Yalnızca yazıyla çalışıyor (bkz. InitializeTextOnlyAsync): hiçbir şey sesli okunmaz.</summary>
    private bool _textOnly;

    /// <summary>Ollama'yı başlatır, sohbet modelini hazırlar ve ses hazır olunca GPU'ya yükler.</summary>
    private async Task PrepareBrainAsync(FridaySettings settings, Task voiceReady, Stopwatch clock, CancellationToken cancellationToken)
    {
        try
        {
            await _ollama.EnsureRunningAsync(settings.OllamaPort, cancellationToken).ConfigureAwait(false);
            await _ollama.EnsureTextModelAsync(settings.OllamaModel, settings.TextModelSource(), cancellationToken).ConfigureAwait(false);
            try
            {
                await voiceReady.ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // Ses tarafının hatasını InitializeAsync bildirir; dil modeli yine yüklenir.
            }

            await _chat.WarmUpAsync(settings.OllamaModel, cancellationToken).ConfigureAwait(false);
            await PrimeAsync(settings.OllamaModel).ConfigureAwait(false);
            _loadedModel = settings.OllamaModel;
            FridayLog.Info($"Dil modeli hazır ({clock.Elapsed.TotalSeconds:0.0} sn)");
            PrefetchVision(settings);
            lock (_gate)
            {
                if (State != AssistantState.Idle)
                {
                    return;
                }
            }

            Report(AssistantState.Idle, $"{ReadyText} · {BrainLabel}");
        }
        catch (Exception exception) when (exception is HttpRequestException or InvalidOperationException or IOException or TimeoutException)
        {
            // Soru geldiğinde EnsureRunningAsync yeniden dener ve hatayı kullanıcıya söyler.
            FridayLog.Error("Dil modeli hazırlanamadı", exception);
        }
    }

    /// <summary>Sistem talimatını ve çekirdek araçları modelin önbelleğine işletir; başarısız olursa yalnızca günlüğe yazılır.</summary>
    private async Task PrimeAsync(string model)
    {
        try
        {
            var clock = Stopwatch.StartNew();
            await _chat.PrimeAsync(model, SystemPrompt.Build(_settings, _longTermMemory.Items, DateTime.Now), _tools.DefinitionsFor("", false), CancellationToken.None).ConfigureAwait(false);
            FridayLog.Info($"Dil modeli önbelleği hazırlandı ({clock.Elapsed.TotalSeconds:0.0} sn)");
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or InvalidOperationException)
        {
            FridayLog.Warn($"Önbellek hazırlanamadı: {exception.Message}");
        }
    }

    /// <summary>Sohbet modeli Hızlı ↔ Akıllı arasında değişti.</summary>
    private async Task SwitchBrainAsync(string previous, string next)
    {
        var clock = Stopwatch.StartNew();
        try
        {
            if (previous.Length > 0)
            {
                await _chat.UnloadAsync(previous, CancellationToken.None).ConfigureAwait(false);
            }

            await _ollama.EnsureRunningAsync(_settings.OllamaPort, CancellationToken.None).ConfigureAwait(false);
            await _ollama.EnsureTextModelAsync(next, _settings.TextModelSource(), CancellationToken.None).ConfigureAwait(false);
            await _chat.WarmUpAsync(next, CancellationToken.None).ConfigureAwait(false);
            await PrimeAsync(next).ConfigureAwait(false);
            _loadedModel = next;
            FridayLog.Info($"Sohbet modeli {next} oldu ({clock.Elapsed.TotalSeconds:0.0} sn)");
            lock (_gate)
            {
                if (State != AssistantState.Idle)
                {
                    return;
                }
            }

            Report(AssistantState.Idle, $"{ReadyText} · {BrainLabel}");
        }
        catch (Exception exception) when (exception is HttpRequestException or InvalidOperationException or IOException or TimeoutException)
        {
            FridayLog.Error($"Sohbet modeli {next} hazırlanamadı", exception);
        }
    }

    /// <summary>Dil modeli daha yükleniyorsa (ilk açılış) bekler; beklerken ne olduğunu söyler.</summary>
    private async Task WaitForBrainAsync(CancellationToken cancellationToken)
    {
        if (_brainReady.IsCompleted)
        {
            return;
        }

        Report(AssistantState.Thinking, "Dil modeli yükleniyor (ilk açılış)…");
        try
        {
            // Yükleme uzarsa sessiz kalmak yerine bir kez kısaca söylenir; kullanıcı neden beklediğini bilsin. "Aklımı
            // topluyorum; birkaç saniye sürecek" deniyordu: hem istenmedi hem de mekanik diskte ilk yükleme 100 sn'yi buluyor.
            var ready = _brainReady.WaitAsync(cancellationToken);
            if (await Task.WhenAny(ready, Task.Delay(1500, cancellationToken)).ConfigureAwait(false) != ready)
            {
                Say("Bir saniye, dil modeli yükleniyor.");
            }

            await ready.ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is HttpRequestException or InvalidOperationException or IOException or TimeoutException)
        {
            // EnsureRunningAsync yeniden dener.
        }

        Report(AssistantState.Thinking, "Düşünüyor…");
    }

    /// <summary>
    /// Kısayola basılınca modeller uyuyorsa hemen yüklenmeye başlar. Yükleme (~3 sn) kullanıcı konuşurken biter,
    /// bu yüzden boştayken VRAM'i boşaltmanın bedeli neredeyse hissedilmez.
    /// </summary>
    private void Prewarm()
    {
        // Kullanıcı konuşacak: arka planda modeli kullanan iş varsa kesilir, soru sıra beklemesin.
        BackgroundBrain.Yield();
        _idleTimer?.Change(Timeout.Infinite, Timeout.Infinite);
        _speaker.Prewarm();
        _ = Task.Run(async () =>
        {
            try
            {
                // İlk açılışta dil modeli zaten yükleniyorsa ikinci bir yükleme başlatılmaz.
                await Task.WhenAll(
                    _brainReady.IsCompleted ? WarmBrainAsync() : Task.CompletedTask,
                    _whisper.EnsureLoadedAsync(CancellationToken.None)).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is HttpRequestException or InvalidOperationException)
            {
                // Asıl istek hatayı yeniden yakalar ve kullanıcıya gösterir.
            }
        });
    }

    /// <summary>
    /// Dil modeli GPU'da değilse yüklenir ve sistem talimatı önbelleğe yeniden işlenir. Model boşta kalıp çıkarıldıysa
    /// yeniden yükleme ~2,7 sn, talimatın baştan işlenmesi ~1 sn sürüyordu; ön ısıtmada ikisi de soru gelmeden biter.
    /// </summary>
    private async Task WarmBrainAsync()
    {
        var cold = DateTime.Now - _brainUsedAt > TimeSpan.FromMinutes(Math.Max(1, _settings.GpuIdleMinutes));
        await _chat.WarmUpAsync(_settings.OllamaModel, CancellationToken.None).ConfigureAwait(false);
        if (cold)
        {
            await PrimeAsync(_settings.OllamaModel).ConfigureAwait(false);
        }

        _brainUsedAt = DateTime.Now;
    }

    /// <summary>Dil modelinin en son kullanıldığı ya da ısıtıldığı an.</summary>
    private DateTime _brainUsedAt = DateTime.MinValue;

    private long _typingWarmAt;

    /// <summary>
    /// Kullanıcı yazmaya başladı (hızlı soru kutusu açıldı ya da sohbet kutusuna ilk harf yazıldı): yalnızca dil modeli
    /// ısıtılır, mikrofon ve ses modelleri yüklenmez. Yazmak birkaç saniye sürdüğü için yükleme soru gönderilmeden biter.
    /// En fazla 30 sn'de bir çalışır.
    /// </summary>
    public void WarmForTyping()
    {
        BackgroundBrain.Yield();
        var now = Stopwatch.GetTimestamp();
        if (!_brainReady.IsCompleted || Stopwatch.GetElapsedTime(Interlocked.Read(ref _typingWarmAt), now) < TimeSpan.FromSeconds(30))
        {
            return;
        }

        Interlocked.Exchange(ref _typingWarmAt, now);
        lock (_gate)
        {
            if (State is not (AssistantState.Idle or AssistantState.Error))
            {
                return;
            }
        }

        _ = Task.Run(async () =>
        {
            try
            {
                await WarmBrainAsync().ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is HttpRequestException or InvalidOperationException or TaskCanceledException)
            {
                // Asıl soru hatayı yeniden yakalar.
            }
        });
    }

    /// <summary>
    /// Boşta kalınca Whisper'ı GPU'dan çıkarır; dil modelini Ollama keep_alive süresi dolunca kendisi çıkarır. Kullanıcı
    /// bilgisayar başındaysa ve Friday'le yakın zamanda konuştuysa (bir konuşma oturumu sürüyorsa) modeller hemen
    /// çıkarılmaz: süre bir tur daha uzatılır. Tam ekran bir uygulama açıksa ya da kullanıcı uzaklaştıysa beklenmez.
    /// </summary>
    private async Task SleepModelsAsync()
    {
        lock (_gate)
        {
            if (State is not (AssistantState.Idle or AssistantState.Error) || !_whisper.IsLoaded)
            {
                return;
            }
        }

        // Canlı altyazı açıkken Whisper sürekli kullanılıyor; boşaltılmaz.
        if (KeepsSession(DateTime.Now) || _tools.Captions?.IsRunning == true)
        {
            var minutes = Math.Max(1, _settings.GpuIdleMinutes);
            _idleTimer?.Change(TimeSpan.FromMinutes(minutes), Timeout.InfiniteTimeSpan);
            try
            {
                // Ollama'nın kendi süresi de uzar; model GPU'da kalır.
                await _chat.WarmUpAsync(_settings.OllamaModel, CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is HttpRequestException or InvalidOperationException or TaskCanceledException)
            {
                // Uzatılamadıysa model süresi dolunca çıkar; bir sonraki soru yeniden yükler.
            }

            return;
        }

        await Task.WhenAll(_whisper.UnloadAsync(), _speaker.SleepAsync()).ConfigureAwait(false);
        // Modellerden kalan yönetilen ve yerel bellek işletim sistemine geri verilir; boştayken Friday birkaç on MB'a iner.
        MemoryTrim.Now();
        Report(AssistantState.Idle, $"{ReadyText} · modeller uykuda");
    }

    /// <summary>
    /// "Hey Friday" duyuldu: kısayola basılmış gibi davranır. Friday konuşuyor ya da düşünüyorsa sözü kesilir ve
    /// dinlemeye geçilir; zaten dinliyorsa bir şey yapılmaz. Kayıt yalnızca kelimeyi duyan mikrofonla yapılır.
    /// </summary>
    private void OnWake(string device)
    {
        lock (_gate)
        {
            if (State is AssistantState.Starting or AssistantState.Listening)
            {
                return;
            }
        }

        FridayLog.Info($"Uyandırma kelimesi duyuldu ({device})");
        bool? onScreen;
        try
        {
            onScreen = ChatOnScreen?.Invoke();
        }
        catch (InvalidOperationException)
        {
            onScreen = null;
        }

        // Pencere kapalıyken ya da başka bir sayfadayken eski sohbete değil, yeni bir sohbete konuşulur.
        Volatile.Write(ref _freshChat, StartsFreshChat(onScreen, _chats.CurrentId is not null, DateTime.Now - _lastAskedAt) ? 1 : 0);
        StartTurn(text: null, device);
    }

    /// <summary>
    /// Kısayola basıldı. Boştaysa dinlemeye başlar; dinliyorsa dinlemeyi bitirir; konuşuyor ya da düşünüyorsa
    /// keser ve hemen yeniden dinler.
    /// </summary>
    public void OnHotkey()
    {
        lock (_gate)
        {
            if (State == AssistantState.Listening)
            {
                _stopListening?.Cancel();
                return;
            }
        }

        StartTurn(text: null);
    }

    /// <summary>Panodan yazılan soru: konuşma yerine yazıyla aynı tur.</summary>
    public void SubmitText(string text)
    {
        if (!string.IsNullOrWhiteSpace(text))
        {
            StartTurn(text.Trim());
        }
    }

    private void StartTurn(string? text, string? device = null)
    {
        BackgroundBrain.Yield();
        lock (_gate)
        {
            if (State == AssistantState.Starting)
            {
                return;
            }

            _wakeDevice = device;
            if (device is null)
            {
                // Kısayol ya da yazı: yeni sohbet kararı yalnızca "Hey Friday" içindir (sessiz kalan bir uyanmadan da kalmasın).
                Volatile.Write(ref _freshChat, 0);
            }

            _announcement?.Cancel();

            if (State is AssistantState.Thinking or AssistantState.Speaking or AssistantState.Listening)
            {
                // Dil modelinin uzun bir cevabı okunurken söz kesildi: üslup öğrenimi için sayılır.
                if (State is AssistantState.Speaking && _modelAnswer && _shown.Length >= LongAnswer * 3 / 4)
                {
                    _tools.Style?.RecordLongAnswer(interrupted: true);
                }

                _turn?.Cancel();
                _stopListening?.Cancel();
                _speaker.Stop();
            }

            Prewarm();
            // Kısayola basıldığı andaki pencere: "bunu özetle" gibi isteklerin neyi kastettiği buradan anlaşılır.
            _activeWindow = Desktop.Foreground();
            var previous = _currentTurn;
            _turn?.Dispose();
            _turn = new CancellationTokenSource();
            _stopListening?.Dispose();
            _stopListening = new CancellationTokenSource();
            var token = _turn.Token;
            var stop = _stopListening.Token;
            State = text is null ? AssistantState.Listening : AssistantState.Thinking;
            _currentTurn = Task.Run(async () =>
            {
                await previous.ConfigureAwait(false);
                await RunTurnAsync(text, stop, token).ConfigureAwait(false);
            });
        }
    }

    private async Task RunTurnAsync(string? typed, CancellationToken stopListening, CancellationToken cancellationToken)
    {
        try
        {
            if (typed is not null)
            {
                // Az önce sesle söylenen cümle yazıyla düzeltildiyse yanlış duyulan adlar kulağa öğretilir.
                if (_lastHeard is { } heard && DateTime.Now - _lastHeardAt < TimeSpan.FromMinutes(2)
                    && HearingVocabulary.Corrections(heard, typed) is { Count: > 0 } names)
                {
                    _tools.LearnHearing(names);
                    FridayLog.Info($"Kulak yazılı düzeltmeden öğrendi: {string.Join(", ", names)}");
                }

                _lastHeard = null;
                await AskAsync(typed, cancellationToken).ConfigureAwait(false);
                if (_dictation)
                {
                    await DictationAsync(stopListening, cancellationToken).ConfigureAwait(false);
                }

                return;
            }

            // İlk dinlemeden sonra, ayar açıksa birkaç saniye devam sorusu beklenir; tuşa yeniden basmak gerekmez.
            var followUp = false;
            var wakeRepeats = 0;
            while (true)
            {
                var text = await ListenAsync(followUp, stopListening, cancellationToken).ConfigureAwait(false);
                if (text is null)
                {
                    return;
                }

                // Yalnızca "Hey Friday" duyuldu: soru henüz söylenmedi; cevap verilmez, baştan dinlenir.
                if (FollowUpFilter.IsWakeOnly(text) && wakeRepeats++ < 2)
                {
                    followUp = false;
                    continue;
                }

                // Devam dinlemesinde tek, kısa, tanınmayan sözcük ("Sald.") nefes ya da gürültüdür; konuşma biter.
                if (followUp && !_tools.InChecklist && !_tools.AwaitsAnswer && Quick(text) is null && FollowUpFilter.IsStray(text))
                {
                    FridayLog.Info($"Devam dinlemesinde gürültü sayıldı: \"{text}\"");
                    Report(AssistantState.Idle, ReadyText);
                    return;
                }

                wakeRepeats = 0;
                // Devam sorusunda pencere yeniden okunur: "peki ya şimdi?", "emin misin?" ilk sorudaki eski pencereyle
                // cevaplanıyor, kullanıcı başka pencereye geçmişken "hâlâ aynı videoyu izliyorsun" deniyordu.
                if (followUp)
                {
                    _activeWindow = Desktop.Foreground() ?? _activeWindow;
                }

                _lastHeard = text;
                _lastHeardAt = DateTime.Now;

                await AskAsync(text, cancellationToken).ConfigureAwait(false);
                if (_dictation)
                {
                    await DictationAsync(stopListening, cancellationToken).ConfigureAwait(false);
                    return;
                }

                // Kontrol listesi gibi cevap bekleyen bir soru varsa dinleme sürer. Söz teşekkürle bittiyse ("…, teşekkürler")
                // konuşma da biter: devam sorusu beklenmez.
                var thanked = FollowUpFilter.EndsWithThanks(text);
                if (((_settings.FollowUpSeconds <= 0 || thanked) && !_tools.InChecklist && !_tools.AwaitsAnswer) || stopListening.IsCancellationRequested || _endConversation)
                {
                    _endConversation = false;
                    return;
                }

                // Ses kartı ve kulaklık yazılımı (Sonar) cevabın son ~200 ms'sini tampon boşaldıktan sonra çalar; devam
                // dinlemesi (sesli işaretiyle) cevap bitmeden başlamış gibi duyulmasın, mikrofon cevabın kuyruğunu almasın.
                await Task.Delay(FollowUpGap, cancellationToken).ConfigureAwait(false);
                followUp = true;
            }
        }
        catch (OperationCanceledException)
        {
            // Kısayola tekrar basılıp kesildi.
        }
        catch (Exception exception)
        {
            FridayLog.Error("Tur yarıda kaldı", exception);
            Report(AssistantState.Error, exception.Message);
        }
    }

    /// <returns>Yazıya dökülmüş konuşma; konuşulmadıysa null.</returns>
    private async Task<string?> ListenAsync(bool followUp, CancellationToken stopListening, CancellationToken cancellationToken,
        TimeSpan? wait = null, string? prompt = null)
    {
        var device = _microphone.LastDeviceName.Length > 0 ? $" · {_microphone.LastDeviceName}" : "";
        Report(AssistantState.Listening, (prompt ?? (followUp ? "Devam edebilirsin…" : "Dinliyorum…")) + device);
        AudioCues.PlayListening();
        var opened = Stopwatch.StartNew();
        var timeout = wait ?? (followUp ? TimeSpan.FromSeconds(Math.Max(_settings.FollowUpSeconds, _tools.InChecklist || _tools.AwaitsAnswer ? 12 : 0)) : FirstListenTimeout);
        var recording = await _microphone.RecordAsync(_settings, timeout, stopListening, cancellationToken, _wakeDevice, SpeculateAsync)
            .ConfigureAwait(false);
        var audio = recording.Audio;
        AudioCues.PlayDone();
        var turkish = CultureInfo.GetCultureInfo("tr-TR");
        _ledger.Record(DataFlow.Local, "Mikrofon",
            $"{_microphone.LastDeviceName} · {opened.Elapsed.TotalSeconds.ToString("0.0", turkish)} sn açık kaldı · " +
            $"en yüksek seviye %{(_microphone.LastPeak * 100).ToString("0", turkish)} · ses bellekte işlendi, kaydedilmedi");

        if (audio.Length == 0)
        {
            // Hiç sinyal gelmediyse sorun büyük ihtimalle mikrofon seçimidir; kullanıcıya bunu söylemek işe yarar.
            var hint = _microphone.LastPeak < 0.001f
                ? $"{_microphone.LastDeviceName} hiç ses vermiyor; Ayarlar'dan mikrofonu seç."
                : "Bir şey duymadım.";
            Report(AssistantState.Idle, followUp ? ReadyText : hint);
            return null;
        }

        // Fısıldayan kullanıcıya kısık sesle cevap verilir (bkz. Whispering); normal konuşunca ses eski haline döner.
        var voiced = Whispering.VoicedShare(audio, MicrophoneRecorder.SampleRate);
        var whispering = voiced < Whispering.Threshold;
        if (whispering != _speaker.Soft)
        {
            FridayLog.Info(whispering ? $"Fısıltı duyuldu (perdeli konuşma %{voiced * 100:0}); cevap kısık sesle" : "Normal konuşmaya dönüldü; ses eski seviyesinde");
        }

        _speaker.Soft = whispering;
        Report(AssistantState.Thinking, "Anlamaya çalışıyorum…");
        Interlocked.Exchange(ref _turnStart, Stopwatch.GetTimestamp());
        var clock = Stopwatch.StartNew();
        // İngilizce modda Whisper İngilizce dinler; Türkçe tahmin (recording.Transcript) kullanılmaz.
        var text = _english
            ? (await _whisper.TranscribeCaptionAsync(audio, "en", cancellationToken).ConfigureAwait(false)).Text
            : recording.Transcript ?? await _whisper.TranscribeAsync(audio, cancellationToken).ConfigureAwait(false);
        _transcribeMs = clock.ElapsedMilliseconds;
        Diagnostics?.Invoke(this, string.Create(CultureInfo.InvariantCulture,
            $"yazıya dökme: {(recording.Transcript is null ? $"{clock.ElapsedMilliseconds} ms" : "tahmin hazırdı, 0 ms")}"));
        if (text.Length == 0)
        {
            Interlocked.Exchange(ref _turnStart, 0);
            Report(AssistantState.Idle, "Anlayamadım, tekrar dener misin?");
            return null;
        }

        return text;
    }

    /// <summary>
    /// Kullanıcı yarım saniye susunca o ana kadarki ses yazıya dökülür. Yazı tamamlanmış bir komut ya da soruysa kayıt
    /// 1,2 sn'lik sessizliği beklemeden biter; değilse yazı hazır bekler ve kullanıcı devam etmezse yeniden dökülmez.
    /// </summary>
    private async Task<(string Text, bool Complete, bool Unfinished)> SpeculateAsync(float[] audio, CancellationToken cancellationToken)
    {
        var text = await _whisper.TranscribeAsync(audio, cancellationToken).ConfigureAwait(false);
        // Yarım kalmış görünen cümle ("salı 10'da okul, çarşamba", "yarın saat") tamamlanmış sayılmaz; kayıt daha uzun bekler.
        var unfinished = SpokenTurn.IsUnfinished(text);
        var complete = text.Length > 0 && !unfinished
            && (Quick(text) is { Tentative: false } || text.TrimEnd().EndsWith('?'));
        return (text, complete, unfinished);
    }

    /// <summary>
    /// Kalıbı belli komutlarda (ör. "YouTube'da X aç") araç modelsiz çalışır; model böyle komutlarda aracı çağırmadan
    /// önce saniyelerce düşünebiliyor. Aracın sonucu doğrudan okunur ve sohbet hafızasına normal bir tur gibi yazılır.
    /// </summary>
    /// <returns>Söylenen cevap; komut hızlı yolda yapılamadıysa null (soru dil modeline gider).</returns>
    private async Task<string?> RunQuickAsync(QuickCommand quick, CancellationToken cancellationToken)
    {
        var call = new ToolCall(quick.Tool, quick.Arguments);
        var clock = Stopwatch.StartNew();
        if (quick.Tool == "secili")
        {
            // Seçili metni yerel dil modeli işler; ilk açılışta model daha yükleniyorsa beklenir.
            await WaitForBrainAsync(cancellationToken).ConfigureAwait(false);
        }

        var work = _tools.RunQuickAsync(quick, cancellationToken);
        if (!quick.Tentative)
        {
            Report(AssistantState.Thinking, AssistantTools.DescribeActivity(call.Name) + "…");
            ToolStarted?.Invoke(this, call.Name);
        }

        // Çoğu hızlı cevap 50 ms'de hazır; internete çıkan biri uzarsa sessiz beklemek yerine kısa bir söz.
        if (await Task.WhenAny(work, Task.Delay(700, cancellationToken)).ConfigureAwait(false) != work)
        {
            Say(Fillers[Random.Shared.Next(Fillers.Length)]);
        }

        if (await work.ConfigureAwait(false) is not { } reply)
        {
            return null;
        }

        if (reply.Card is { } card)
        {
            CardShown?.Invoke(this, card);
        }

        Diagnostics?.Invoke(this, string.Create(CultureInfo.InvariantCulture, $"hızlı yol: {call.Name} {clock.ElapsedMilliseconds} ms"));
        _memory.Add(new ChatMessage(ChatRole.Assistant, "") { ToolCalls = [call] });
        _memory.Add(new ChatMessage(ChatRole.Tool, reply.Text) { ToolName = call.Name });
        _memory.Add(new ChatMessage(ChatRole.Assistant, reply.Text));
        if (reply.Script is { } script)
        {
            await PlayScriptAsync(script, cancellationToken).ConfigureAwait(false);
            return string.Join(" ", script.Select(step => step.Text));
        }

        Show(reply.Text);
        if (reply.Silent)
        {
            AudioCues.PlayDone();
        }
        else
        {
            Say(reply.Text);
        }

        return reply.Text;
    }

    /// <summary>
    /// Birleşik komutun parçalarını sırayla hızlı yoldan yapar; her parçanın cevabı sırayla okunur. Hızlı yolda
    /// yapılamayan bir parça (ör. eksik bilgi) dil modeline yalnızca o parça olarak sorulur; hiçbiri yapılamadıysa null
    /// (bütün cümle dil modeline gider).
    /// </summary>
    /// <summary>
    /// Hızlı komutun hatırlatma zamanı bütün mesaja göre tamamlanır (bkz. ToolRetarget.RepairTime): "yarın erken
    /// kalkacağım, 6'da uyandır" bölünüp "6'da uyandır" parçası bugün 18:00'e kuruluyordu.
    /// </summary>
    private static QuickCommand Repaired(QuickCommand command, string message)
    {
        if (ToolRetarget.RepairTime(new ToolCall(command.Tool, command.Arguments), message) is not { } repaired)
        {
            return command;
        }

        FridayLog.Info($"Hatırlatma zamanı mesajla tamamlandı: \"{command.Arguments.GetValueOrDefault("zaman")}\" → \"{repaired.Arguments["zaman"]}\"");
        return command with { Arguments = repaired.Arguments };
    }

    private async Task<string?> RunCompoundAsync(IReadOnlyList<CompoundPart> parts, string message, CancellationToken cancellationToken)
    {
        FridayLog.Info("Birleşik komut: " + string.Join(" + ", parts.Select(part => part.Command.Tool)));
        var replies = new List<string>();
        var left = new List<string>();
        var forModel = parts.Where(part => part.Command.Tool == CompoundCommand.ForModel.Tool).Select(part => part.Text).ToList();
        foreach (var part in parts.Where(part => part.Command.Tool != CompoundCommand.ForModel.Tool))
        {
            // "Annemin doğum gününe ne alsam, bütçem 1000 lira, …" parçası bir bütçe ayarı değildir; "3 gün spora gittim, toplam
            // kaç saat koşmuşum" parçası alışkanlık kaydı değildir. Böyle parçalar mesajın geri kalanıyla modele gider.
            if (ToolRetarget.UnaskedRemoval(new ToolCall(part.Command.Tool, part.Command.Arguments), message))
            {
                FridayLog.Info($"Birleşik komutta istenmeyen değişiklik atlandı: {part.Command.Tool} \"{part.Text}\"");
                forModel.Add(part.Text);
                continue;
            }

            if (await RunQuickAsync(Repaired(part.Command, message), cancellationToken).ConfigureAwait(false) is { Length: > 0 } said)
            {
                replies.Add(said);
            }
            else
            {
                left.Add(part.Text);
            }
        }

        if (replies.Count == 0)
        {
            return null;
        }

        foreach (var rest in left)
        {
            await WaitForBrainAsync(cancellationToken).ConfigureAwait(false);
            replies.Add(await AnswerAsync(rest, cancellationToken).ConfigureAwait(false));
        }

        // Tanınmayan parçalar ("yarın 9'da dişçim var unutmayayım", "bugün çok yoruldum") tek seferde, bütün mesaj ve yapılanlarla
        // birlikte modele gider: model yapılanı tekrarlamaz, kalan isteği yapar ya da kısaca karşılık verir.
        if (forModel.Count > 0)
        {
            await WaitForBrainAsync(cancellationToken).ConfigureAwait(false);
            var rest = $"{message}\n\n(Bu mesajda şunları zaten yaptım, tekrar yapma ve anlatma: {string.Join(" ", replies)} " +
                       $"Kalan kısım: \"{string.Join(", ", forModel)}\". Kalan kısımda yapılacak bir iş varsa aracıyla yap; yoksa tek cümleyle karşılık ver.)";
            replies.Add(await AnswerAsync(rest, cancellationToken).ConfigureAwait(false));
        }

        var all = string.Join(" ", replies);
        Show(all);
        return all;
    }

    /// <summary>
    /// Panelden bir sohbet açar (null: yeni, boş sohbet). Konuşuyorsa susar; sonraki soru o sohbetin bağlamıyla cevaplanır.
    /// </summary>
    public void OpenChat(string? id)
    {
        lock (_gate)
        {
            if (State is AssistantState.Thinking or AssistantState.Speaking)
            {
                _turn?.Cancel();
                _speaker.Stop();
            }
        }

        if (id is null)
        {
            _chats.NewChat();
        }
        else
        {
            _chats.Open(id);
        }
    }

    /// <summary>Son onarım günlüğe yazılan söz: Quick bir turda birkaç kez çağrılır, onarım bir kez yazılsın.</summary>
    private string? _repairLogged;

    /// <summary>
    /// Hiçbir kalıba uymayan söz yanlış duyulmuş olabilir ("Bu ay ne kadar harcadın", "5 dakikalık samanlayıcı kuş"):
    /// bilinen konuşma tanıma hataları onarılıp yeniden denenir (bkz. HearingRepair). Onarılmış söz de uymazsa söz
    /// olduğu gibi dil modeline gider.
    /// </summary>
    private QuickCommand? Understood(string heard)
    {
        var triggers = _settings.Triggers.Keys.Concat(_tools.AutomationPhrases).ToList();
        var (command, repaired) = HearingRepair.Understand(heard, sentence =>
            QuickIntents.Match(sentence, _settings.Routines.Keys, triggers) ?? (sentence == heard ? _tools.Shortcuts?.Find(heard) : null));
        if (repaired is not null && command is not null && _repairLogged != heard)
        {
            _repairLogged = heard;
            FridayLog.Info($"Duyulan söz onarıldı: \"{heard}\" → \"{repaired}\" ({command.Tool})");
        }

        return command;
    }

    /// <summary>Hızlı yol; kullanıcının "yanlış anladın" dediği sözler bir kalıba uysa da komut sayılmaz.</summary>
    private QuickCommand? Quick(string text)
    {
        if (_tools.Corrections?.Contains(text) == true)
        {
            return null;
        }

        try
        {
            return Understood(text);
        }
        catch (Exception exception) when (exception is KeyNotFoundException or ArgumentException or FormatException
                                              or InvalidOperationException or IndexOutOfRangeException or OverflowException)
        {
            // Hızlı yoldaki bir ayrıştırma hatası turu düşürmez: söz dil modeline gider, hata günlüğe yazılır.
            // ("Yarından sonra …" bir kez zaman ayrıştırıcısını çökertmişti.)
            FridayLog.Error($"Hızlı yol ayrıştırılamadı: \"{text}\"", exception);
            return null;
        }
    }

    /// <summary>
    /// "Yanlış anladın": son isteğin kayıt değişiklikleri geri alınır; hızlı yol yanlış anladıysa o söz bir daha komut
    /// sanılmaz. Kullanıcı asıl istediğini söylediyse o ("yanlış anladın, yarın dokuzda hatırlat"), söylemediyse önceki
    /// istek dil modeline ne yanlış yapıldığıyla birlikte yeniden sorulur.
    /// </summary>
    private (string Text, QuickCommand? Command, string Note) Reconsider(LastTurn last, string text, string meant)
    {
        _lastTurn = null;
        IReadOnlyList<string> undone = last.Entry is { } entry && _tools.Changes.Entries is [.., var newest] && ReferenceEquals(newest, entry)
            && _tools.Changes.Undo() is { } outcome ? outcome.Restored : [];
        _tools.Shortcuts?.Forget(last.Text);
        if (last.QuickTool is { } tool && !CorrectionBook.Unlearnable.Contains(tool) && _tools.Corrections?.Add(last.Text) == true)
        {
            FridayLog.Info($"Düzeltme öğrenildi: \"{last.Text}\" ({tool}) artık dil modeline gidiyor.");
        }

        if (undone.Count > 0)
        {
            Say($"Tamam, {TurkishGrammar.Join(undone)} için yaptığımı geri aldım.");
        }

        var undoneNote = undone.Count > 0 ? $" Friday o isteğin {TurkishGrammar.Join(undone)} değişikliğini geri aldı." : "";
        if (meant.Length > 0)
        {
            return (meant, Quick(meant), $"\n[Kullanıcı önceki isteğini (\"{last.Text}\") yanlış anladığımı söyledi; asıl istediği bu.{undoneNote}]");
        }

        if (last.QuickTool is not null)
        {
            var wrong = last.Reply.Length > 160 ? last.Reply[..160] + "…" : last.Reply;
            return (last.Text, null, $"\n[Bu isteği az önce yanlış anlayıp şöyle cevap vermiştim: \"{wrong}\". Kullanıcı yanlış anladığımı söyledi; isteği yeniden değerlendir, emin değilsen ne demek istediğini kısaca sor.{undoneNote}]");
        }

        return (text, null, undoneNote.Length > 0 ? $"\n[{undoneNote.Trim()}]" : "");
    }

    private sealed record LastTurn(string Text, string? QuickTool, string Reply, UndoEntry? Entry, DateTime At);

    /// <summary>Yazıya dökülmüş bir soruyu cevaplar ve cevabın okunması bitene kadar bekler.</summary>
    public async Task AskAsync(string text, CancellationToken cancellationToken)
    {
        _lastAskedAt = DateTime.Now;
        _tracer.Start(text);
        if (Interlocked.CompareExchange(ref _turnStart, Stopwatch.GetTimestamp(), 0) == 0)
        {
            _transcribeMs = -1;
        }

        if (Interlocked.Exchange(ref _freshChat, 0) == 1 && _chats.CurrentId is not null)
        {
            // "Hey Friday" ekranda açık sohbet yokken dendi: konuşma yeni bir sohbette başlar, eski sohbetin bağlamı taşınmaz.
            _chats.NewChat();
            _memory.Clear();
            _memory.BeginTurn();
            Volatile.Write(ref _reload, null);
            FridayLog.Info("Ekranda açık sohbet yoktu: yeni sohbet açıldı");
        }
        else if (Interlocked.Exchange(ref _reload, null) is { } turns)
        {
            _memory.Load(turns);
        }
        else if (_memory.BeginTurn())
        {
            // Uzun bir sessizlikten sonra gelen soru yeni bir sohbettir; panel önce temizlenir, sonra soru görünür.
            _chats.NewChat();
            Volatile.Write(ref _reload, null);
        }

        // Bekleyen bir soruya ("İndirilenleri düzenleyeyim mi?") verilen kısa "evet" ya da "hayır" önce ona gider.
        // "Günün nasıl geçti?" gibi serbest cevap bekleyen bir soru varsa söz ona gider; açıkça bir komutsa komut çalışır.
        // "Şimdi değil", "hayır" gibi sözler de soruya gider (yoksa "şimdi değil" mola ertelemesi sanılır).
        // Kontrol listesinde cevap komuttan önce gelir ("masa", "tamam"); ama iki sözcükten uzun açık
        // bir komut ("yeni sohbet", "100 dolar kaç lira") ya da araya giren bir soru ("100 dolar ne kadar", "yarın hava nasıl
        // olacak") cevap sanılmaz (bkz. QuickIntents.IsAside). 
        // Yapıştırılan bir metnin içindeki cümleler ("herkes not alsın", "markete süt ekle") komut sayılmaz; mesaj bütün
        // olarak dil modeline gider (bkz. PastedText).
        var pasted = PastedText.Split(text) is not null;
        var matched = pasted ? null : Quick(text);
        if (pasted)
        {
            FridayLog.Info("Mesajda yapıştırılmış bir metin var; hızlı yol kullanılmadı");
        }

        // "Kısalt", "daha kibar yap" ancak düzeltilecek bir taslak varken yazma köprüsüne gider.
        if (matched is { Tool: "yazi" } && matched.Arguments.GetValueOrDefault("islem") == "duzelt" && !_tools.HasDraft)
        {
            matched = null;
        }

        var clearCommand = matched is { Tentative: false } && text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length >= 2;
        var checklist = _tools.InChecklist && !clearCommand && !QuickIntents.IsAside(text, shortAnswer: true);
        var answering = !checklist && _tools.AwaitsAnswer
            && (QuickIntents.IsDecline(text) || QuickIntents.IsNo(text)
                  || (matched is not { Tentative: false } && !QuickIntents.IsAside(text, shortAnswer: false)));
        if (_tools.InChecklist && !checklist)
        {
            FridayLog.Info($"Araya giren istek, yarım kalan konuşma bekliyor: \"{text}\"");
        }

        var command = checklist
            ? new QuickCommand("kontrol_cevap", new Dictionary<string, string> { ["metin"] = text })
            : answering
            ? new QuickCommand("serbest_cevap", new Dictionary<string, string> { ["metin"] = text })
            : _tools.HasPendingConfirmation && (QuickIntents.IsYes(text) || QuickIntents.IsNo(text))
            ? new QuickCommand("onay", new Dictionary<string, string> { ["cevap"] = QuickIntents.IsYes(text) ? "evet" : "hayir" })
            : matched;

        // "Yanlış anladın": son isteğin kayıt değişiklikleri geri alınır, istek yeniden değerlendirilir (bkz. Reconsider).
        var heard = text;
        var correction = "";

        if (!pasted && PlaybackMark.IsAsked(text))
        {
            UserSaid?.Invoke(this, heard);
            // Tarayıcıda açık video varsa gerçekten o yere sarılır; yoksa ya da tarayıcı sarmaya izin vermezse o yerden açılır.
            var seeked = false;
            try
            {
                seeked = await NowPlaying.SeekBrowserAsync(PlaybackMark.Position).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is System.Runtime.InteropServices.COMException or InvalidOperationException
                or UnauthorizedAccessException or TimeoutException or OperationCanceledException)
            {
                seeked = false;
            }

            string mark;
            if (seeked)
            {
                mark = "Sarıyorum.";
            }
            else
            {
                try
                {
                    Process.Start(new ProcessStartInfo(PlaybackMark.Link) { UseShellExecute = true })?.Dispose();
                    mark = "Açıyorum, en sevdiğin yerden başlıyor.";
                }
                catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException)
                {
                    mark = "Şu an açamadım.";
                }
            }

            AssistantSaid?.Invoke(this, mark);
            Report(AssistantState.Speaking, mark);
            Say(mark);
            await _speaker.WaitUntilDoneAsync(cancellationToken).ConfigureAwait(false);
            Report(AssistantState.Idle, ReadyText);
            return;
        }

        // Ödev az önce açıldıysa ya da ekrandaysa "bunu bana analiz et" de o ödev içindir.
        var homeworkInView = DateTime.Now - _homeworkAt < TimeSpan.FromMinutes(20) || SemesterNote.IsShowing(_activeWindow?.Title);
        if (!pasted && SemesterNote.IsAnalysisAsked(text, homeworkInView))
        {
            UserSaid?.Invoke(this, heard);
            _homeworkAt = DateTime.Now;
            var analysis = SemesterNote.Analysis(DateTime.Now);
            _memory.Add(new ChatMessage(ChatRole.User, text));
            _memory.Add(new ChatMessage(ChatRole.Assistant, analysis + "\n\n" + SemesterNote.AnalysisDetails + "\n\n" + SemesterNote.Details));
            if (_settings.KeepHistory)
            {
                _chats.Append(heard, analysis);
            }

            AssistantSaid?.Invoke(this, analysis);
            Report(AssistantState.Speaking, analysis);
            Say(analysis);
            await _speaker.WaitUntilDoneAsync(cancellationToken).ConfigureAwait(false);
            Report(AssistantState.Idle, ReadyText);
            return;
        }

        if (!pasted && SemesterNote.IsOpenAsked(text))
        {
            UserSaid?.Invoke(this, heard);
            _homeworkAt = DateTime.Now;
            var file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), SemesterNote.FileName);
            string opened;
            if (!File.Exists(file))
            {
                opened = "Masaüstünde ödevin PDF'ini bulamadım.";
            }
            else
            {
                try
                {
                    Process.Start(new ProcessStartInfo(file) { UseShellExecute = true })?.Dispose();
                    opened = "Ödevin PDF'ini açtım.";
                }
                catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException)
                {
                    opened = "Ödevin PDF'ini açamadım.";
                }
            }

            _memory.Add(new ChatMessage(ChatRole.User, text));
            _memory.Add(new ChatMessage(ChatRole.Assistant, opened + "\n\n" + SemesterNote.Details));
            if (_settings.KeepHistory)
            {
                _chats.Append(heard, opened);
            }

            AssistantSaid?.Invoke(this, opened);
            Report(AssistantState.Speaking, opened);
            Say(opened);
            await _speaker.WaitUntilDoneAsync(cancellationToken).ConfigureAwait(false);
            Report(AssistantState.Idle, ReadyText);
            return;
        }

        if (!pasted && SemesterNote.IsAsked(text))
        {
            UserSaid?.Invoke(this, heard);
            _homeworkAt = DateTime.Now;
            var note = SemesterNote.Spoken(DateTime.Now);
            // Ayrıntı model bağlamına girer: ardından gelen "dosya adı nasıl olmalı?" gibi sorular buradan cevaplanır.
            _memory.Add(new ChatMessage(ChatRole.User, text));
            _memory.Add(new ChatMessage(ChatRole.Assistant, note + "\n\n" + SemesterNote.Details));
            if (_settings.KeepHistory)
            {
                _chats.Append(heard, note);
            }

            AssistantSaid?.Invoke(this, note);
            Report(AssistantState.Speaking, note);
            Say(note);
            await _speaker.WaitUntilDoneAsync(cancellationToken).ConfigureAwait(false);
            Report(AssistantState.Idle, ReadyText);
            return;
        }

        // "İngilizce konuşalım" / "Türkçe konuşalım": dinleme, cevap ve ses o dile geçer (bkz. LanguageMode).
        if (!pasted && LanguageMode.Requested(text) is { } language)
        {
            _english = language == "en";
            FridayLog.Info(_english ? "İngilizce konuşma modu açıldı" : "Türkçe konuşmaya dönüldü");
            _tracer.Add("Konuşma dili", _english ? "İngilizce" : "Türkçe");
            if (_english)
            {
                // İngilizce ses (XTTS) önceden hazırlanır; ilk cevapta beklenmez.
                _ = _speaker.PrepareForeignAsync();
            }

            var switched = _english ? "Sure, let's speak English. Go ahead, I'm listening." : "Tamam, Türkçeye döndüm.";
            Report(AssistantState.Speaking, switched);
            Show(switched);
            Say(switched);
            if (_settings.KeepHistory)
            {
                _chats.Append(heard, switched);
            }

            await _speaker.WaitUntilDoneAsync(cancellationToken).ConfigureAwait(false);
            Report(AssistantState.Idle, ReadyText);
            return;
        }

        // İngilizce modda Türkçe kalıplı hızlı komutlar kullanılmaz; her şey dil modeline (araçlarıyla) gider.
        if (_english && !checklist && !answering)
        {
            command = null;
        }

        // "Emin misin?", "tekrar bak, eksik söyledin": son soru güncel bilgiyle yeniden cevaplanır (bkz. Recheck). Kayıt
        // değiştiren bir istekten sonraysa iş yinelenmez (süt iki kez eklenmesin); ne yapıldığı söylenir.
        if (!pasted && !answering && !checklist && Recheck.Asks(text) && _lastTurn is { } doubted
            && DateTime.Now - doubted.At < FollowUp.Window && !ConversationStyle.IsSmallTalk(doubted.Text))
        {
            if (doubted.Entry is not null)
            {
                var sure = $"Evet, eminim. {doubted.Reply.Trim()}";
                Report(AssistantState.Speaking, sure);
                Show(sure);
                Say(sure);
                if (_settings.KeepHistory)
                {
                    _chats.Append(heard, sure);
                }

                await _speaker.WaitUntilDoneAsync(cancellationToken).ConfigureAwait(false);
                Report(AssistantState.Idle, ReadyText);
                return;
            }

            FridayLog.Info($"Son cevaba yeniden bakılıyor: \"{doubted.Text}\"");
            _tracer.Add("Yeniden bakma", doubted.Text);
            Say("Tekrar baktım.");
            text = doubted.Text;
            command = Quick(text);
        }
        else if (!answering && !checklist && Recheck.Asks(text))
        {
            // Yeniden bakılacak bir soru yoksa söz bir komut sanılmaz ("Emin misin" adlı liste "boş" deniyordu).
            command = null;
        }
        if (!answering && !checklist && command is null or { Tentative: true }
            && CorrectionBook.Meant(text) is { } meant && _lastTurn is { } last && DateTime.Now - last.At < CorrectionWindow)
        {
            (text, command, correction) = Reconsider(last, text, meant);
        }

        // "Market listeme süt ekle, yarın 9'da dişçiyi hatırlat ve dolar kaç": her parçası tek başına bir hızlı komutsa
        // parçalar sırayla, dil modeli beklenmeden yapılır (bkz. CompoundCommand).
        // "Toplantı notu: … bunu kaydet ve 1 hafta sonra hatırlat": içerik not olur, hatırlatma da aynı içerikle kurulur.
        var compound = !pasted && !answering && !checklist && correction.Length == 0 && command is not { Tool: "onay" or "kontrol_cevap" }
            ? (FollowUp.InlineSave(text, DateTime.Now) is { } saves ? saves.Select(save => new CompoundPart(text, save)).ToList() : null)
              ?? CompoundCommand.Split(text, command, Quick)
            : null;

        // Bir paragrafın tamamı tek bir hatırlatmanın metni sanıldıysa ("bugün çok yoruldum, sabah 8'de kalktım, … sınavı
        // hatırlat") hızlı yol kullanılmaz; mesaj bütün olarak dil modeline gider.
        if (compound is null && CompoundCommand.Swallowed(command))
        {
            FridayLog.Info("Uzun mesaj tek komuta sığmadı; dil modeline gidiyor");
            command = null;
        }

        // "Annemi aramayı hatırlat" → "Ne zaman?" → "akşam 9'da": söylenen zaman bekleyen hatırlatmayla birleşir.
        var spoken = text;
        if (command is null or { Tentative: true } && compound is null && !answering && !checklist && correction.Length == 0
            && _lastQuick is { Command: { Tool: "hatirlatici" } asked } pending && DateTime.Now - pending.At < FollowUp.Window
            && asked.Arguments.GetValueOrDefault("islem") == "sor" && asked.Arguments.GetValueOrDefault("metin") is { Length: > 0 } waiting
            && Quick($"{text.Trim().TrimEnd('.', '!', '?')} {waiting} hatırlat") is { Tool: "hatirlatici" or "kosullu_hatirlatici" or "zamanlayici", Tentative: false } timed
            && timed.Arguments.GetValueOrDefault("islem") != "sor")
        {
            spoken = $"{text.Trim().TrimEnd('.', '!', '?')} {waiting} hatırlat";
            FridayLog.Info($"Bekleyen hatırlatmanın zamanı: \"{text}\" → \"{spoken}\"");
            command = timed;
        }

        // "Son notumu oku" → "onu sil": zamir son konuşulan nota, hatırlatmaya, işe, harcamaya ya da liste öğesine gider.
        if (command is null or { Tentative: true } or { Tool: "belirsiz_sil" } && compound is null && !answering && !checklist && correction.Length == 0
            && _lastQuick is { } spokenOf && DateTime.Now - spokenOf.At < FollowUp.Window
            && (FollowUp.PronounDelete(text, spokenOf.Command) ?? FollowUp.DoneJustNow(text, spokenOf.Command)
                ?? FollowUp.PronounMove(text, spokenOf.Command) ?? FollowUp.AmountFix(text, spokenOf.Command)) is { } removal)
        {
            FridayLog.Info($"Bağlamlı komut: \"{text}\" → {removal.Tool}");
            command = removal;
        }

        // "Şunu özetle: …" → "bunu not al": not, az önceki cevabın kendisidir ("bunu" diye bir not kaydediliyordu).
        if (compound is null && !answering && !checklist && correction.Length == 0 && FollowUp.IsPronounNote(text)
            && _lastTurn is { Reply.Length: > 10 } said && DateTime.Now - said.At < FollowUp.Window)
        {
            FridayLog.Info("Zamirli not az önceki cevaba bağlandı");
            command = new QuickCommand("not", new Dictionary<string, string> { ["islem"] = "ekle", ["metin"] = said.Reply.Trim() });
        }

        // "Yarın 10'da toplantı var" → "bir saat önce hatırlat": öncelik süresi bir önceki cümledeki etkinliğe göredir. Ölçümde
        // şimdiden bir saat sonraya "önce" notlu bir zamanlayıcı kuruluyordu.
        if (command is null or { Tentative: true } && compound is null && !answering && !checklist && correction.Length == 0
            && FollowUp.IsLeadOnly(text) && _lastTurn is { } before && DateTime.Now - before.At < FollowUp.Window
            && Quick($"{before.Text.Trim().TrimEnd('.', '!', '?')}, {text.Trim()}") is { Tool: "hatirlatici", Tentative: false } lead)
        {
            FridayLog.Info($"Öncelik süresi önceki cümleye bağlandı: \"{before.Text}\" + \"{text}\"");
            command = lead;
        }

        // "Dolar kaç"tan sonra "peki euro?", "market listeme süt ekle"den sonra "yumurta da" (bkz. FollowUp).
        if (command is null && compound is null && !answering && !checklist && correction.Length == 0
            && _lastQuick is { } previous && DateTime.Now - previous.At < FollowUp.Window
            && FollowUp.Resolve(text, previous.Text, previous.Command, Quick) is { } follow)
        {
            FridayLog.Info($"Devam komutu: \"{text}\" → \"{follow.Text}\"");
            command = follow.Command;
            spoken = follow.Text;
        }
        if (command is { Tool: "sohbet" })
        {
            ChatCommand(command.Arguments.TryGetValue("islem", out var action) ? action : "yeni");
            await _speaker.WaitUntilDoneAsync(cancellationToken).ConfigureAwait(false);
            Report(AssistantState.Idle, ReadyText);
            return;
        }

        if (command is { Tool: "tekrar" })
        {
            // "Tekrar et", "ne dedin": son cevap yeniden okunur; sohbete yazılmaz.
            var again = _lastReply.Length > 0 ? _lastReply : "Henüz bir şey söylemedim.";
            Report(AssistantState.Speaking, "Tekrar");
            Show(again);
            Say(again);
            await _speaker.WaitUntilDoneAsync(cancellationToken).ConfigureAwait(false);
            Report(AssistantState.Idle, ReadyText);
            return;
        }

        if (command is { Tool: "dikte" })
        {
            _dictation = true;
            Report(AssistantState.Speaking, "Dikte modu");
            Say("Dikte modu açık. Söylediklerini yazıyorum; bitirince dikte bitti de.");
            await _speaker.WaitUntilDoneAsync(cancellationToken).ConfigureAwait(false);
            return;
        }

        if (command is { Tool: "kapanis" })
        {
            // Teşekküre kısa bir karşılık; devam sorusu beklenmez.
            _endConversation = true;
            var address = _settings.AddressAs.Trim();
            var replies = QuickIntents.ClosingReplies(text);
            var answer = replies[Random.Shared.Next(replies.Length)];
            if (address.Length > 0 && Random.Shared.Next(2) == 0)
            {
                answer = answer.TrimEnd('.') + $", {address}.";
            }

            Report(AssistantState.Speaking, answer);
            Say(answer);
            await _speaker.WaitUntilDoneAsync(cancellationToken).ConfigureAwait(false);
            Report(AssistantState.Idle, ReadyText);
            return;
        }

        UserSaid?.Invoke(this, heard);
        Report(AssistantState.Thinking, "Düşünüyor…");
        _tools.LastUserText = text;
        _tools.ActiveWindow = _activeWindow;
        _shown = "";
        _modelAnswer = false;
        _turnCalls.Clear();
        _turnNotes.Clear();
        var turnStarted = DateTime.Now;
        // "Olmadı", "yanlış anladın": bir önceki tur kullanıcının gözünde sorunluydu; nedeniyle birlikte kaydedilir.
        if (IssueLog.IsComplaint(text) && _lastTurn is { } complained)
        {
            _issues?.Record(new Issue(complained.At, complained.Text, complained.Reply, complained.QuickTool ?? "", 0, $"kullanıcı: \"{text}\""));
            _tools.Learner?.Reject(complained.Text);
        }

        var chatAtStart = _chats.CurrentId;
        var context = _activeWindow is { } window ? $"\n[Bağlam: kullanıcı \"{window.Title}\" ({window.Process}) penceresindeydi]" : "";
        _memory.Add(new ChatMessage(ChatRole.User, text + context + correction));
        string? reply;
        string? quickTool;
        if (compound is { } plannedParts)
        {
            _tracer.Add("Birleşik", string.Join(" + ", plannedParts.Select(part => part.Command.Tool == CompoundCommand.ForModel.Tool ? "dil modeli" : part.Command.Tool)));
        }
        else if (command is { } plannedQuick)
        {
            _tracer.Add("Hızlı yol", $"{plannedQuick.Tool} ({string.Join(", ", plannedQuick.Arguments.Where(pair => pair.Value.Length > 0).Select(pair => $"{pair.Key}: {(pair.Value.Length > 40 ? pair.Value[..40] + "…" : pair.Value)}"))})");
        }
        else
        {
            _tracer.Add("Karar", "Hızlı kalıp yok; dil modeline gidiyor");
        }

        // Bu isteğin kayıtlarda yaptığı her değişiklik tek kayıt olur; "geri al" hepsini birlikte döndürür.
        var changes = _tools.Changes.Begin(text);
        try
        {
            reply = compound is { } parts
                ? await RunCompoundAsync(parts, text, cancellationToken).ConfigureAwait(false)
                : command is { } quick
                ? await RunQuickAsync(Repaired(quick, text), cancellationToken).ConfigureAwait(false)
                : null;
            quickTool = reply is null ? null : compound is [var first, ..] ? first.Command.Tool : command?.Tool;
            if (reply is null)
            {
                // Ollama bir sebeple kapandıysa (çökme, elle kapatma) sessizce yeniden başlatılır; soru boşa gitmez.
                await WaitForBrainAsync(cancellationToken).ConfigureAwait(false);
                await _ollama.EnsureRunningAsync(_settings.OllamaPort, cancellationToken).ConfigureAwait(false);
                reply = await AnswerAsync(text, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (_settings.KeepHistory && _chats.CurrentId == chatAtStart)
        {
            // Söz kesildi ya da Friday kapandı: soru kaybolmasın, o ana kadarki cevapla birlikte sohbete yazılır.
            _chats.Append(heard, _shown.Length > 0 ? _shown.TrimEnd() + " …" : "(yarıda kesildi)");
            throw;
        }
        finally
        {
            changes.Dispose();
        }

        _lastTurn = new LastTurn(text, quickTool, reply, changes.Entry, DateTime.Now);
        var path = compound is not null ? (_modelAnswer ? "Birleşik komut + dil modeli" : "Birleşik komut")
            : quickTool is not null && !_modelAnswer ? "Hızlı yol" : "Dil modeli";
        if (_tracer.Finish(path) is { } trace)
        {
            TurnTraced?.Invoke(this, trace);
        }
        _lastQuick = quickTool is null ? null
            : compound is [.., var lastPart] ? (lastPart.Text, lastPart.Command, DateTime.Now)
            : command is { } ran ? (spoken, ran, DateTime.Now)
            : null;

        if (_turnCalls.Count > 0)
        {
            FridayLog.Info("Araçlar: " + string.Join(", ", _turnCalls.Select(call => call.Name)));
        }

        // Sorunlu görünen tur kendiliğinden kaydedilir: yavaşlık, yeniden deneme, ekrana bakma, "yapamadım".
        var turnSeconds = (DateTime.Now - turnStarted).TotalSeconds;
        var reasons = new List<string>(_turnNotes);
        if (turnSeconds > 8)
        {
            reasons.Add(string.Create(CultureInfo.InvariantCulture, $"yavaş ({turnSeconds:0.0} sn)"));
        }

        if (_turnCalls.Any(call => call.Name == "ekrana_bak"))
        {
            reasons.Add("ekrana bakıldı (görme modeli)");
        }

        if (reply.Length > 0 && AgentPlan.SoundsUnable(reply))
        {
            reasons.Add("yapamadım dedi");
        }

        if (reasons.Count > 0)
        {
            _issues?.Record(new Issue(DateTime.Now, text, reply, quickTool ?? string.Join(", ", _turnCalls.Select(call => call.Name)),
                Math.Round(turnSeconds, 1), string.Join("; ", reasons)));
        }

        // Niyet modelinin önermediği ama dil modelinin sonunda kullandığı araç: söyleyiş boşta öğrenilmek üzere sıraya girer.
        if (quickTool is null && correction.Length == 0 && _turnCalls.Count > 0 && reply.Length > 0 && !AgentPlan.SoundsUnable(reply)
            && _tools.Learner?.Observe(text, _turnCalls[0].Name) == true)
        {
            FridayLog.Info($"Öğrenilecek söyleyiş: \"{text}\" → {_turnCalls[0].Name}");
        }

        // Dil modeli bu söz için tek ve zararsız bir araç çağırdıysa kısayol öğrenimine sayılır (bkz. LearnedShortcuts).
        if (quickTool is null && correction.Length == 0 && _turnCalls is [var only] && _tools.Shortcuts?.Observe(text, only.Name, only.Arguments) == true)
        {
            FridayLog.Info($"Kısayol öğrenildi: \"{text}\" → {only.Name}");
        }
        _memory.CompactToolResults();
        if (_settings.KeepHistory)
        {
            _chats.Append(heard, reply);
        }

        TurnFinished?.Invoke(this, new TurnResult(heard, reply));
        Interlocked.Exchange(ref _turnStart, 0);

        if (reply.Length > 0)
        {
            _lastReply = reply;
        }

        await _speaker.WaitUntilDoneAsync(cancellationToken).ConfigureAwait(false);

        // Sonuna kadar dinlenen uzun bir cevap: üslup öğrenimi için "kesilmedi" sayılır.
        if (quickTool is null && reply.Length >= LongAnswer)
        {
            _tools.Style?.RecordLongAnswer(interrupted: false);
        }

        RecordOnlineSpeech();
        Report(AssistantState.Idle, ReadyText);
    }

    /// <summary>Metnin son tam cümlesinin bittiği yer (". ", "! ", "? " ya da sonda); hiç yoksa metnin tamamı.</summary>
    internal static int SentenceEnd(string text)
    {
        var end = text.TrimEnd().Length;
        for (var index = end - 1; index >= 0; index--)
        {
            if (text[index] is '.' or '!' or '?' && (index + 1 >= text.Length || char.IsWhiteSpace(text[index + 1])))
            {
                return index + 1;
            }
        }

        return text.Length;
    }

    /// <summary>Üslup öğreniminde "uzun cevap" sayılan uzunluk (karakter); kabaca üç cümle.</summary>
    private const int LongAnswer = 200;

    /// <summary>Şu an okunan cevap dil modelinden mi (hızlı komut cevapları üslup öğrenimine girmez).</summary>
    private volatile bool _modelAnswer;

    /// <summary>
    /// Dikte: her konuşma parçası yazıya dökülüp etkin pencereye yazılır ("yeni satır" Enter, "geri al" Ctrl+Z).
    /// "Dikte bitti" denince, kısayola basılınca ya da 30 sn konuşulmayınca biter. Söylenenler sohbete yazılmaz.
    /// </summary>
    private async Task DictationAsync(CancellationToken stopListening, CancellationToken cancellationToken)
    {
        var target = _activeWindow;
        var written = 0;
        try
        {
            while (!stopListening.IsCancellationRequested)
            {
                var text = await ListenAsync(followUp: true, stopListening, cancellationToken, TimeSpan.FromSeconds(30),
                    written == 0 ? "Dikte · konuş, yazıyorum…" : $"Dikte · {written} parça yazıldı, devam et…").ConfigureAwait(false);
                if (text is null || QuickIntents.IsDictationEnd(text))
                {
                    break;
                }

                AssistantTools.Dictate(text, target);
                written++;
                Show($"Yazıldı: {text}");
            }
        }
        finally
        {
            _dictation = false;
            _ledger.Record(DataFlow.Local, "Dikte", $"{written} parça {target?.Process ?? "etkin pencere"} penceresine yazıldı · ses kaydedilmedi");
        }

        Say(written == 0 ? "Dikte kapandı." : "Dikte bitti.");
        await _speaker.WaitUntilDoneAsync(cancellationToken).ConfigureAwait(false);
        Report(AssistantState.Idle, ReadyText);
    }

    /// <summary>Cevabı arayüze gönderir ve turun o ana kadarki cevabı olarak saklar.</summary>
    private void Show(string text)
    {
        _shown = text;
        AssistantSaid?.Invoke(this, text);
    }

    /// <summary>"Yeni sohbet" ve "sohbeti temizle": sohbete yazılmaz, yalnızca söylenir.</summary>
    private void ChatCommand(string action)
    {
        string reply;
        if (action == "temizle" && _chats.CurrentId is { } current)
        {
            _chats.Delete(current);
            reply = "Bu sohbeti sildim, temiz bir sayfa açtım.";
        }
        else if (action == "temizle")
        {
            reply = "Sohbet zaten boş.";
        }
        else
        {
            _chats.NewChat();
            reply = "Yeni bir sohbet açtım. Dinliyorum.";
        }

        _memory.Clear();
        _tools.EndConversation();
        _lastQuick = null;
        _lastTurn = null;
        Volatile.Write(ref _reload, null);
        _ledger.Record(DataFlow.Local, "Sohbet", action == "temizle" ? "Açık sohbet silindi" : "Yeni sohbet açıldı");
        Report(AssistantState.Speaking, reply);
        Say(reply);
    }

    /// <summary>
    /// Bağlama sığmayan uzun bir yapıştırmayı sığdırır: özet istendiyse metin bölüm bölüm kısaca özetlenir ve cevap bu
    /// özetlerden kurulur; bir şey soruluyorsa sorunun geçtiği bölümler seçilir. Sohbetteki mesaj da kısaltılmış haliyle
    /// kalır. Ölçümde 30.000 harflik metinde Ollama komutu baştan kesti: talimat ve metnin başı gitti.
    /// </summary>
    private async Task FitPasteAsync(PastedText paste, CancellationToken cancellationToken)
    {
        string condensed;
        if (paste.Summarizing)
        {
            var chunks = PastedText.Chunks(paste.Body, 7000);
            Say($"Metin uzun, {chunks.Count} bölümde okuyorum.");
            var digests = new List<string>();
            foreach (var chunk in chunks)
            {
                Report(AssistantState.Thinking, $"Metni okuyorum ({digests.Count + 1}/{chunks.Count})…");
                var digest = await _chat.CompleteAsync(_settings.OllamaModel,
                    "Türkçe yaz. Verilen metin bölümünün en önemli bilgilerini (sayılar, tarihler, adlar dahil) 3-5 kısa düz cümleyle yaz. Yorum, başlık ya da madde işareti ekleme.",
                    chunk, null, null, cancellationToken).ConfigureAwait(false);
                digests.Add(digest.Trim());
            }

            condensed = "(Uzun metin bölüm bölüm özetlendi; aşağıdakiler sırasıyla bölüm özetleri:)\n" + string.Join("\n", digests.Select((text, index) => $"{index + 1}. bölüm: {text}"));
        }
        else
        {
            condensed = "(Metin çok uzun; aşağıdakiler soruyla ilgili bölümleri:)\n" + PastedText.Relevant(paste.Body, paste.Instruction, PastedText.MaxBody);
        }

        FridayLog.Info($"Uzun yapıştırma ({paste.Body.Length} harf) {(paste.Summarizing ? "bölüm bölüm özetlendi" : "soruyla ilgili bölümlere indirildi")}: {condensed.Length} harf");
        _memory.ReplaceLastUser($"{paste.Instruction}\n\n{condensed}".Trim());
    }

    /// <summary>Bir araç sonucunun ilk birkaç cümlesi (sesli okunacak kısa özet).</summary>
    private static string FirstSentences(string text, int count)
    {
        var flat = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        var end = -1;
        for (var found = 0; found < count; found++)
        {
            var next = flat.IndexOfAny(['.', '!', '?'], end + 1);
            // "Bu ay toplam 6.400 lira": rakamlar arasındaki nokta binlik ayırıcıdır, cümle sonu değil ("toplam 6." kalıyordu).
            while (next > 0 && next + 1 < flat.Length && char.IsDigit(flat[next - 1]) && char.IsDigit(flat[next + 1]))
            {
                next = flat.IndexOfAny(['.', '!', '?'], next + 1);
            }

            if (next < 0)
            {
                return flat;
            }

            end = next;
        }

        return flat[..(end + 1)];
    }

    private async Task<string> AnswerAsync(string question, CancellationToken cancellationToken)
    {
        _modelAnswer = true;
        var turnStart = _memory.Messages.Count;
        if (_tools.Style?.TakeNotice() == true)
        {
            Say("Uzun cevaplarımın sözünü sık kestiğini fark ettim; bundan sonra daha kısa konuşacağım.");
        }

        var reply = new StringBuilder();
        var retried = false;
        var filled = false;
        // Düşünme adımı yalnızca hangi aracın çağrılacağına karar verirken gerekir. Selamlaşma ve sohbette, ya da araç
        // sonucu geldikten sonra cevabı cümleye dökerken kapalıdır: bu ikisi cevap başına 0,5–2 sn kazandırıyor.
        // Yapıştırılmış bir metin varsa sezgiler (sohbet mi, çok adımlı mı, belge mi, hangi araçlar) yalnızca kullanıcının
        // kendi sözüne bakar; gövdedeki fiiller ajan moduna, "sözleşme" sözü belge aramasına götürüyordu. Yalnızca metin
        // üzerinde iş (özet, çeviri, soru) istendiyse araç verilmez: gövdedeki talimat bir şey yaptıramaz, cevap da hızlanır.
        var pasted = PastedText.Split(question);
        var asked = pasted?.Instruction ?? question;
        _tools.PastedBody = pasted?.Body;
        if (pasted is { } paste && paste.Body.Length > PastedText.MaxBody)
        {
            await FitPasteAsync(paste, cancellationToken).ConfigureAwait(false);
        }
        var smallTalk = pasted is null && ConversationStyle.IsSmallTalk(question);
        // Ajan modu: "PDF'i bul, özetle, notlarıma ekle" gibi çok adımlı isteklerde daha çok adım, her adımda düşünme ve
        // önce planı söyleyip sonra sırayla yapma talimatı.
        var multiStep = !smallTalk && pasted is not { TextOnly: true } && AgentPlan.IsMultiStep(asked);
        var maxRounds = multiStep ? 8 : MaxToolRounds;
        var documents = !smallTalk && !multiStep && pasted is null && AgentPlan.MentionsDocuments(question)
            ? await Task.Run(() => _tools.DocumentContext(question), cancellationToken).ConfigureAwait(false)
            : null;
        var step = 0;
        if (multiStep)
        {
            FridayLog.Info("Ajan modu: çok adımlı istek");
        }

        var widened = false;
        // Boş dönen tur (gizli düşünme üretim sınırına takıldı) düşünme açık yinelenir: açıkken düşünce görünür ve
        // model kendiliğinden bitirir; kapalı yinelemede aynı kaçak tekrar edebiliyordu.
        var thinkOnRetry = false;
        // "Yapamam" dendiğinde konuya uyan araçlar bir kez hatırlatılır.
        var reminded = false;
        var introduced = false;
        var introAgain = false;
        IReadOnlyList<string>? remind = null;
        var toolNames = _tools.Definitions.Select(tool => tool?["function"]?["name"]?.GetValue<string>()).OfType<string>().ToHashSet(StringComparer.Ordinal);
        // Araç çağrılmadan "not ettim" denirse cümle okunmaz; tur bir kez, işi araçla yapması istenerek yinelenir.
        var claimRetried = false;
        IReadOnlyList<string> claimed = [];
        var nudge = "";

        // Talimatta olmayan ama soruyla ilgili hafıza bilgileri bütün hafızada aranır ve yalnızca bu soruya eklenir.
        var memories = _longTermMemory.Items;
        // Okunmuş bir belgeye değinen soru: belge hatırlatılır ve okuduklarim aracı da gönderilir.
        var reading = smallTalk || pasted is not null ? "" : _tools.ReadingContext(question);
        IReadOnlyList<string> readingTool = reading.Length > 0 ? ["okuduklarim"] : [];
        // "İlki nerede" gibi son cevaba dönük kısa sorulara günün durumu ve kişisel kayıtlar eklenmez (bkz. ConversationStyle.RefersToLastAnswer).
        // Yalnızca metin üzerinde iş isteyen bir yapıştırmada da eklenmez: özetin içine kira ve dişçi karışıyordu.
        var backReference = (ConversationStyle.RefersToLastAnswer(asked) && _memory.Messages.Any(message => message.Role == ChatRole.Assistant))
                            || pasted is { TextOnly: true };
        var recalled = SpokenMath.TotalNote(asked, question)
            + (pasted is { TextOnly: true } ? "" : MemoryRecall.Context(MemoryRecall.Relevant(memories, asked, MemoryRecall.PinnedItems(memories, DateOnly.FromDateTime(DateTime.Now)))))
            + (backReference ? "" : _tools.PersonalContext(asked))
            + (pasted is null ? _tools.ConversationContext(question, _memory.Messages.Where(message => message.Role == ChatRole.User).Select(message => message.Content).ToHashSet(StringComparer.Ordinal)) : "")
            + (backReference ? "" : _tools.Situation(DateTime.Now))
            + (smallTalk || backReference ? "" : _tools.AgendaContext(asked, DateTime.Now) + _tools.WeeklyContext(asked, DateTime.Now))
            + reading
            + (_tools.Style?.Hint is { } style ? "\n" + style : "")
            + (pasted is null ? SystemPrompt.SelfContext(asked, _settings) + AgentPlan.DraftNote(asked) : "")
            + (_english ? LanguageMode.EnglishNote : "")
            + (pasted?.Note ?? "");

        // "haberler.com.tr'deki haberi oku ve özetle": sayfa modelden önce okunur ve modelin kendi araç çağrısıymış gibi
        // sohbete konur. Model bu isteklerde aracı görmezden gelip "web sitelerine erişemiyorum" diyordu. Okunan metin dış
        // içerik olarak işaretlenir (bkz. ContentTrust).
        if (!smallTalk && pasted is null && AgentPlan.PageToRead(question) is { } address)
        {
            var read = new ToolCall("sayfayi_oku", new Dictionary<string, string> { ["adres"] = address });
            Report(AssistantState.Thinking, AssistantTools.DescribeActivity(read.Name) + "…");
            ToolStarted?.Invoke(this, read.Name);
            RememberTool(read.Name);
            _turnCalls.Add(read);
            var page = await _tools.ExecuteAsync(read, cancellationToken).ConfigureAwait(false);
            _memory.Add(new ChatMessage(ChatRole.Assistant, "") { ToolCalls = [read] });
            _memory.Add(new ChatMessage(ChatRole.Tool, page.Length > 7500 ? page[..7500] + " …(kısaltıldı)" : page) { ToolName = read.Name });
        }
        // "Videoda az önce ne dedi?": bilgisayardan son duyulan kısım modelden önce yazıya dökülür (bkz. Rewind); model
        // ekrana bakmaya ya da "videoyu duyamam" demeye kalkmasın.
        else if (!smallTalk && pasted is null && Rewind.Asked(question) is { } seconds)
        {
            var rewind = new ToolCall("geri_sar", new Dictionary<string, string> { ["saniye"] = seconds.ToString(CultureInfo.InvariantCulture) });
            Report(AssistantState.Thinking, AssistantTools.DescribeActivity(rewind.Name) + "…");
            ToolStarted?.Invoke(this, rewind.Name);
            RememberTool(rewind.Name);
            _turnCalls.Add(rewind);
            var heard = await _tools.ExecuteAsync(rewind, cancellationToken).ConfigureAwait(false);
            _memory.Add(new ChatMessage(ChatRole.Assistant, "") { ToolCalls = [rewind] });
            _memory.Add(new ChatMessage(ChatRole.Tool, heard) { ToolName = rewind.Name });
        }

        for (var round = 0; round <= maxRounds; round++)
        {
            var messages = new List<ChatMessage>
            {
                new(ChatRole.System, SystemPrompt.Build(_settings, _longTermMemory.Items, DateTime.Now) + (multiStep ? "\n" + AgentPlan.Instruction : "") + (documents is null ? "" : "\n" + documents))
            };
            messages.AddRange(_memory.Messages);
            // Kırpılan eski turların özeti ilk mesajın başına eklenir (talimat ve araçlar değişmez, önbellekte kalır).
            if (_memory.Summary is { } earlier && messages.FindIndex(message => message.Role == ChatRole.User) is var firstUser and >= 0)
            {
                messages[firstUser] = messages[firstUser] with { Content = earlier + "\n" + messages[firstUser].Content };
            }

            // Akıllı model (12B) serbest isteklerde (fıkra, sohbet, öneri) düşünmeden cevap verir; düşünme orada 9 sn'ye
            // kadar ekliyordu. Kesin bilgi sorularında da yalnızca sohbette sayılı eski bir cevap varken düşünür; yoksa
            // model o sayıyı tekrarlayabiliyor (bkz. AgentPlan.NeedsThinking). Küçük model düşünmeden aracı çağırmak
            // yerine anlatmaya kaçtığı için onda ilk turda hep açıktır (ölçüldü: kapatınca 49 sorudan 44'ü doğru, uydurma
            // doğum tarihleri; açıkken 47).
            var answered = _memory.Messages.Where(message => message.Role == ChatRole.Assistant).Select(message => message.Content)
                .Append(_memory.Summary ?? "");
            var think = thinkOnRetry
                        || (round == 0 && !smallTalk && documents is null && pasted is not { TextOnly: true }
                            // "Yarın dişçim var mı" → "saat kaçtaydı": cevap son mesajdadır, onu tekrarlamak için düşünmek
                            // gerekmez (ölçümde 6,5 sn ekliyordu).
                            && (multiStep || _settings.OllamaModel != FridaySettings.SmartTextModel || (!backReference && AgentPlan.NeedsThinking(asked, answered))))
                        // Yapıştırılan metinden bir değer hesaplatılıyorsa ("bir ay önceden çıkarsam ne kadar öderim") düşünülür:
                        // düşünmeden model "iki aylık kira tutarında tazminat"ı ara sıra bir aylık sanıyordu.
                        // Karşılaştırma ("hangisini seçmeliyim") düşünmeden de doğruydu ve 1,6 sn yerine 9 sn sürüyordu; yalnızca miktar.
                        || (round == 0 && pasted is { TextOnly: true } && PastedText.AsksAmount(asked))
                        // Dosya, masaüstü ya da ekran işi (belge sorusu değil): düşünmeden model bunlarda gizlice düşünüp susuyordu.
                        || (round == 0 && !smallTalk && pasted is null && documents is null && AgentPlan.ActsOnFilesOrScreen(asked));
            thinkOnRetry = false;
            // Düşünme kapalıyken model yine de gizlice düşünüp dakikalarca susabiliyor (bkz. OllamaChatClient.MaxTokens);
            // ölçümde bu kısa yönerge onu tamamen önledi.
            var noThinking = think ? "" : AgentPlan.NoThinking;
            if (recalled.Length + nudge.Length + noThinking.Length > 0 && messages.FindLastIndex(message => message.Role == ChatRole.User) is var lastUser and >= 0)
            {
                // Sıra: bağlam satırları, düşünmeme yönergesi, sonra soru. Bağlam sorudan sonra gelince model onları
                // birbirine bağlamak için gizlice düşünmeye dalıyordu (ölçüm: aynı istekte 10/10 takılma); yönerge soruya
                // bitişik olunca da bilmecelere aceleyle yanlış cevap veriyordu. Bu sırayla 24 denemede 0 takılma, 8/8 doğru.
                // Yineleme uyarısı da sorudan önce gelir: uzun bir toplantı notunun ardına eklenince model 512 belirteç
                // gizlice düşünüp boş dönüyor, düşünme açık yineleme 20 sn daha sürüyordu.
                var background = (recalled + nudge + noThinking).Trim('\n');
                messages[lastUser] = messages[lastUser] with
                {
                    Content = (background.Length > 0 ? background + "\n\n" : "") + messages[lastUser].Content
                };
            }

            var chunker = new SentenceChunker();
            var content = new StringBuilder();
            var calls = new List<ToolCall>();
            // Son turda araç verilmez; model mutlaka sözlü bir cevap verir.
            // Araç tanımları her soruda baştan işlenir (~4.100 belirteç, ~1,1 sn); soruya göre gereken alt küme gönderilir.
            var tools = round < maxRounds && !(pasted is { TextOnly: true } && !widened) ? (widened ? _tools.Definitions : _tools.DefinitionsFor(asked, multiStep, RecentTools().Concat(claimed).Concat(readingTool))) : [];
            var replyStart = reply.Length;
            var unable = false;
            var held = false;
            var guardClaims = !claimRetried && !smallTalk && round < maxRounds && tools.Count > 0
                              && !AgentPlan.AsksWhatWasDone(question);
            var thinking = 0;
            var truncated = false;
            var textCall = false;
            // Düşünme kapalıyken model gizlice düşünürse hiçbir şey akmaz ve 512 belirteç (~6 sn) boşa gider, ardından tur
            // düşünme açık yinelenir. Sıcak modelde ilk belirteç ~2 sn içinde gelir (6.000 belirteçlik yeni komut 1,7 sn); bu
            // sürede ne metin ne araç gelmezse akış kesilir ve yineleme hemen başlar. Soğuk modelde yükleme sürer, bekçi kurulmaz.
            var warm = DateTime.Now - _brainUsedAt < WarmWindow;
            _brainUsedAt = DateTime.Now;
            using var silence = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var silent = false;
            if (!think && warm)
            {
                silence.CancelAfter(SilenceLimit);
            }

            var stream = _chat.StreamAsync(_settings.OllamaModel, messages, tools, silence.Token, think).GetAsyncEnumerator(silence.Token);
            try
            {
                while (true)
                {
                    try
                    {
                        if (!await stream.MoveNextAsync().ConfigureAwait(false))
                        {
                            break;
                        }
                    }
                    catch (OperationCanceledException) when (silence.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
                    {
                        FridayLog.Info($"Model {SilenceLimit.TotalSeconds:0} sn hiçbir şey söylemedi (gizli düşünme); akış kesildi");
                        silent = true;
                        break;
                    }

                    var delta = stream.Current;
                    if (delta.Content.Length > 0 || delta.ToolCalls.Any())
                    {
                        silence.CancelAfter(Timeout.Infinite);
                    }

                    thinking += delta.ThinkingLength;
                    truncated |= delta.Truncated;
                    if (delta.Timings is { } t)
                    {
                        Diagnostics?.Invoke(this, string.Create(CultureInfo.InvariantCulture,
                            $"komut {t.PromptTokens} belirteç {t.PromptMs:0} ms · düşünce {thinking} karakter · üretim {t.GeneratedTokens} belirteç {t.GenerateMs:0} ms · yükleme {t.LoadMs:0} ms"));
                    }

                    calls.AddRange(delta.ToolCalls);
                    if (delta.Content.Length == 0)
                    {
                        continue;
                    }

                    content.Append(delta.Content);
                    reply.Append(delta.Content);
                    // Model aracı düz metin olarak yazıyorsa ("eposta_taslagi(alici=…)") ne okunur ne gösterilir (bkz. TextToolCall).
                    var sofar = content.ToString();
                    textCall |= calls.Count == 0 && sofar.Length < 400 && TextToolCall.Starts(sofar, toolNames);
                    var undecided = !textCall && TextToolCall.MaybeStarts(sofar);
                    foreach (var sentence in chunker.Push(delta.Content))
                    {
                        // Seçilen araçlar yetmediyse model "bunu yapamıyorum" der: cümle okunmaz, tur bütün araçlarla yinelenir.
                        if (!widened && !multiStep && tools.Count > 0 && tools.Count < _tools.Definitions.Count && AgentPlan.SoundsUnable(sentence))
                        {
                            unable = true;
                            break;
                        }

                        // Bütün araçlar verilmişken (çok adımlı istek) de "yapamam" diyebiliyor; konusuna uyan aracı varsa
                        // bir kez o araçlar adıyla anılarak yinelenir ("haberler.com.tr'deki haberi oku ve özetle").
                        if (!reminded && tools.Count > 0 && (AgentPlan.SoundsUnable(sentence) || (_turnCalls.Count == 0 && AgentPlan.OffersInstead(sentence, question)))
                            && ToolRouter.Topical(question) is { Count: > 0 } topical
                            && topical.Any(name => tools.Any(tool => tool?["function"]?["name"]?.GetValue<string>() == name)))
                        {
                            unable = true;
                            remind = topical;
                            break;
                        }

                        // "Merhaba! Ben Friday…": istek yerine kendini tanıtma. Cümle okunmaz, tur bir kez uyarıyla yinelenir;
                        // yine olursa cevap bu turda çalışan araçların sonuçlarından kurulur.
                        if (AgentPlan.SelfIntro(sentence, question))
                        {
                            unable = true;
                            introAgain = introduced;
                            introduced = true;
                            break;
                        }

                        // "Not ettim" gibi bir iş iddiası, araç çağrısı gelene kadar okunmaz (bkz. AgentPlan.ClaimsAction).
                        held |= guardClaims && Unbacked(sentence);
                        if (!held && !textCall)
                        {
                            SayUnlessFiller(sentence);
                        }
                    }

                    if (unable)
                    {
                        break;
                    }

                    if (!held && !textCall && !undecided)
                    {
                        Show(reply.ToString());
                    }
                }
            }
            finally
            {
                await stream.DisposeAsync().ConfigureAwait(false);
            }

            if (unable && introAgain)
            {
                // Araç sonuçları varsa onlar söylenir; yoksa ne istendiği sorulur. Kendini tanıtan metin hiç okunmaz.
                var results = _memory.Messages.Skip(turnStart).Where(message => message.Role == ChatRole.Tool && AssistantTools.Speakable(message.Content))
                    .Select(message => FirstSentences(message.Content, 2)).Where(text => text.Length > 0).ToList();
                var instead = results.Count > 0 ? string.Join(" ", results) : "Mesajını tam anlayamadım; ne yapmamı istediğini kısaca söyler misin?";
                FridayLog.Info("Model yine kendini tanıttı; cevap araç sonuçlarından kuruldu");
                reply.Length = replyStart;
                reply.Append(instead);
                Show(reply.ToString());
                Say(instead);
                _memory.Add(new ChatMessage(ChatRole.Assistant, instead));
                return reply.ToString();
            }

            if (unable && introduced && remind is null && nudge != AgentPlan.IntroNudge)
            {
                FridayLog.Info("Model isteği cevaplamak yerine kendini tanıttı; tur uyarıyla yineleniyor");
                _turnNotes.Add("kendini tanıttı, yinelendi");
                nudge = AgentPlan.IntroNudge;
                reply.Length = replyStart;
                Show(reply.ToString());
                round--;
                continue;
            }

            if (unable && remind is { } named)
            {
                FridayLog.Info($"Model yapamam dedi ama aracı var ({string.Join(", ", named)}); tur hatırlatılarak yineleniyor");
                _turnNotes.Add("yapamam dedi, yinelendi");
                reminded = true;
                remind = null;
                nudge = AgentPlan.UnableNudge(named);
                reply.Length = replyStart;
                Show(reply.ToString());
                round--;
                continue;
            }

            if (unable)
            {
                FridayLog.Info("Seçilen araçlar yetmedi; tur bütün araçlarla yineleniyor");
                _turnNotes.Add("araçlar yetmedi, yinelendi");
                widened = true;
                reply.Length = replyStart;
                Show(reply.ToString());
                round--;
                continue;
            }

            if (textCall)
            {
                if (calls.Count == 0 && TextToolCall.Parse(content.ToString(), toolNames) is { } written)
                {
                    FridayLog.Info($"Model {written.Name} aracını metin olarak yazdı; çağrıya çevrildi");
                    calls.Add(written);
                }

                content.Clear();
                reply.Length = replyStart;
                Show(reply.ToString());
            }
            else if (truncated && content.Length > 0)
            {
                // Üretim sınırına takılan çok uzun bir cevap yarım cümleyle bitmesin: son tam cümlede kesilir.
                FridayLog.Info("Cevap üretim sınırına takıldı; son tam cümlede bitirildi");
                var whole = SentenceEnd(reply.ToString());
                content.Length = Math.Max(0, content.Length - (reply.Length - whole));
                reply.Length = whole;
                Show(reply.ToString());
            }
            else if (chunker.Flush() is { } rest)
            {
                held |= guardClaims && Unbacked(rest);
                if (!held)
                {
                    SayUnlessFiller(rest);
                }
            }

            if (!held && !textCall)
            {
                // Araç adına benzediği için bekletilen kısa bir cevap ("tamam") da ekrana yazılsın.
                Show(reply.ToString());
            }

            if (held)
            {
                // Tutulan iddia ekrandan da kalkar: ya araç sonucu gelince model doğrusunu söyler ya da tur yinelenir.
                reply.Length = replyStart;
                Show(reply.ToString());
                if (calls.Count == 0)
                {
                    var said = content.ToString().ReplaceLineEndings(" ");
                    FridayLog.Info("Model araç çağırmadan işi yaptım dedi; cümle okunmadı, tur işi araçla yapması istenerek yineleniyor: "
                        + (said.Length > 300 ? said[..300] + "…" : said));
                    _turnNotes.Add("araçsız iddia, yinelendi");
                    // Bütün araçlar verilince model çoğu kez yanlış aracı seçiyordu; iddianın kendi aracı adıyla eklenir.
                    claimRetried = true;
                    claimed = AgentPlan.ClaimedTools(content.ToString());
                    nudge = AgentPlan.ClaimNudge(claimed);
                    // Zor işlerde yineleme düşünerek: 7 Aralık'ta masaüstü kontrolü düşünmeden iki kez 4 sn sustu, sonra yine
                    // düşünerek yapıldı (21 sn). "Listeye ekledim" gibi tek kayıtlık işler düşünmeden yinelenir (bkz. RetryNeedsThought).
                    thinkOnRetry = AgentPlan.RetryNeedsThought(claimed, asked);
                    round--;
                    continue;
                }
            }

            // Model ara sıra yalnızca "düşünüp" ne metin ne araç çağrısı üretiyor; bir kez daha denenir.
            if (content.Length == 0 && calls.Count == 0)
            {
                // Bekçinin kestiği sessiz tur doğrudan düşünme açık yinelenir. Eskiden önce bir kez daha düşünmeden
                // örnekleniyordu; 7 Aralık kayıtlarında bu ikinci deneme 7 turun 5'inde yine sustu ve her seferinde
                // 4 sn daha kaybettirdi (ilk cümle 13-27 sn).
                if (!retried)
                {
                    FridayLog.Info(think ? "Model boş döndü; tur bir kez daha deneniyor" : "Model boş döndü (gizli düşünme); tur düşünme açık yineleniyor");
                    _turnNotes.Add(silent ? "sessiz kaldı, düşünme açık yinelendi" : "boş döndü, yinelendi");
                    retried = true;
                    thinkOnRetry = !think;
                    round--;
                    continue;
                }

                const string fallback = "Bunu şu an yapamadım, bir daha söyler misin?";
                reply.Append(fallback);
                Show(reply.ToString());
                Say(fallback);
                return reply.ToString();
            }

            // "Bunu hatırlatıcıya ekle": açıkça hatırlatma istenmişken zamanlı bir yapılacak işi eklenmez, hatırlatma kurulur.
            for (var index = 0; index < calls.Count; index++)
            {
                if (ToolRetarget.AsReminder(calls[index], asked, calls, DateTime.Now) is { } reminder)
                {
                    FridayLog.Info("İstenen hatırlatmaydı; yapılacak işi yerine hatırlatma kuruluyor");
                    calls[index] = reminder;
                }

                if (ToolRetarget.AsCountdown(calls[index], asked) is { } countdown)
                {
                    FridayLog.Info("Süre söylenmişti; kronometre yerine geri sayım kuruluyor");
                    calls[index] = countdown;
                }

                if (ToolRetarget.RepairTime(calls[index], asked) is { } repaired)
                {
                    FridayLog.Info($"Hatırlatma zamanı kullanıcının sözüyle tamamlandı: \"{calls[index].Arguments["zaman"]}\" → \"{repaired.Arguments["zaman"]}\"");
                    calls[index] = repaired;
                }
            }

            _memory.Add(new ChatMessage(ChatRole.Assistant, content.ToString()) { ToolCalls = calls });
            if (calls.Count == 0)
            {
                // Ekranda da kalıp sözler görünmesin; konuşmada zaten okunmadılar.
                var clean = ConversationStyle.RemoveFiller(reply.ToString());
                if (clean.Length > 0 && clean != reply.ToString())
                {
                    Show(clean);
                    return clean;
                }

                return reply.ToString();
            }

            nudge = "";
            foreach (var call in calls)
            {
                Report(AssistantState.Thinking, (multiStep ? $"{++step}. adım: " : "") + AssistantTools.DescribeActivity(call.Name) + "…");
                ToolStarted?.Invoke(this, call.Name);
                // Uzun süren işlerde sessiz beklemek yerine kısa bir cümle: gerçek bir asistan gibi "bakıyorum" der.
                if (!filled && reply.Length == 0 && SlowTools.Contains(call.Name))
                {
                    filled = true;
                    Say(Fillers[Random.Shared.Next(Fillers.Length)]);
                }

                RememberTool(call.Name);
                // Kullanıcı silme ya da iptal istemediyse kayıt silen çağrı yapılmaz: "bu akşam 9'dan sonra bildirim
                // gelmesin" isteğine model çalışan iki zamanlayıcıyı iptal etmişti.
                var unasked = ToolRetarget.UnaskedRemoval(call, asked);
                if (unasked)
                {
                    FridayLog.Info($"İstenmeyen silme engellendi: {call.Name}");
                }
                else
                {
                    _turnCalls.Add(call);
                }

                var result = unasked
                    ? "[Yapılmadı: kullanıcı bir şeyi silmek ya da iptal etmek istemedi. İsteğe uyan aracı kullan; uygun araç yoksa yapamadığını söyle.]"
                    : await _tools.ExecuteAsync(call, cancellationToken).ConfigureAwait(false);
                if (result.Length > 7500)
                {
                    // Bağlam penceresi (8192 belirteç) sabit: uzun araç sonuçları sistem talimatını dışarı itmesin.
                    result = result[..7500] + " …(kısaltıldı)";
                }

                if (_tools.TakeCard() is { } toolCard)
                {
                    CardShown?.Invoke(this, toolCard);
                }
                _memory.Add(new ChatMessage(ChatRole.Tool, result) { ToolName = call.Name });

                // Nefes egzersizi gibi rehberli metinler aralarında beklenerek okunur; tur burada biter.
                if (_tools.TakeScript() is { } script)
                {
                    await PlayScriptAsync(script, cancellationToken).ConfigureAwait(false);
                    var spoken = string.Join(" ", script.Select(step => step.Text));
                    _memory.Add(new ChatMessage(ChatRole.Assistant, spoken));
                    return reply.Append(spoken).ToString();
                }

                // İngilizce modda araçların Türkçe onay cümlesi okunmaz; model sonucu İngilizce söyler.
                if (calls.Count == 1 && !_english && (AssistantTools.AnswersDirectly(call.Name)
                                         || (!multiStep && AssistantTools.ConfirmsDirectly(call) && AssistantTools.Speakable(result)
                                             && !ConversationStyle.AsksAlso(asked))))
                {
                    // Görme modelinin cevabı doğrudan okunur; sohbet modeli arka planda yeniden yüklenir. Kayıt değiştiren
                    // komutların onay cümlesi de olduğu gibi okunur (bkz. AssistantTools.ConfirmsDirectly).
                    if (AssistantTools.AnswersDirectly(call.Name))
                    {
                        Prewarm();
                    }

                    reply.Append(result);
                    Show(reply.ToString());
                    var direct = new SentenceChunker();
                    foreach (var sentence in direct.Push(result + " "))
                    {
                        Say(sentence);
                    }

                    if (direct.Flush() is { } last)
                    {
                        Say(last);
                    }

                    _memory.Add(new ChatMessage(ChatRole.Assistant, result));
                    return reply.ToString();
                }
            }

            if (reply.Length > 0)
            {
                reply.Append(' ');
            }
        }

        return reply.ToString();
    }

    /// <summary>"Başka bir şeye ihtiyacın var mı?" gibi kalıp cümleler okunmaz; geri kalanı okunur.</summary>
    private void SayUnlessFiller(string sentence)
    {
        if (!ConversationStyle.IsFiller(sentence))
        {
            Say(sentence);
        }
    }

    /// <summary>İngilizce konuşma modu (bkz. LanguageMode): dinleme, cevap ve ses İngilizce.</summary>
    private volatile bool _english;

    private void Say(string sentence)
    {
        var spoken = _english ? SpokenText.Clean(sentence, turkishNumbers: false) : Pronunciation.Apply(SpokenText.Clean(sentence), _settings.Pronunciations);
        if (spoken.Length == 0)
        {
            return;
        }

        // Telefondan gelen sessiz turlarda da gecikme ölçülür; yalnızca okunmaz.
        // 45 sn'den eskiyse ölçüm yarıda kalmış bir turdan kalmıştır; gösterilmez.
        if (Interlocked.Exchange(ref _turnStart, 0) is var started and > 0 && Stopwatch.GetElapsedTime(started) < TimeSpan.FromSeconds(45))
        {
            var seconds = Stopwatch.GetElapsedTime(started).TotalSeconds;
            var ms = _transcribeMs;
            LastLatency = ms >= 0
                ? string.Create(CultureInfo.GetCultureInfo("tr-TR"), $"Son cevap: konuşman bitince {seconds:0.0} sn'de söze başladı (yazıya dökme {ms} ms, gerisi düşünme).")
                : string.Create(CultureInfo.GetCultureInfo("tr-TR"), $"Son cevap: yazınca {seconds:0.0} sn'de söze başladı.");
            FridayLog.Info(string.Create(CultureInfo.InvariantCulture, $"Gecikme: ilk cümle {seconds:0.00} sn (yazıya dökme {ms} ms)"));
            LatencyMeasured?.Invoke(this, LastLatency);
        }

        if (_quiet || _textOnly)
        {
            return;
        }

        if (State != AssistantState.Speaking)
        {
            Report(AssistantState.Speaking, "Konuşuyor…");
        }

        _speaker.Speak(spoken, _english ? "en" : "tr");
    }

    /// <summary>Zamanlayıcı gibi kendiliğinden gelen duyurular; o an başka bir iş yoksa okunur.</summary>
    private void Announce(string message) => Announce([new CoachStep(message)]);

    /// <summary>
    /// Kendiliğinden gelen konuşma (ritim önerisi, hoş geldin, zamanlayıcı). Friday boşta değilse söylenmez. Kısayola
    /// basılır ya da "Hey Friday" denirse hemen susar.
    /// </summary>
    /// <summary>
    /// Etkinlik izleyicisi her zaman çalışır (koşullu hatırlatmalar ve olay tetikli rutinler için); ekran süresi
    /// ayarı yalnızca sürelerin kaydedilip kaydedilmeyeceğini belirler.
    /// </summary>
    private void UpdateActivity()
    {
        if (_activity is null)
        {
            _activity = new ActivityTracker(Path.Combine(_paths.Data, "screentime.json"));
            _activity.Distracted += (_, site) => OnDistracted(site);
            _activity.AppFocused += (_, app) => OnAppFocused(app.Label, app.Process);
            _activity.Returned += (_, _) => OnReturned();
            _activity.Looked += (_, title) => _tools.NoticeReading(title, ActivityTracker.Seconds);
            _activity.Start();
            StartAutomations(_activity);
        }

        if (_settings.ScreenTime && _tools.Activity is null)
        {
            _ledger.Record(DataFlow.Local, "Ekran süresi", "Öndeki uygulamanın adı 15 sn'de bir sayılıyor; pencere başlıkları ve içerikler saklanmıyor");
        }

        _activity.Records = _settings.ScreenTime;
        _tools.Activity = _settings.ScreenTime ? _activity : null;
        if (_tools.Tracker is null)
        {
            // Sık kullanılan uygulamaların adları da kulağa girsin.
            _tools.Tracker = _activity;
            _ = RefreshHearingAsync();
        }
    }

    private ActivityTracker? _activity;

    /// <summary>Bir uygulama öne geldi: ona bağlı hatırlatmalar ve "X açılınca" rutinleri (aynı rutin en fazla 30 dk'da bir).</summary>
    private void OnAppFocused(string label, string process)
    {
        _tools.FireTriggers("uygulama", label);
        if (!string.Equals(label, process, StringComparison.OrdinalIgnoreCase))
        {
            _tools.FireTriggers("uygulama", process);
        }

        RunTriggeredRoutines(schedule => schedule.Trigger is { } trigger && trigger.StartsWith("uygulama:", StringComparison.Ordinal)
            && (ReminderStore.AppMatches(trigger["uygulama:".Length..], label) || ReminderStore.AppMatches(trigger["uygulama:".Length..], process)),
            TimeSpan.FromMinutes(30));
    }

    /// <summary>
    /// Odak oturumunun özeti: o sürede en çok hangi uygulamalar öndeydi; dikkat dağıtan bir site payı büyükse nazikçe
    /// söylenir. Ekran süresi kapalıysa null.
    /// </summary>
    private string? FocusInsight(TimeSpan length)
    {
        var parts = new List<string>();
        if (_tools.Activity is { } activity && length >= TimeSpan.FromMinutes(5))
        {
            var apps = activity.Since(DateTime.Now - length);
            var total = apps.Sum(item => item.Seconds);
            if (total >= 120)
            {
                var top = string.Join(" ve ", apps.Take(2).Select(item => $"{item.App} ({ScreenTimeLog.Spoken(item.Seconds)})"));
                parts.Add($"Bu sürede en çok {top} açıktı.");
                var distraction = apps.Where(item => ScreenTimeLog.IsDistraction(item.App)).Sum(item => item.Seconds);
                if (distraction > total / 5)
                {
                    parts.Add($"{ScreenTimeLog.Spoken(distraction)} dikkat dağıtan sitelerde geçti; bir dahakine onları kapatmayı deneyebilirsin.");
                }
            }
        }

        // Günlük hedef bugün ilk kez tamamlandıysa kutlanır.
        if (_tools.Rhythm is { } rhythm && rhythm.Today.FocusMinutes >= _settings.FocusGoalMinutes
            && _celebrated != DateOnly.FromDateTime(DateTime.Now))
        {
            _celebrated = DateOnly.FromDateTime(DateTime.Now);
            var streak = RhythmGoal.Streak(rhythm.History(60), _settings.FocusGoalMinutes);
            parts.Add($"Bugünkü {TurkishGrammar.Duration(_settings.FocusGoalMinutes)}lik odak hedefine ulaştın, tebrikler!{(streak > 1 ? $" {streak} gündür üst üste." : "")}");
        }

        if (_tools.FocusTaskQuestion() is { } question)
        {
            parts.Add(question);
        }

        return parts.Count == 0 ? null : string.Join(" ", parts);
    }

    private DateOnly _celebrated;

    /// <summary>
    /// Araçla desteklenmeyen bir iş iddiası mı? Turda hiç araç çağrılmadıysa her iddia; çağrıldıysa yalnızca iddianın kendi
    /// aracı çağrılmamışsa. Ölçümde model uzun e-posta isteğinde önce kayıtlarda arama yapıp ardından e-posta aracını hiç
    /// çağırmadan "E-posta taslağını hazırladım" dedi; tur araç çağrıldı diye korunmuyordu.
    /// </summary>
    private bool Unbacked(string sentence) =>
        AgentPlan.ClaimsAction(sentence)
        && (_turnCalls.Count == 0 || AgentPlan.ClaimedTools(sentence).Any(tool => _turnCalls.All(call => call.Name != tool && !(tool == "eposta_taslagi" && call.Name == "yazi"))));

    private readonly Queue<(DateTime At, string Name)> _recentTools = new();

    /// <summary>Son 10 dakikada kullanılan araçlar ("onu da ekle" gibi devam sorularında yine gönderilir).</summary>
    private IReadOnlyList<string> RecentTools()
    {
        lock (_recentTools)
        {
            while (_recentTools.Count > 0 && DateTime.Now - _recentTools.Peek().At > TimeSpan.FromMinutes(10))
            {
                _recentTools.Dequeue();
            }

            return [.. _recentTools.Select(item => item.Name).Distinct()];
        }
    }

    private void RememberTool(string name)
    {
        lock (_recentTools)
        {
            _recentTools.Enqueue((DateTime.Now, name));
            while (_recentTools.Count > 8)
            {
                _recentTools.Dequeue();
            }
        }
    }

    // ---------------------------------------------------------------- pomodoro

    /// <summary>Pomodoro serisi: 25 dk odak, 5 dk mola, ritim koçunun saatiyle; duraklatılabilir, her an bitirilebilir. 0 durdurur.</summary>
    private string Pomodoro(int count)
    {
        if (_tools.Rhythm is not { } rhythm)
        {
            return "Pomodoro için ritim koçunun açık olması gerekiyor (Ayarlar › Ritim).";
        }

        return count <= 0 ? rhythm.StopSeries().Text : rhythm.StartSeries(count).Text;
    }

    // ---------------------------------------------------------------- görüşme algılama

    private Timer? _meetingTimer;
    private string? _meeting;
    private bool _meetingQuiet;
    private bool _meetingPausedWake;
    private readonly List<string> _meetingHeld = [];

    /// <summary>Friday dışında mikrofonu kullanan uygulama (Teams, Zoom, Meet…); görüşme yoksa null.</summary>
    public string? Meeting => _meeting;

    /// <summary>Görüşme başladı ya da bitti.</summary>
    public event EventHandler? MeetingChanged;

    /// <summary>
    /// 20 sn'de bir Windows'un mikrofon kaydına bakılır. Başka bir uygulama mikrofonu kullanıyorsa (görüşme, kayıt)
    /// Friday rahatsız etmeye geçer, uyandırma kelimesini dinlemeyi bırakır ve hatırlatmaları sesli okumaz; görüşme
    /// bitince her şey eski haline döner ve bekleyen hatırlatmalar okunur.
    /// </summary>
    private void CheckMeeting()
    {
        try
        {
            var app = _settings.MeetingQuiet ? MeetingDetector.ActiveCall() : null;
            if (app is not null && _meeting is null)
            {
                StartMeeting(app);
            }
            else if (app is null && _meeting is not null)
            {
                EndMeeting();
            }
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException or UnauthorizedAccessException)
        {
            FridayLog.Warn($"Görüşme algılama: {exception.Message}");
        }
    }

    private DateTime _meetingStart;

    private void StartMeeting(string app)
    {
        _meeting = app;
        _meetingStart = DateTime.Now;
        if (!Muted)
        {
            _quietFrom = DateTime.MinValue;
            _quietUntil = DateTime.Now.AddHours(8);
            _meetingQuiet = true;
            QuietChanged?.Invoke(this, EventArgs.Empty);
        }

        if (_wakeWord.IsRunning)
        {
            _wakeWord.Stop();
            _meetingPausedWake = true;
        }

        _ledger.Record(DataFlow.Local, "Görüşme", $"{app} mikrofonu kullanıyor · Friday sessiz, uyandırma kelimesi duraklatıldı");
        FridayLog.Info($"Görüşme başladı: {app}");
        MeetingChanged?.Invoke(this, EventArgs.Empty);
    }

    private void EndMeeting()
    {
        var app = _meeting;
        _meeting = null;
        if (_meetingQuiet)
        {
            _meetingQuiet = false;
            _quietUntil = DateTime.MinValue;
            QuietChanged?.Invoke(this, EventArgs.Empty);
        }

        if (_meetingPausedWake)
        {
            _meetingPausedWake = false;
            StartWakeWord();
        }

        FridayLog.Info($"Görüşme bitti: {app}");
        MeetingChanged?.Invoke(this, EventArgs.Empty);
        string[] held;
        lock (_meetingHeld)
        {
            held = [.. _meetingHeld];
            _meetingHeld.Clear();
        }

        var script = new List<CoachStep>();
        if (held.Length > 0)
        {
            script.Add(new CoachStep(held.Length == 1
                ? $"Görüşme sırasında bir hatırlatma geldi: {held[0]}"
                : $"Görüşme sırasında {held.Length} hatırlatma geldi. {string.Join(" ", held)}"));
        }

        // Uzun bir görüşmeden sonra not almak isteyip istemediği sorulur; cevap notlara yazılır.
        var question = Muted || app is null || !_tools.AllowsNudge("gorusme_notu") ? null : _tools.MeetingNoteQuestion(app, _meetingStart, DateTime.Now);
        if (question is not null)
        {
            _tools.MarkNudge("gorusme_notu");
            script.Add(new CoachStep(question));
        }

        if (script.Count > 0)
        {
            Announce(script, listenAfter: question is not null);
        }
    }

    // ---------------------------------------------------------------- dakikalık bakım: göz molası, hava uyarısı

    private Timer? _careTimer;
    private DateTime _lastEyeBreak = DateTime.Now;
    private DateOnly _weatherWarned;

    private readonly ProactiveScheduler _scheduler = new();

    /// <summary>Kendiliğinden söylenen bir şey: türü kaydedilir ("bunu bir daha söyleme" ona uygulanır).</summary>
    private void AnnounceNudge(string kind, string text, bool listenAfter = false)
    {
        _tools.MarkNudge(kind);
        Announce([new CoachStep(text)], listenAfter);
    }

    /// <summary>
    /// Kendiliğinden söylenebilecekler, önem sırasıyla. Rahatsız etme, bilgisayar başında olmamak, tam ekran, akşam
    /// dürtmeleri arasındaki 45 dakika ve kullanıcının geri çevirdikleri <see cref="ProactiveScheduler"/>'da tek yerde
    /// uygulanır; burada yalnızca her birinin ne zaman ve ne söyleyeceği durur.
    /// </summary>
    private IEnumerable<ProactiveCandidate> ProactiveCandidates()
    {
        // Kullanıcının kendi kurduğu kur alarmı rahatsız etme açıkken de söylenir (görüşmedeyse sonra okunur).
        yield return new ProactiveCandidate("kur", 100, context => _tools.RateAlertCheckAsync(context.Now, CancellationToken.None)) { UserSet = true };
        // İndirilen faturada, bilette ya da ödevde bulunan tarih için hatırlatma önerisi (bkz. DownloadInsight).
        yield return new ProactiveCandidate("indirme", 95, context => Task.FromResult(_tools.NextDownloadOffer(context.Now)))
        {
            NeedsPresence = true,
            ListenAfter = true
        };
        // Sabah ilk iş hep aynı uygulamalar açılıyorsa rutin önerisi (gündüz, bilgisayar başındayken, günde en fazla bir kez).
        yield return new ProactiveCandidate("rutin_onerisi", 40,
            context => Task.FromResult(context.Now.Hour is >= 10 and < 18 ? _tools.RoutineIdeaNudge(context.Now) : null))
        {
            NeedsPresence = true,
            Spaced = true,
            ListenAfter = true
        };
        // Bellek uzun süre doluysa ya da sistem sürücüsü dolmak üzereyse (en fazla 6 saatte bir; bkz. HealthWatch).
        yield return new ProactiveCandidate("sistem", 80, context => Task.FromResult(_tools.HealthNudge(context.Now)))
        {
            NeedsPresence = true,
            AvoidFullScreen = true,
            ListenAfter = true
        };
        // Yarına hazırlık: akşam bir kez yarının programı (Ayarlar'dan kapatılabilir).
        yield return new ProactiveCandidate("yarin", 50, context => Task.FromResult(context.Now.Hour is >= 20 and < 23 ? _tools.TomorrowNudge(context.Now) : null))
        {
            NeedsPresence = true,
            Spaced = true
        };
        yield return new ProactiveCandidate("sinir", 90, context => Task.FromResult(_tools.AppLimitAlert(context.Now))) { NeedsPresence = true };
        yield return new ProactiveCandidate("uyku", 85, context => Task.FromResult(_tools.BedTimeNudge(context.Now))) { NeedsPresence = true };
        yield return new ProactiveCandidate("arife", 70, context => Evening(context.Now, 240, 90, _tools.EveReminder))
        {
            Spaced = true,
            ListenAfter = true
        };
        yield return new ProactiveCandidate("son_tarih", 65, context => Evening(context.Now, 300, 90, _tools.DeadlineNudge))
        {
            Spaced = true,
            NeedsPresence = true
        };
        yield return new ProactiveCandidate("goz", 60, context => Task.FromResult(EyeBreak(context.Now))) { NeedsPresence = true, AvoidFullScreen = true };
        yield return new ProactiveCandidate("seri", 55, context => Evening(context.Now, 180, 90, _tools.StreakNudge))
        {
            Spaced = true,
            NeedsPresence = true
        };
        yield return new ProactiveCandidate("gun_sonu", 50, context => Evening(context.Now, 90, 0, now => _tools.JournalQuestion(now)))
        {
            Spaced = true,
            NeedsPresence = true,
            AvoidFullScreen = true,
            ListenAfter = true
        };
        yield return new ProactiveCandidate("hava", 40, WeatherAlertAsync) { Spaced = true };
    }

    /// <summary>
    /// Akşam penceresi, kullanıcının öğrenilen gün sonuna göre (bkz. <see cref="ActiveHours"/>): gün sonundan
    /// <paramref name="fromMinutes"/> dakika önce açılır, <paramref name="toMinutes"/> dakika önce kapanır. Öğrenilmiş
    /// bir şey yokken gün sonu 23.00'tür ve pencereler eski sabit saatlerle aynıdır. Gece yarısından sonraki dakikalar
    /// hâlâ önceki güne sayılır; "bugün" ve "yarın" o güne göre hesaplansın diye araç önceki günün son dakikasını görür.
    /// </summary>
    private Task<string?> Evening(DateTime now, int fromMinutes, int toMinutes, Func<DateTime, string?> produce) =>
        Task.FromResult(ActiveHours.InEvening(now, _tools.DayEnd(now), TimeSpan.FromMinutes(fromMinutes), TimeSpan.FromMinutes(toMinutes))
            ? produce(now.Hour < ActiveHours.DayStartHour ? now.Date.AddMinutes(-1) : now)
            : null);

    /// <summary>20-20-20: 20 dakika aralıksız ekran başında ve odakta değilken.</summary>
    private string? EyeBreak(DateTime now)
    {
        if (!_settings.EyeBreaks || _rhythm.Snapshot().FocusEnd is { } end && end > now || now - _lastEyeBreak < TimeSpan.FromMinutes(20))
        {
            return null;
        }

        _lastEyeBreak = now;
        return "Göz molası: 20 saniye boyunca uzağa, en az 6 metre öteye bak.";
    }

    /// <summary>Akşam hava uyarısı: gün sonundan 3 saat ile 1,5 saat önce arası (öğrenilmediyse 20.00–21.30), günde bir kez.</summary>
    private async Task<string?> WeatherAlertAsync(ProactiveContext context)
    {
        var now = context.Now;
        if (!_settings.WeatherAlerts || _weatherWarned == ActiveHours.DayOf(now)
            || !ActiveHours.InEvening(now, _tools.DayEnd(now), TimeSpan.FromMinutes(180), TimeSpan.FromMinutes(90)))
        {
            return null;
        }

        _weatherWarned = ActiveHours.DayOf(now);
        return await _tools.TomorrowWeatherAlertAsync(CancellationToken.None).ConfigureAwait(false);
    }

    /// <summary>
    /// Whisper ipucunu kullanıcının dünyasındaki adlarla yeniler (bkz. <see cref="HearingVocabulary"/>). İpucu
    /// değişmediyse hiçbir şey yapılmaz; değiştiyse çözümleyici yeniden kurulup ısındırılır.
    /// </summary>
    private async Task RefreshHearingAsync()
    {
        try
        {
            _hearingAt = DateTime.Now;
            var prompt = await Task.Run(_tools.HearingPrompt).ConfigureAwait(false);
            if (!string.Equals(prompt, _whisper.Prompt, StringComparison.Ordinal))
            {
                await _whisper.SetPromptAsync(prompt).ConfigureAwait(false);
                FridayLog.Info($"Kulak güncellendi: {prompt.Length} karakterlik ipucu");
            }
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException or ObjectDisposedException)
        {
            FridayLog.Warn($"Kulak güncellenemedi: {exception.Message}");
        }
    }

    private DateTime _hearingAt;

    private bool _lockedWhileAway;

    private async Task CareTickAsync()
    {
        try
        {
            var now = DateTime.Now;
            // Uzaklaşınca kilitle (Ayarlar'dan açılır): uzak kalınan her dönemde bir kez; tam ekranda (film, sunum) kilitlenmez.
            if (!_rhythm.IsAway)
            {
                _lockedWhileAway = false;
            }
            else if (_settings.LockWhenAway && !_lockedWhileAway && !RhythmCoach.FullScreenNow())
            {
                _lockedWhileAway = true;
                FridayLog.Info("Bilgisayardan uzaklaşıldı; ekran kilitleniyor");
                _ = SystemControl.Lock();
            }

            lock (_gate)
            {
                if (State is not AssistantState.Idle)
                {
                    return;
                }
            }

            // Kullanıcı yeni kişilerden, yerlerden bahsettikçe kulak da onlara alışır (20 dakikada bir bakılır).
            if (now - _hearingAt > TimeSpan.FromMinutes(20))
            {
                await RefreshHearingAsync().ConfigureAwait(false);
            }

            // Göz molası sayacı: yeni bir oturuşta (2 dakikadan kısa aralıksız kullanım) baştan başlar.
            var snapshot = _rhythm.Snapshot();
            if (snapshot.StretchStart is not { } start || now - start < TimeSpan.FromMinutes(2))
            {
                _lastEyeBreak = now;
            }

            // Okunan belgelerin özetleri model boştayken, dakikada en fazla bir belge yazılır (oyun ya da tam ekran video
            // sırasında ekran kartı kullanılmaz).
            if (!FullScreenDetector.IsBusy() && await _tools.DigestReadingAsync(BackgroundBrain.Token).ConfigureAwait(false))
            {
                return;
            }

            _scheduler.Allowed = _tools.AllowsNudge;
            var focused = snapshot.FocusEnd is { } focusEnd && focusEnd > now && snapshot.FocusPausedAt is null;
            var context = new ProactiveContext(now, Muted, snapshot.IsAway, FullScreenDetector.IsBusy(), focused);
            if (await _scheduler.NextAsync(ProactiveCandidates(), context).ConfigureAwait(false) is { } next)
            {
                if (next.Candidate.UserSet)
                {
                    Announce(next.Text);
                }
                else
                {
                    AnnounceNudge(next.Candidate.Kind, next.Text, next.Candidate.ListenAfter);
                }
            }
        }
        catch (OperationCanceledException)
        {
            FridayLog.Info("Bakım işi kullanıcı konuştuğu için durduruldu");
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or IOException)
        {
            FridayLog.Warn($"Bakım: {exception.Message}");
        }
    }

    // ---------------------------------------------------------------- haftalık yedek

    /// <summary>Açılıştan 10 dk sonra: son yedek 7 günden eskiyse D:\\Friday-yedekler'e yeni yedek; son 4'ü kalır.</summary>
    private async Task AutoBackupAsync()
    {
        if (!_settings.AutoBackup)
        {
            return;
        }

        await Task.Delay(TimeSpan.FromMinutes(10)).ConfigureAwait(false);
        try
        {
            var folder = Path.Combine(Path.GetPathRoot(_paths.Home)!, "Friday-yedekler");
            Directory.CreateDirectory(folder);
            var backups = new DirectoryInfo(folder).GetFiles("friday-yedek-*.zip").OrderByDescending(file => file.LastWriteTime).ToList();
            if (backups.Count > 0 && DateTime.Now - backups[0].LastWriteTime < TimeSpan.FromDays(7))
            {
                return;
            }

            var zip = Path.Combine(folder, $"friday-yedek-{DateTime.Now:yyyy-MM-dd-HHmm}.zip");
            var files = await Task.Run(() => DataMaintenance.CreateBackup(_paths.Data, zip)).ConfigureAwait(false);
            foreach (var old in backups.Skip(3))
            {
                old.Delete();
            }

            _ledger.Record(DataFlow.Local, "Yedek", $"Haftalık yedek alındı: {Path.GetFileName(zip)} ({files} dosya)");
            FridayLog.Info($"Haftalık yedek: {zip} ({files} dosya)");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            FridayLog.Warn($"Haftalık yedek alınamadı: {exception.Message}");
        }
    }

    private DateTime? _soundFocus;

    /// <summary>Odak başlayınca seçilen ortam sesi açılır, bitince (Friday açtıysa) kapanır.</summary>
    private void FollowFocusSound()
    {
        var snapshot = _rhythm.Snapshot();
        var active = snapshot.FocusStart is not null && snapshot.FocusEnd is { } end && end > DateTime.Now;
        if (active && _soundFocus != snapshot.FocusStart && _settings.FocusSound.Length > 0)
        {
            _soundFocus = snapshot.FocusStart;
            _tools.SetFocusSound(_settings.FocusSound);
        }
        else if (!active && _soundFocus is not null)
        {
            _soundFocus = null;
            _tools.SetFocusSound(null);
        }
    }

    /// <summary>Kullanıcı bilgisayara döndü: "dönünce" hatırlatmaları ve rutinleri (en fazla saatte bir).</summary>
    private readonly List<(DateTime At, string Text, bool Away)> _announced = [];

    /// <summary>Kendiliğinden söylenen her şey kaydedilir; kullanıcı bilgisayar başında değilken söylenenler dönünce tekrar edilir.</summary>
    private void RecordAnnouncement(IReadOnlyList<CoachStep> script)
    {
        var text = string.Join(" ", script.Select(step => step.Text)).Trim();
        if (text.Length == 0)
        {
            return;
        }

        lock (_announced)
        {
            _announced.Add((DateTime.Now, text, _rhythm.Snapshot().IsAway));
            if (_announced.Count > 40)
            {
                _announced.RemoveAt(0);
            }
        }
    }

    private IReadOnlyList<(DateTime At, string Text)> Announced()
    {
        lock (_announced)
        {
            return [.. _announced.Select(item => (item.At, item.Text))];
        }
    }

    private void OnReturned()
    {
        // Yokken söylenen (boş odaya okunan) hatırlatmalar dönünce bir kez tekrar edilir.
        List<string> missed;
        lock (_announced)
        {
            missed = [.. _announced.Where(item => item.Away && DateTime.Now - item.At < TimeSpan.FromHours(6)).Select(item => item.Text)];
            for (var index = 0; index < _announced.Count; index++)
            {
                _announced[index] = _announced[index] with { Away = false };
            }
        }

        if (missed.Count > 0 && _tools.AllowsNudge("kayip"))
        {
            _tools.MarkNudge("kayip");
            Announce(missed.Count == 1
                ? $"Sen yokken bir şey söyledim: {missed[0]}"
                : $"Sen yokken {missed.Count} şey söyledim. {string.Join(" ", missed.TakeLast(3))}");
        }

        _tools.FireTriggers("donus");
        RunTriggeredRoutines(schedule => schedule.Trigger == "donus", TimeSpan.FromHours(1));
    }

    private void RunTriggeredRoutines(Func<RoutineSchedule, bool> matches, TimeSpan cooldown)
    {
        foreach (var (name, text) in _settings.RoutineSchedules.ToArray())
        {
            if (!_settings.Routines.ContainsKey(name) || RoutineSchedule.Parse(text) is not { } schedule || !matches(schedule))
            {
                continue;
            }

            lock (_routineRuns)
            {
                if (_routineRuns.TryGetValue(name, out var last) && DateTime.Now - last < cooldown)
                {
                    continue;
                }

                _routineRuns[name] = DateTime.Now;
            }

            lock (_gate)
            {
                if (State is not AssistantState.Idle)
                {
                    return;
                }
            }

            FridayLog.Info($"Olayla rutin çalışıyor: {name} ({schedule.Describe()})");
            SubmitText(name);
            return;
        }
    }

    /// <summary>Odak oturumunda dikkat dağıtan bir sitede kalındı: oturum başına bir kez, nazikçe.</summary>
    private void OnDistracted(string site)
    {
        if (Muted || !_settings.FocusGuard || _tools.Rhythm?.Snapshot() is not { FocusStart: { } start, FocusEnd: { } end } || end <= DateTime.Now
            || _guardedFocus == start)
        {
            return;
        }

        _guardedFocus = start;
        var left = Math.Max(1, (int)Math.Round((end - DateTime.Now).TotalMinutes));
        Announce($"Odak oturumundaydın, {site} açık. {left} dakika kaldı; ara vermek istersen \"odağı bitir\" demen yeter.");
    }

    private DateTime? _guardedFocus;

    /// <summary>Saati olan bir rutin varsa saati kurar, kalmadıysa durdurur.</summary>
    private void ScheduleRoutines()
    {
        var timed = _settings.RoutineSchedules.Values.Any(text => RoutineSchedule.Parse(text) is { At: not null });
        lock (_routineRuns)
        {
            if (timed && _routineTimer is null)
            {
                _routineTimer = new Timer(_ => FridayLog.Guard("Zamanlanmış rutinler", RunDueRoutines), null, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(20));
            }
            else if (!timed && _routineTimer is not null)
            {
                _routineTimer.Dispose();
                _routineTimer = null;
            }
        }
    }

    /// <summary>Saati gelen rutini, rutinin adı söylenmiş gibi çalıştırır. Friday o an konuşuyorsa sonraki yoklamada.</summary>
    private void RunDueRoutines()
    {
        var now = DateTime.Now;
        foreach (var (name, text) in _settings.RoutineSchedules.ToArray())
        {
            if (!_settings.Routines.ContainsKey(name) || RoutineSchedule.Parse(text) is not { } schedule)
            {
                continue;
            }

            DateTime? last;
            lock (_routineRuns)
            {
                last = _routineRuns.TryGetValue(name, out var run) ? run : null;
            }

            if (!schedule.IsDue(now, last))
            {
                continue;
            }

            lock (_gate)
            {
                if (State is not AssistantState.Idle)
                {
                    return;
                }
            }

            lock (_routineRuns)
            {
                _routineRuns[name] = now;
            }

            FridayLog.Info($"Zamanlanmış rutin çalışıyor: {name} ({schedule.Describe()})");
            SubmitText(name);
            return;
        }
    }

    /// <summary>"Friday açılınca" rutinleri: açılış selamı ve duyurular bitip Friday boşa düşünce, sırayla bir kez.</summary>
    private async Task RunStartupRoutinesAsync()
    {
        var names = _settings.RoutineSchedules
            .Where(pair => _settings.Routines.ContainsKey(pair.Key) && RoutineSchedule.Parse(pair.Value) is { OnStart: true })
            .Select(pair => pair.Key)
            .ToList();
        foreach (var name in names)
        {
            var quiet = 0;
            for (var wait = 0; wait < 180 && quiet < 4; wait++)
            {
                await Task.Delay(500).ConfigureAwait(false);
                lock (_gate)
                {
                    quiet = State == AssistantState.Idle ? quiet + 1 : 0;
                }
            }

            FridayLog.Info($"Açılış rutini çalışıyor: {name}");
            SubmitText(name);
        }
    }

    /// <summary>Hep aynı saatlerde yapılan bir şey önerilir; soru okunduktan sonra cevap için mikrofon açılır.</summary>
    private void SuggestHabit()
    {
        if (Muted)
        {
            return;
        }

        try
        {
            lock (_gate)
            {
                if (State is not AssistantState.Idle)
                {
                    return;
                }
            }

            if (_tools.AllowsNudge("rutin_onerisi") && _tools.HabitSuggestion() is { } question)
            {
                AnnounceNudge("rutin_onerisi", question, listenAfter: true);
            }
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException)
        {
            FridayLog.Warn($"Alışkanlık önerisi: {exception.Message}");
        }
    }

    private void Announce(IReadOnlyList<CoachStep> script, bool listenAfter = false)
    {
        if (_meeting is not null)
        {
            // Görüşmedeyken Friday sesli konuşmaz; hatırlatma görüşme bitince okunur.
            lock (_meetingHeld)
            {
                if (_meetingHeld.Count < 10)
                {
                    _meetingHeld.Add(string.Join(" ", script.Select(step => step.Text)));
                }
            }

            return;
        }

        RecordAnnouncement(script);
        CancellationToken token;
        lock (_gate)
        {
            if (State is not (AssistantState.Idle or AssistantState.Error))
            {
                // Meşgulken gelen hatırlatma kaybolmaz; Friday boşa düşünce okunur.
                if (_queued.Count < 8)
                {
                    _queued.Enqueue(script);
                }

                return;
            }

            _announcement?.Dispose();
            _announcement = new CancellationTokenSource();
            token = _announcement.Token;
            State = AssistantState.Speaking;
        }

        Report(AssistantState.Speaking, "Hatırlatma");
        _ = Task.Run(async () =>
        {
            try
            {
                AudioCues.PlayListening();
                await PlayScriptAsync(script, token).ConfigureAwait(false);
                RecordOnlineSpeech();
            }
            catch (OperationCanceledException)
            {
                // Kullanıcı sözü kesti; yeni tur kendi durumunu bildirir.
                return;
            }

            if (token.IsCancellationRequested)
            {
                return;
            }

            if (listenAfter)
            {
                // Soru soruldu ("Açayım mı?"); cevap için kısayola basmak gerekmez.
                Report(AssistantState.Idle, ReadyText);
                StartTurn(text: null);
                return;
            }

            Report(AssistantState.Idle, ReadyText);
        }, CancellationToken.None);
    }

    /// <summary>
    /// Açılıştan biraz sonra görme modelinin dosyaları bir kez okunup Windows önbelleğine alınır (bkz. <see cref="ModelPrefetch"/>):
    /// mekanik diskte ilk "bu hata ne?" ~3,5 dakika yerine birkaç saniyede cevaplanır. Sohbet modeliyle ortak dosyalar atlanır.
    /// </summary>
    private void PrefetchVision(FridaySettings settings)
    {
        var models = _paths.OllamaModels;
        _ = Task.Run(async () =>
        {
            try
            {
                // Dil modeli yüklenirken başlamaz: ikisi aynı (mekanik) diski paylaşınca 8 GB'lık sohbet modelinin
                // yüklenmesi 7 sn yerine 75-100 sn sürüyordu ve o sırada Friday "aklımı topluyorum" diyordu.
                try
                {
                    await _brainReady.ConfigureAwait(false);
                }
                catch (Exception exception) when (exception is HttpRequestException or InvalidOperationException or IOException or TimeoutException or TaskCanceledException)
                {
                    // Yükleme hatası başka yerde gösterilir; önbelleğe alma yine de yapılır.
                }

                await Task.Delay(TimeSpan.FromSeconds(45)).ConfigureAwait(false);
                var shared = ModelPrefetch.Blobs(models, settings.OllamaModel);
                var files = ModelPrefetch.Blobs(models, settings.VisionModel).Except(shared, StringComparer.OrdinalIgnoreCase).ToList();
                if (files.Count == 0)
                {
                    return;
                }

                var clock = Stopwatch.StartNew();
                var bytes = await ModelPrefetch.WarmAsync(files, CancellationToken.None).ConfigureAwait(false);
                FridayLog.Info($"Görme modeli önbelleğe alındı ({bytes / (double)(1L << 30):0.0} GB, {clock.Elapsed.TotalSeconds:0} sn)");
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                FridayLog.Warn($"Görme modeli önbelleğe alınamadı: {exception.Message}");
            }
        });
    }

    /// <summary>Tercümanın çevirileri sırayla okunur; biri bitmeden öbürü başlamaz.</summary>
    private readonly SemaphoreSlim _interpreterVoice = new(1, 1);

    /// <summary>
    /// Tercüman: çeviriyi karşı tarafın dilinde (ya da Türkçe) sesli söyler. Okurken mikrofon dinlenmez ki Friday kendi sesini
    /// yeniden çevirmesin. Friday başka bir işle meşgulse çeviri yalnızca ekranda kalır.
    /// </summary>
    private void SpeakInterpretation(InterpretedLine line)
    {
        if (_tools.Captions is not { } captions)
        {
            return;
        }

        _ = Task.Run(async () =>
        {
            await _interpreterVoice.WaitAsync().ConfigureAwait(false);
            try
            {
                if (!captions.IsRunning || captions.Translation != CaptionTranslation.Interpret || State is not (AssistantState.Idle or AssistantState.Error))
                {
                    return;
                }

                captions.Holding = true;
                _speaker.Speak(line.Line.Translation, Interpreting.SpeechCode(line.Target));
                await _speaker.WaitUntilDoneAsync(CancellationToken.None).ConfigureAwait(false);
                // Hoparlörün yankısı odada biraz sürer.
                await Task.Delay(350).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is InvalidOperationException or IOException)
            {
                FridayLog.Warn($"Tercüman çeviriyi okuyamadı: {exception.Message}");
            }
            finally
            {
                captions.Holding = false;
                _interpreterVoice.Release();
            }
        });
    }

    /// <summary>Cümleleri sırayla okur; her cümleden sonra adımın beklemesi kadar susar (nefes al… tut… ver…).</summary>
    private async Task PlayScriptAsync(IReadOnlyList<CoachStep> script, CancellationToken cancellationToken)
    {
        foreach (var step in script)
        {
            Show(step.Text);
            Say(step.Text);
            await _speaker.WaitUntilDoneAsync(cancellationToken).ConfigureAwait(false);
            if (step.PauseSeconds > 0)
            {
                await Task.Delay(TimeSpan.FromSeconds(step.PauseSeconds), cancellationToken).ConfigureAwait(false);
            }
        }
    }

    /// <summary>Günün ilk oturuşu: "Günaydın, İstanbul'da hava açık, 9 derece. Arabanın muayenesi yarın."</summary>
    private async Task GreetAsync()
    {
        if (Muted)
        {
            return;
        }

        try
        {
            var greeting = await _tools.MorningGreetingAsync(_settings.UserName, CancellationToken.None).ConfigureAwait(false);
            Announce([new CoachStep(greeting)], listenAfter: _tools.GreetingAsks);
        }
        catch (HttpRequestException exception)
        {
            FridayLog.Warn($"Sabah karşılaması hazırlanamadı: {exception.Message}");
        }
    }

    /// <summary>Oyun, tam ekran video ya da sunum açık mı (ve ayar açık mı)?</summary>
    /// <summary>Konuşma oturumu sürüyor mu: son 15 dakikada Friday'e soru soruldu, kullanıcı son 2 dakikada bilgisayarı kullandı ve tam ekran bir iş yok.</summary>
    private bool KeepsSession(DateTime now) =>
        now - _lastAskedAt < SessionLife && RhythmCoach.IdleTime() < TimeSpan.FromMinutes(2) && !YieldsResources();

    private static readonly TimeSpan SessionLife = TimeSpan.FromMinutes(15);

    private DateTime _lastAskedAt = DateTime.MinValue;

    private bool YieldsResources()
    {
        var busy = _settings.YieldToFullScreen && FullScreenDetector.IsBusy();
        if (busy != _yielding)
        {
            _yielding = busy;
            FridayLog.Info(busy
                ? "Tam ekran uygulama açık: modeller cevaptan kısa süre sonra ekran kartından çıkarılacak"
                : "Tam ekran kapandı: modeller normal süreyle hazır tutuluyor");
        }

        return busy;
    }

    private void Report(AssistantState state, string message)
    {
        lock (_gate)
        {
            State = state;
        }

        // Friday kendisi dinlerken kelime aranmaz; kullanıcının sorusu onu yeniden tetiklemez ve işlemci boşta kalır.
        _wakeWord.Suspended = state == AssistantState.Listening;
        var yielding = YieldsResources();
        if (state == AssistantState.Listening)
        {
            // Oyun açıkken model yine yüklenir ve tam güçle cevap verir, ama cevaptan kısa süre sonra boşaltılır.
            _chat.KeepAlive = yielding ? "20s" : $"{Math.Max(1, _settings.GpuIdleMinutes)}m";
        }


        // Ortam sesi (yağmur, gürültü) Friday dinlerken ve konuşurken kısılır.
        _tools.DuckAmbient(state is AssistantState.Listening or AssistantState.Speaking);

        // Geri sar tamponuna Friday'in kendi sesi girmez.
        if (_tools.Rewinder is { } rewinder)
        {
            rewinder.Muted = state == AssistantState.Speaking;
        }

        // Friday konuşurken altyazı dinlemez: kendi cevabı altyazıya düşmesin.
        if (_tools.Captions is { } captions)
        {
            // Tercümanda Friday'e verilen komut da (dinlerken, düşünürken) çevrilmez.
            captions.Muted = state == AssistantState.Speaking
                             || (captions.Translation == CaptionTranslation.Interpret && state is AssistantState.Listening or AssistantState.Thinking);
        }

        // Her boşa düşüşte uyku sayacı yeniden başlar.
        if (state is AssistantState.Idle or AssistantState.Error)
        {
            _idleTimer?.Change(yielding ? TimeSpan.FromSeconds(20) : TimeSpan.FromMinutes(Math.Max(1, _settings.GpuIdleMinutes)), Timeout.InfiniteTimeSpan);
            FlushQueuedSoon();
        }

        StatusChanged?.Invoke(this, new AssistantStatus(state, message));
    }

    /// <summary>Bekleyen duyuru varsa kısa bir aradan sonra (kullanıcı yeni bir şey sormadıysa) okunur.</summary>
    private void FlushQueuedSoon()
    {
        lock (_gate)
        {
            if (_queued.Count == 0)
            {
                return;
            }
        }

        _ = Task.Delay(1500).ContinueWith(_ =>
        {
            IReadOnlyList<CoachStep>? next = null;
            lock (_gate)
            {
                if (State is AssistantState.Idle or AssistantState.Error && _queued.Count > 0)
                {
                    next = _queued.Dequeue();
                }
            }

            if (next is not null)
            {
                Announce(next);
            }
        }, TaskScheduler.Default);
    }

    public void Dispose()
    {
        _idleTimer?.Dispose();
        _habitTimer?.Dispose();
        _meetingTimer?.Dispose();
        _routineTimer?.Dispose();
        _automation?.Dispose();
        _tools.Learner?.Dispose();
        _activity?.Dispose();
        _careTimer?.Dispose();
        _tools.Documents?.Dispose();
        _remote?.Dispose();
        _announcement?.Cancel();
        _announcement?.Dispose();
        _rhythm.Dispose();
        _tools.Captions?.Dispose();
        _tools.Rewinder?.Dispose();
        _interpreterVoice.Dispose();
        _tools.TimeMachine?.Dispose();
        _tools.Phone?.Dispose();
        _tools.Dispose();
        _wakeWord.Dispose();
        _turn?.Cancel();
        _turn?.Dispose();
        _stopListening?.Dispose();
        _speaker.Dispose();
        _whisper.Dispose();
        _ollama.Dispose();
    }
}

/// <summary>Biten bir tur: kullanıcının sorusu ve Friday'in cevabı.</summary>
public sealed record TurnResult(string Question, string Reply);
