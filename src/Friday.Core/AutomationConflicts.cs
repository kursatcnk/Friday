using System.Globalization;
using System.Text.RegularExpressions;

namespace Friday.Core;

/// <summary>Yeni kural kaydedilmeden önce bulunan sorun.</summary>
public enum AutomationConflictKind
{
    /// <summary>Aynı kural zaten var.</summary>
    Duplicate,

    /// <summary>Aynı olaya bağlı başka bir kural var; ikisi birlikte çalışır.</summary>
    SameTrigger,

    /// <summary>Aynı olayda bunun tersini yapan bir kural var (aç ↔ kapat, başlat ↔ durdur, artır ↔ azalt).</summary>
    Opposite,

    /// <summary>Kurallar birbirini tetikleyip döngüye girebilir.</summary>
    Loop
}

public sealed record AutomationConflict(AutomationConflictKind Kind, string Message, AutomationRule? Other);

/// <summary>
/// Kaydetmeden önce kuralı ötekilerle karşılaştırır: aynısı var mı, aynı olayda ters iş yapan kural var mı, bir kuralın
/// eylemi (ör. Discord'u açmak) başka bir kuralı tetikleyip zincir ya da döngü kuruyor mu.
/// </summary>
public static partial class AutomationConflicts
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    public static bool SameTrigger(AutomationRule a, AutomationRule b) =>
        a.Trigger == b.Trigger && (a.Trigger is AutomationTrigger.AppOpened or AutomationTrigger.AppClosed
            ? ReminderStore.AppMatches(a.Value, b.Value)
            : AutomationBook.Fold(a.Value) == AutomationBook.Fold(b.Value));

    public static bool SameRule(AutomationRule a, AutomationRule b) =>
        SameTrigger(a, b) && AutomationBook.Fold(a.Action) == AutomationBook.Fold(b.Action);

    public static IReadOnlyList<AutomationConflict> Find(AutomationRule candidate, IEnumerable<AutomationRule> rules)
    {
        var others = rules.Where(rule => rule.Id != candidate.Id).ToList();
        var found = new List<AutomationConflict>();
        if (others.FirstOrDefault(rule => SameRule(rule, candidate)) is { } same)
        {
            found.Add(new AutomationConflict(AutomationConflictKind.Duplicate,
                same.Enabled ? "Bu kural zaten var." : "Bu kural zaten var ama kapalı; kaydedersem yeniden açarım.", same));
            return found;
        }

        var mine = Effect(candidate.Action);
        foreach (var rule in others.Where(rule => rule.Enabled && SameTrigger(rule, candidate)))
        {
            var theirs = Effect(rule.Action);
            if (mine is { } a && theirs is { } b && a.Target == b.Target && Opposite(a.Verb, b.Verb))
            {
                found.Add(new AutomationConflict(AutomationConflictKind.Opposite,
                    $"Çakışma: “{rule.Spoken()}” kuralı aynı anda bunun tersini yapıyor.", rule));
            }
            else
            {
                found.Add(new AutomationConflict(AutomationConflictKind.SameTrigger,
                    $"{rule.When} çalışan başka bir kural da var ({AutomationText.WhatInSentence(rule.Action)}); ikisi birlikte çalışır.", rule));
            }
        }

        if (Cycle(candidate, others.Where(rule => rule.Enabled).ToList()) is { } chain)
        {
            found.Add(new AutomationConflict(AutomationConflictKind.Loop,
                $"Döngü riski: {string.Join("; ", chain.Select(rule => rule.Spoken()))}. Kural kendini tekrar tekrar tetiklerse durdururum.",
                chain.Count > 1 ? chain[1] : null));
        }

        return found;
    }

    /// <summary>
    /// Adaydan başlayıp yine adaya dönen bir tetikleme zinciri (aday dahil, sırayla); yoksa null. "Spotify açılınca
    /// Spotify'ı aç" gibi kendini tetikleyen kural tek elemanlı zincirdir.
    /// </summary>
    public static IReadOnlyList<AutomationRule>? Cycle(AutomationRule candidate, IReadOnlyList<AutomationRule> rules)
    {
        var all = rules.Append(candidate).ToList();
        var path = new List<AutomationRule> { candidate };
        return Walk(candidate, candidate, all, path, depth: 0) ? path : null;
    }

    private static bool Walk(AutomationRule from, AutomationRule start, List<AutomationRule> all, List<AutomationRule> path, int depth)
    {
        if (depth > 6 || Effect(from.Action) is not { } effect)
        {
            return false;
        }

        // Kapanınca yine kapatmak yeni bir olay doğurmaz (uygulama zaten kapalı); açınca açmak ise pencereyi öne getirir.
        foreach (var next in all.Where(rule => Triggers(effect, rule) && !(effect.Verb == "kapat" && rule.Id == from.Id)))
        {
            if (next.Id == start.Id)
            {
                return true;
            }

            if (path.Any(rule => rule.Id == next.Id))
            {
                continue;
            }

            path.Add(next);
            if (Walk(next, start, all, path, depth + 1))
            {
                return true;
            }

            path.RemoveAt(path.Count - 1);
        }

        return false;
    }

    /// <summary>Bir eylemin olay doğuran etkisi: hangi uygulamayı açıyor ya da kapatıyor.</summary>
    private static bool Triggers((string Verb, string Target) effect, AutomationRule rule) =>
        (effect.Verb, rule.Trigger) switch
        {
            ("ac", AutomationTrigger.AppOpened) or ("kapat", AutomationTrigger.AppClosed) => ReminderStore.AppMatches(rule.Value, effect.Target),
            _ => false
        };

    /// <summary>
    /// Eylemin fiili ve nesnesi: "uygulama:Discord" → (ac, discord), "kapat:Steam" → (kapat, steam), "komut:sesi kıs" →
    /// (azalt, ses), "komut:müziği durdur" → (durdur, muzik). Tanınmayan eylem null.
    /// </summary>
    public static (string Verb, string Target)? Effect(string action)
    {
        if (action.StartsWith(AutomationRule.CommandPrefix, StringComparison.Ordinal))
        {
            var command = action[AutomationRule.CommandPrefix.Length..].Trim().ToLower(Turkish);
            if (VerbObject().Match(command) is not { Success: true } match)
            {
                return null;
            }

            var verb = match.Groups["v"].Value switch
            {
                "aç" or "başlat" or "çalıştır" => "ac",
                "kapat" => "kapat",
                "durdur" or "duraklat" => "durdur",
                "oynat" or "devam ettir" => "baslat",
                "artır" or "arttır" or "yükselt" => "artir",
                "azalt" or "kıs" or "düşür" => "azalt",
                _ => ""
            };
            var target = AutomationBook.Fold(match.Groups["o"].Value);
            if (target is "ses" or "sesi")
            {
                target = "ses";
                verb = verb switch { "ac" => "artir", "kapat" => "azalt", _ => verb };
            }

            return verb.Length == 0 || target.Length < 2 ? null : (verb, target);
        }

        try
        {
            var step = RoutineStep.Parse(action);
            return step.Action switch
            {
                RoutineAction.App => ("ac", AutomationBook.Fold(step.Value)),
                RoutineAction.Close => ("kapat", AutomationBook.Fold(step.Value)),
                RoutineAction.Volume => (step.Number >= 50 ? "artir" : "azalt", "ses"),
                _ => null
            };
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private static bool Opposite(string a, string b) => (a, b) switch
    {
        ("ac", "kapat") or ("kapat", "ac") => true,
        ("baslat", "durdur") or ("durdur", "baslat") => true,
        ("artir", "azalt") or ("azalt", "artir") => true,
        _ => false
    };

    // "spotify'ı aç", "müziği durdur", "sesi kıs", "discord'u kapat": son sözcük fiil, öncesi nesne (ekleri atılır).
    [GeneratedRegex(@"^(?<o>[\p{L}\d .+-]{2,40}?)(?:['’]?(?:[yn]?[ıiuü]|[yn]?[ae]))? (?<v>aç|başlat|çalıştır|kapat|durdur|duraklat|oynat|devam ettir|artır|arttır|yükselt|azalt|kıs|düşür)$")]
    private static partial Regex VerbObject();
}

/// <summary>Kuralın şimdi çalışıp çalışmayacağı.</summary>
public enum AutomationVerdict
{
    Run,

    /// <summary>Son çalışmadan beri bekleme süresi dolmadı; sessizce atlanır.</summary>
    Wait,

    /// <summary>Kısa sürede çok sık tetiklendi: döngü olmasın diye kural durdurulur.</summary>
    Stop
}

/// <summary>
/// Döngü koruması: her tetik türünün bekleme süresi vardır (uygulama açılınca 10 dk, ekranda yazı 2 dk…); yine de bir
/// kural 10 dakikada 5 kez tetiklenirse durdurulur ve kullanıcıya söylenir.
/// </summary>
public sealed class AutomationGuard
{
    public const int Burst = 5;

    public static readonly TimeSpan BurstWindow = TimeSpan.FromMinutes(10);

    private readonly Dictionary<string, Queue<DateTime>> _fires = [];

    public static TimeSpan Cooldown(AutomationTrigger trigger) => trigger switch
    {
        AutomationTrigger.AppOpened => TimeSpan.FromMinutes(10),
        AutomationTrigger.ScreenText => TimeSpan.FromMinutes(2),
        AutomationTrigger.Phrase => TimeSpan.FromSeconds(3),
        AutomationTrigger.Time => TimeSpan.FromMinutes(5),
        _ => TimeSpan.FromMinutes(1)
    };

    public AutomationVerdict Decide(AutomationRule rule, DateTime now)
    {
        if (rule.LastFired is { } last && now - last < Cooldown(rule.Trigger) && now >= last)
        {
            return AutomationVerdict.Wait;
        }

        lock (_fires)
        {
            if (!_fires.TryGetValue(rule.Id, out var fires))
            {
                _fires[rule.Id] = fires = new Queue<DateTime>();
            }

            while (fires.Count > 0 && now - fires.Peek() > BurstWindow)
            {
                fires.Dequeue();
            }

            if (fires.Count >= Burst - 1)
            {
                fires.Clear();
                return AutomationVerdict.Stop;
            }

            fires.Enqueue(now);
            return AutomationVerdict.Run;
        }
    }

    /// <summary>"10 dakikada 5 kez tetiklendi" açıklaması.</summary>
    public static string StopReason => $"{BurstWindow.TotalMinutes:0} dakikada {Burst} kez tetiklendi";
}

/// <summary>
/// Durum değişimi bulucu: bir koşul yanlıştan doğruya döndüğünde bir kez "yükseldi" der. İlk gözlem yalnızca başlangıç
/// durumunu öğrenir (Friday açıldığında pil zaten azsa hemen konuşmaz).
/// </summary>
public sealed class AutomationEdges
{
    private readonly Dictionary<string, bool> _last = [];

    public bool Rose(string key, bool now)
    {
        lock (_last)
        {
            var known = _last.TryGetValue(key, out var before);
            _last[key] = now;
            return known && !before && now;
        }
    }

    public void Forget(string key)
    {
        lock (_last)
        {
            _last.Remove(key);
        }
    }
}
