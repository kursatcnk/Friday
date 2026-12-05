using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Friday.Core;

/// <summary>Bir otomasyonu başlatan olay.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<AutomationTrigger>))]
public enum AutomationTrigger
{
    /// <summary>Saat: değer RoutineSchedule biçiminde ("09:00 hergun", "acilis").</summary>
    Time,

    /// <summary>Uygulama ya da site öne geldi (ad ya da süreç adı).</summary>
    AppOpened,

    /// <summary>Uygulamanın son penceresi kapandı (süreç kalmadı).</summary>
    AppClosed,

    /// <summary>Öndeki pencerenin başlığında bir söz geçti.</summary>
    WindowTitle,

    /// <summary>Öndeki pencerede (yerel OCR ile) ya da Friday'e yazılan metinde bir söz göründü.</summary>
    ScreenText,

    /// <summary>Kullanıcının cümlesinde bir söz geçti ("Baha deyince").</summary>
    Phrase,

    /// <summary>Pil yüzdesi sınırın altına indi (prizde değilken).</summary>
    BatteryBelow,

    /// <summary>İşlemci yükü 30 sn boyunca sınırın üstünde kaldı.</summary>
    CpuAbove,

    /// <summary>İnternet bağlantısı gitti.</summary>
    InternetLost,

    /// <summary>İnternet bağlantısı geri geldi.</summary>
    InternetBack
}

/// <summary>
/// "Olunca yap" kuralı: bir olay olunca Friday'in yapacağı iş. Eylem bir rutin adımıdır ("soyle:…", "uygulama:…",
/// "site:…") ya da Friday'e söylenmiş gibi çalışan bir komuttur ("komut:sesi 30 yap"); komutla Friday'in bütün araçları
/// kullanılabilir.
/// </summary>
public sealed record AutomationRule
{
    public const string CommandPrefix = "komut:";

    public string Id { get; init; } = Guid.NewGuid().ToString("N")[..8];

    public AutomationTrigger Trigger { get; init; }

    public string Value { get; init; } = "";

    public string Action { get; init; } = "";

    /// <summary>"Hiçbir şey demeden": iş yapılır, sesli cevap verilmez.</summary>
    public bool Silent { get; init; }

    public bool Enabled { get; init; } = true;

    public DateTime Created { get; init; }

    public DateTime? LastFired { get; init; }

    public int FireCount { get; init; }

    /// <summary>Döngü koruması kuralı durdurduysa nedeni; kullanıcı yeniden açınca silinir.</summary>
    public string? Stopped { get; init; }

    [JsonIgnore]
    public bool IsCommand => Action.StartsWith(CommandPrefix, StringComparison.Ordinal);

    /// <summary>Komut eyleminin cümlesi ("sesi 30 yap"); adım eylemiyse boş.</summary>
    [JsonIgnore]
    public string Command => IsCommand ? Action[CommandPrefix.Length..].Trim() : "";

    /// <summary>"Spotify açılınca", "Ekranda “Göktuğ” görününce", "Her gün 09:00".</summary>
    [JsonIgnore]
    public string When => AutomationText.When(Trigger, Value);

    /// <summary>"“sesi 30 yap” komutunu çalıştır", "Not Defteri uygulamasını aç".</summary>
    [JsonIgnore]
    public string What => AutomationText.What(Action);

    /// <summary>Kural tek satırda (sayfa ve kayıtlar için): "Spotify açılınca → Sesi %30 yap".</summary>
    public string Describe() => $"{When} → {What}{(Silent ? " (sessizce)" : "")}";

    /// <summary>Sesli okunacak hali: "Spotify açılınca, sesi %30 yap".</summary>
    public string Spoken() => $"{When}, {AutomationText.WhatInSentence(Action)}{(Silent ? ", sessizce" : "")}";
}

/// <summary>Kuralların okunur Türkçe karşılıkları.</summary>
public static class AutomationText
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>Sesli araçta ve dosyada kullanılan tetik anahtarları.</summary>
    public static IReadOnlyList<(AutomationTrigger Trigger, string Key, string Label)> Kinds { get; } =
    [
        (AutomationTrigger.Time, "saat", "Saat"),
        (AutomationTrigger.AppOpened, "uygulama_acilinca", "Uygulama açılınca"),
        (AutomationTrigger.AppClosed, "uygulama_kapaninca", "Uygulama kapanınca"),
        (AutomationTrigger.WindowTitle, "pencere_basligi", "Pencere başlığı"),
        (AutomationTrigger.ScreenText, "ekran_yazisi", "Ekranda yazı"),
        (AutomationTrigger.Phrase, "soz", "Söylenen söz"),
        (AutomationTrigger.BatteryBelow, "pil", "Pil azalınca"),
        (AutomationTrigger.CpuAbove, "islemci", "İşlemci yüklenince"),
        (AutomationTrigger.InternetLost, "internet_gidince", "İnternet gidince"),
        (AutomationTrigger.InternetBack, "internet_gelince", "İnternet gelince")
    ];

    public static AutomationTrigger? ParseKind(string key)
    {
        var simple = key.Trim().ToLower(Turkish).Replace('ı', 'i').Replace('ş', 's').Replace('ç', 'c').Replace('ğ', 'g')
            .Replace('ü', 'u').Replace('ö', 'o').Replace(' ', '_');
        foreach (var kind in Kinds)
        {
            if (kind.Key == simple || kind.Trigger.ToString().Equals(simple, StringComparison.OrdinalIgnoreCase))
            {
                return kind.Trigger;
            }
        }

        return simple switch
        {
            "uygulama" or "acilinca" => AutomationTrigger.AppOpened,
            "kapaninca" => AutomationTrigger.AppClosed,
            "pencere" or "baslik" => AutomationTrigger.WindowTitle,
            "ekran" => AutomationTrigger.ScreenText,
            "ifade" or "soylenince" or "deyince" => AutomationTrigger.Phrase,
            "batarya" or "sarj" => AutomationTrigger.BatteryBelow,
            "cpu" => AutomationTrigger.CpuAbove,
            "internet" => AutomationTrigger.InternetLost,
            "zaman" => AutomationTrigger.Time,
            _ => null
        };
    }

    public static string Key(AutomationTrigger trigger) => Kinds.First(kind => kind.Trigger == trigger).Key;

    public static string When(AutomationTrigger trigger, string value) => trigger switch
    {
        AutomationTrigger.Time => RoutineSchedule.Parse(value)?.Describe() ?? value,
        AutomationTrigger.AppOpened => $"{TurkishGrammar.Capitalize(value)} açılınca",
        AutomationTrigger.AppClosed => $"{TurkishGrammar.Capitalize(value)} kapanınca",
        AutomationTrigger.WindowTitle => $"Pencere başlığında “{value}” geçince",
        AutomationTrigger.ScreenText => $"Ekranda “{value}” görününce",
        AutomationTrigger.Phrase => $"“{value}” deyince",
        AutomationTrigger.BatteryBelow => $"Pil %{value}'in altına inince",
        AutomationTrigger.CpuAbove => $"İşlemci %{value}'ı geçince",
        AutomationTrigger.InternetLost => "İnternet gidince",
        _ => "İnternet gelince"
    };

    public static string What(string action)
    {
        if (action.StartsWith(AutomationRule.CommandPrefix, StringComparison.Ordinal))
        {
            return $"“{action[AutomationRule.CommandPrefix.Length..].Trim()}”";
        }

        try
        {
            return RoutineStep.Parse(action).Describe();
        }
        catch (FormatException)
        {
            return action;
        }
    }

    /// <summary>Cümle ortasında eylem: büyük harfle başlayan açıklama küçültülür; uygulama ve site adları korunur.</summary>
    public static string WhatInSentence(string action)
    {
        var what = What(action);
        try
        {
            return action.StartsWith(AutomationRule.CommandPrefix, StringComparison.Ordinal)
                   || RoutineStep.Parse(action).Action is RoutineAction.App or RoutineAction.Website or RoutineAction.Close
                       or RoutineAction.Open or RoutineAction.LinguaFlow || what.Length < 2
                ? what
                : char.ToLower(what[0], Turkish) + what[1..];
        }
        catch (FormatException)
        {
            return what;
        }
    }

    /// <summary>Kuralın eyleminin geçerli olup olmadığı (boş komut ya da bozuk adım değil).</summary>
    public static bool IsValidAction(string action)
    {
        if (action.StartsWith(AutomationRule.CommandPrefix, StringComparison.Ordinal))
        {
            return action.Length > AutomationRule.CommandPrefix.Length + 1;
        }

        try
        {
            _ = RoutineStep.Parse(action);
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    /// <summary>Değer, tetiğin beklediği biçimde mi? Sayılar 1–99 (pil) ve 10–100 (işlemci) arasında olmalı.</summary>
    public static string? NormalizeValue(AutomationTrigger trigger, string value)
    {
        var text = value.Trim().Trim('"', '\'', '“', '”', '%').Trim();
        switch (trigger)
        {
            case AutomationTrigger.Time:
                return RoutineSchedule.Parse(text)?.Format();
            case AutomationTrigger.BatteryBelow:
                return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var battery) && battery is >= 1 and <= 99
                    ? battery.ToString(CultureInfo.InvariantCulture)
                    : text.Length == 0 ? "20" : null;
            case AutomationTrigger.CpuAbove:
                return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var cpu) && cpu is >= 10 and <= 100
                    ? cpu.ToString(CultureInfo.InvariantCulture)
                    : text.Length == 0 ? "90" : null;
            case AutomationTrigger.InternetLost or AutomationTrigger.InternetBack:
                return "";
            default:
                return text.Length is >= 2 and <= 60 ? text : null;
        }
    }
}

/// <summary>
/// Otomasyon kuralları: D:\Friday\data\automations.json. Kurallar bilgisayardan çıkmaz; çalışma sayısı ve son çalışma
/// anı da burada tutulur (sayfada gösterilir).
/// </summary>
public sealed class AutomationBook : IRestorableStore
{
    /// <summary>Bir kullanıcıda tutulacak en çok kural.</summary>
    public const int Limit = 100;

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private readonly string _file;
    private readonly object _gate = new();
    private readonly List<AutomationRule> _rules;

    public AutomationBook(string file)
    {
        _file = file;
        try
        {
            _rules = File.Exists(file) ? JsonSerializer.Deserialize<List<AutomationRule>>(File.ReadAllText(file), Options) ?? [] : [];
        }
        catch (JsonException)
        {
            _rules = [];
        }
    }

    public event EventHandler? Changed;

    /// <inheritdoc/>
    public string Title => "otomasyonlar";

    /// <inheritdoc/>
    public void Restore(string file, string? content)
    {
        lock (_gate)
        {
            _rules.Clear();
            _rules.AddRange(content is null ? [] : JsonSerializer.Deserialize<List<AutomationRule>>(content, Options) ?? []);
            UndoLog.WriteBack(file, content);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public IReadOnlyList<AutomationRule> Rules
    {
        get
        {
            lock (_gate)
            {
                return [.. _rules];
            }
        }
    }

    public IReadOnlyList<AutomationRule> Active(AutomationTrigger trigger)
    {
        lock (_gate)
        {
            return [.. _rules.Where(rule => rule.Enabled && rule.Trigger == trigger)];
        }
    }

    public AutomationRule? Find(string id)
    {
        lock (_gate)
        {
            return _rules.FirstOrDefault(rule => rule.Id == id);
        }
    }

    /// <summary>Kuralı ekler; aynı tetik, değer ve eylemle bir kural varsa onu açar ve döndürür.</summary>
    public AutomationRule Add(AutomationRule rule)
    {
        lock (_gate)
        {
            var same = _rules.FindIndex(existing => AutomationConflicts.SameRule(existing, rule));
            if (same >= 0)
            {
                _rules[same] = _rules[same] with { Enabled = true, Stopped = null, Silent = rule.Silent };
                Save();
                return _rules[same];
            }

            if (_rules.Count >= Limit)
            {
                // Önce kapalı bir kural, yoksa en uzun süredir çalışmamış olan çıkar.
                _rules.Remove(_rules.FirstOrDefault(existing => !existing.Enabled) ?? _rules.MinBy(existing => existing.LastFired ?? existing.Created)!);
            }

            _rules.Add(rule);
            Save();
            return rule;
        }
    }

    public bool Remove(string id)
    {
        lock (_gate)
        {
            if (_rules.RemoveAll(rule => rule.Id == id) == 0)
            {
                return false;
            }

            Save();
            return true;
        }
    }

    /// <summary>Kuralı açar ya da kapatır; açılınca döngü korumasının notu silinir.</summary>
    public AutomationRule? SetEnabled(string id, bool enabled, string? stopped = null)
    {
        lock (_gate)
        {
            var index = _rules.FindIndex(rule => rule.Id == id);
            if (index < 0)
            {
                return null;
            }

            _rules[index] = _rules[index] with { Enabled = enabled, Stopped = enabled ? null : stopped };
            Save();
            return _rules[index];
        }
    }

    public AutomationRule? MarkFired(string id, DateTime at)
    {
        lock (_gate)
        {
            var index = _rules.FindIndex(rule => rule.Id == id);
            if (index < 0)
            {
                return null;
            }

            _rules[index] = _rules[index] with { LastFired = at, FireCount = _rules[index].FireCount + 1 };
            Save();
            return _rules[index];
        }
    }

    /// <summary>Sözle anılan kuralı bulur: tetik değerinde, eyleminde ya da açıklamasında geçen söz.</summary>
    public IReadOnlyList<AutomationRule> Matching(string words)
    {
        var needle = Fold(words);
        if (needle.Length < 2)
        {
            return [];
        }

        lock (_gate)
        {
            return [.. _rules.Where(rule => Fold(rule.Value).Contains(needle, StringComparison.Ordinal)
                                            || Fold(rule.Action).Contains(needle, StringComparison.Ordinal)
                                            || Fold(rule.Describe()).Contains(needle, StringComparison.Ordinal))];
        }
    }

    /// <summary>Karşılaştırma için: küçük harf, Türkçe harfler sadeleşir, yalnızca harf ve rakam kalır.</summary>
    public static string Fold(string text) => new(text.ToLower(CultureInfo.GetCultureInfo("tr-TR"))
        .Replace('ı', 'i').Replace('ğ', 'g').Replace('ü', 'u').Replace('ş', 's').Replace('ö', 'o').Replace('ç', 'c')
        .Where(char.IsLetterOrDigit).ToArray());

    private void Save()
    {
        UndoLog.Touching(this, _file);
        Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
        File.WriteAllText(_file, JsonSerializer.Serialize(_rules, Options));
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
