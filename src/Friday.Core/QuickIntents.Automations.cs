using System.Globalization;
using System.Text.RegularExpressions;

namespace Friday.Core;

/// <summary>Cümleden çıkan otomasyon taslağı (henüz kaydedilmedi; önce kullanıcıya okunur).</summary>
public sealed record AutomationDraft(AutomationTrigger Trigger, string Value, string Action, bool Silent)
{
    public AutomationRule ToRule(DateTime now) => new()
    {
        Trigger = Trigger,
        Value = Value,
        Action = Action,
        Silent = Silent,
        Created = now
    };
}

/// <summary>
/// "Olunca yap" cümleleri: "Spotify açılınca sesi 30 yap", "Discord kapanınca odak modunu aç", "ekranda Göktuğ yazısını
/// görünce hiçbir şey demeden şu videoyu aç", "başlığında YouTube geçince müziği durdur", "her sabah 9'da günün
/// özetini oku", "pil yüzde 20'nin altına düşünce parlaklığı azalt", "işlemci 90'ı geçince haber ver", "internet gidince
/// bana söyle", "Baha deyince sesi kapat". Eylem Friday'e söylenmiş bir komut gibi çalışır; "X de" söyleme, adres
/// açma ise doğrudan adımdır.
/// </summary>
public static partial class QuickIntents
{
    /// <summary>Cümle bir otomasyon kuralı tarifiyse taslağı; değilse null.</summary>
    public static AutomationDraft? Automation(string text)
    {
        var original = AutomationLead().Replace(AddressAnyCase().Replace(text.Trim(), "").Trim(), "").Trim().TrimEnd('.', '!', ' ');
        var lower = original.ToLower(Turkish);
        if (lower.Length < 8 || lower.Length > 300)
        {
            return null;
        }

        // Tek cümleden rutin kurucusu cümleyi anlıyorsa onun kesin adımı kullanılır ("sesi 30 yap" → "ses:30"). Birden
        // çok adım ya da açılış/dönüş zamanlaması rutin olarak kalır ("her sabah bilgisayarı açınca havayı ve takvimi söyle").
        // Uygulama ya da site açan/kapatan tek adım kalıplarla daha iyi anlaşılır ("sesi aç", "sesi kapat" uygulama değildir).
        if (RoutineSentence.Parse(original) is { } plan)
        {
            if (plan.Steps.Count != 1 || PlannedTrigger(plan.Schedule) is not { } planned)
            {
                return null;
            }

            if (!plan.Steps[0].StartsWith("uygulama:", StringComparison.Ordinal) && !plan.Steps[0].StartsWith("site:", StringComparison.Ordinal)
                && !plan.Steps[0].StartsWith("kapat:", StringComparison.Ordinal))
            {
                return new AutomationDraft(planned.Trigger, planned.Value, plan.Steps[0], SilentWords().IsMatch(lower));
            }
        }

        foreach (var (pattern, trigger) in AutomationPatterns)
        {
            if (pattern.Match(lower) is not { Success: true } match)
            {
                continue;
            }

            var action = match.Groups["y"];
            var (kind, value) = TriggerValue(trigger, match, original);
            if (kind is null || value is null)
            {
                return null;
            }

            var step = AutomationAction(kind.Value, value, original.Substring(action.Index, action.Length));
            return step is null ? null : new AutomationDraft(kind.Value, value, step.Value.Action, step.Value.Silent);
        }

        return null;
    }

    /// <summary>Otomasyon isteğini araca çevirir; kural yönetimi sözleri de ("otomasyonlarım", "X kuralını sil") buradan.</summary>
    private static QuickCommand? AutomationCommand(string text)
    {
        var sentence = text.Trim().TrimEnd('.', '!', '?', ' ').ToLower(Turkish);
        sentence = AddressAnyCase().Replace(sentence, "").Trim();
        if (AutomationListRequest().IsMatch(sentence))
        {
            return Command("otomasyon", ("islem", "listele"));
        }

        if (AutomationManageRequest().Match(sentence) is { Success: true } manage)
        {
            var verb = manage.Groups["v"].Value;
            var action = verb.StartsWith("sil", StringComparison.Ordinal) || verb.StartsWith("kaldır", StringComparison.Ordinal) ? "sil"
                : verb.StartsWith("kapat", StringComparison.Ordinal) || verb.StartsWith("durdur", StringComparison.Ordinal) ? "kapat"
                : "ac";
            return Command("otomasyon", ("islem", action), ("deger", manage.Groups["x"].Value.Trim()));
        }

        if (Automation(text) is not { } draft)
        {
            return null;
        }

        return Command("otomasyon", ("islem", "ekle"), ("tetik", AutomationText.Key(draft.Trigger)), ("deger", draft.Value),
            ("eylem", draft.Action), ("sessiz", draft.Silent ? "evet" : ""));
    }

    private static readonly (Regex Pattern, AutomationTrigger Trigger)[] AutomationPatterns =
    [
        (TimeAutomation(), AutomationTrigger.Time),
        (ClockAutomation(), AutomationTrigger.Time),
        (BatteryAutomation(), AutomationTrigger.BatteryBelow),
        (CpuAutomation(), AutomationTrigger.CpuAbove),
        (CpuBusyAutomation(), AutomationTrigger.CpuAbove),
        (InternetLostAutomation(), AutomationTrigger.InternetLost),
        (InternetBackAutomation(), AutomationTrigger.InternetBack),
        (WindowTitleAutomation(), AutomationTrigger.WindowTitle),
        (WindowTitleOpenAutomation(), AutomationTrigger.WindowTitle),
        (ScreenShownAutomation(), AutomationTrigger.ScreenText),
        (ScreenSeenAutomation(), AutomationTrigger.ScreenText),
        (AppClosedAutomation(), AutomationTrigger.AppClosed),
        (AppExitAutomation(), AutomationTrigger.AppClosed),
        (AppOpenedAutomation(), AutomationTrigger.AppOpened),
        (AppEnterAutomation(), AutomationTrigger.AppOpened),
        (CustomCommandRequest(), AutomationTrigger.Phrase)
    ];

    /// <summary>Rutin zamanlamasının otomasyon karşılığı: "uygulama:spotify" ya da "09:00 hergun"; açılış ve dönüş rutindir.</summary>
    private static (AutomationTrigger Trigger, string Value)? PlannedTrigger(string schedule)
    {
        if (schedule.StartsWith("uygulama:", StringComparison.Ordinal))
        {
            var app = schedule["uygulama:".Length..].Trim();
            return AutomationBook.Fold(app) is "bilgisayar" or "bilgisayari" or "pc" or "windows" or "friday"
                ? (AutomationTrigger.Time, RoutineSchedule.Startup)
                : (AutomationTrigger.AppOpened, TurkishGrammar.Capitalize(app));
        }

        return RoutineSchedule.Parse(schedule) is { At: not null, Trigger: null } timed ? (AutomationTrigger.Time, timed.Format()) : null;
    }

    private static (AutomationTrigger? Trigger, string? Value) TriggerValue(AutomationTrigger trigger, Match match, string original)
    {
        string Original(string group) => match.Groups[group] is { Success: true } found
            ? original.Substring(found.Index, found.Length).Trim().Trim(Quotes).Trim()
            : "";

        switch (trigger)
        {
            case AutomationTrigger.Time:
                return (trigger, AutomationClock(match));
            case AutomationTrigger.BatteryBelow:
                return (trigger, AutomationText.NormalizeValue(trigger, match.Groups["n"].Value));
            case AutomationTrigger.CpuAbove:
                return (trigger, AutomationText.NormalizeValue(trigger, match.Groups["n"].Value));
            case AutomationTrigger.InternetLost or AutomationTrigger.InternetBack:
                return (trigger, "");
            case AutomationTrigger.Phrase:
                var phrase = Whitespace().Replace(Original("x"), " ").Trim();
                return phrase.Length < 2 || phrase.Split(' ').Length > 5 ? (null, null) : (trigger, phrase.ToLower(Turkish));
            case AutomationTrigger.AppOpened or AutomationTrigger.AppClosed:
                var app = StripApostrophe(Original("a"));
                var folded = AutomationBook.Fold(app);
                if (trigger == AutomationTrigger.AppOpened && folded is "bilgisayar" or "bilgisayari" or "pc" or "windows" or "friday")
                {
                    return (AutomationTrigger.Time, RoutineSchedule.Startup);
                }

                if (folded is "internet" or "wifi" or "baglanti")
                {
                    return (trigger == AutomationTrigger.AppOpened ? AutomationTrigger.InternetBack : AutomationTrigger.InternetLost, "");
                }

                // "Bunu açınca", "sayfayı açınca", "kapıyı açınca": uygulama adı değil.
                return folded.Length < 2 || app.Split(' ').Length > 4 || NotAnApp().IsMatch(app.ToLower(Turkish)) ? (null, null) : (trigger, app);
            default:
                var words = StripApostrophe(Original("x"));
                return words.Length is < 2 or > 40 ? (null, null) : (trigger, words);
        }
    }

    /// <summary>"Göktuğ'un" → "Göktuğ"; ek kesme işaretinden sonra gelir.</summary>
    private static string StripApostrophe(string text)
    {
        var cut = text.LastIndexOfAny(['\'', '’']);
        return cut > 1 && text.Length - cut <= 5 ? text[..cut] : text;
    }

    /// <summary>Saat kuralının RoutineSchedule değeri: "09:00 hergun", "20:30 haftaici".</summary>
    private static string? AutomationClock(Match match)
    {
        var days = match.Groups["d"].Value;
        var part = match.Groups["p"].Value;
        var period = part.Length > 0 ? part : days;
        var key = days.Contains("hafta içi", StringComparison.Ordinal) ? "haftaici"
            : days.Contains("hafta son", StringComparison.Ordinal) ? "haftasonu"
            : "hergun";
        int hour;
        var minute = 0;
        if (match.Groups["t"] is { Success: true, Value: var clock })
        {
            var pieces = clock.Split(':', '.');
            if (!int.TryParse(pieces[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out hour) || hour > 24
                || (pieces.Length > 1 && (!int.TryParse(pieces[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out minute) || minute > 59)))
            {
                return null;
            }

            if (hour < 12 && (period.Contains("akşam", StringComparison.Ordinal) || period.Contains("öğleden sonra", StringComparison.Ordinal)
                              || (period.Contains("gece", StringComparison.Ordinal) && hour >= 6)))
            {
                hour += 12;
            }

            hour %= 24;
        }
        else
        {
            // "Her sabah", "her akşam": saat söylenmezse alışılmış saat.
            (hour, minute) = period switch
            {
                var text when text.Contains("sabah", StringComparison.Ordinal) => (9, 0),
                var text when text.Contains("öğle", StringComparison.Ordinal) => (12, 30),
                var text when text.Contains("akşam", StringComparison.Ordinal) => (20, 0),
                var text when text.Contains("gece", StringComparison.Ordinal) => (23, 0),
                _ => (-1, 0)
            };
            if (hour < 0)
            {
                return null;
            }
        }

        return string.Create(CultureInfo.InvariantCulture, $"{hour:00}:{minute:00} {key}");
    }

    /// <summary>
    /// Eylem: "… de" söyleme adımı, adres varsa site adımı, "haber ver" olayı söyleyen adım, gerisi komut. "Hiçbir şey
    /// demeden" sessiz yapar. "Hatırlat" ile biten cümleler koşullu hatırlatmanındır; null döner.
    /// </summary>
    private static (string Action, bool Silent)? AutomationAction(AutomationTrigger trigger, string value, string text)
    {
        var original = text.Trim().TrimStart(',', ':', ' ').Trim();
        var silent = false;
        while (true)
        {
            var lowered = original.ToLower(Turkish);
            if (SilentWords().Match(lowered) is { Success: true } quiet)
            {
                silent = true;
                original = (original[..quiet.Index] + " " + original[(quiet.Index + quiet.Length)..]).Trim().Trim(',').Trim();
                continue;
            }

            if (ActionLead().Match(lowered) is { Success: true, Length: > 0 } lead)
            {
                original = original[lead.Length..].Trim();
                continue;
            }

            break;
        }

        var lower = original.ToLower(Turkish);
        if (lower.Length < 2 || lower.EndsWith("hatırlat", StringComparison.Ordinal) || lower.EndsWith("hatırlatır mısın", StringComparison.Ordinal))
        {
            return null;
        }

        if (NoticeAction().IsMatch(lower))
        {
            // "İnternet gelince haber ver" tek seferlik bir nöbettir; nöbet aracı karşılar.
            return trigger == AutomationTrigger.InternetBack ? null : ($"soyle:{AutomationNotice(trigger, value)}", false);
        }

        if (SayAction().Match(lower) is { Success: true } say)
        {
            var words = original.Substring(say.Groups["s"].Index, say.Groups["s"].Length).Trim().Trim(Quotes).Trim();
            return words.Length == 0 ? null : ($"soyle:{TurkishGrammar.Capitalize(words)}", silent);
        }

        if (WebAddress().Match(original) is { Success: true } address && OpensSomething().IsMatch(lower))
        {
            return ($"site:{address.Value.TrimEnd('.', ',')}", silent);
        }

        var command = RequestForm().Replace(lower, "${v}");
        command = Whitespace().Replace(command, " ").Trim();
        // "Her gece 23'te yatmak istiyorum", "her sabah vitamin içmeyi takip etmek istiyorum": dilek, komut değil.
        return command.Length < 2 || Wish().IsMatch(command) ? null : (AutomationRule.CommandPrefix + command, silent);
    }

    /// <summary>"Haber ver" denince söylenecek söz.</summary>
    private static string AutomationNotice(AutomationTrigger trigger, string value) => trigger switch
    {
        AutomationTrigger.Time => "Saat geldi.",
        AutomationTrigger.AppOpened => $"{TurkishGrammar.Capitalize(value)} açıldı.",
        AutomationTrigger.AppClosed => $"{TurkishGrammar.Capitalize(value)} kapandı.",
        AutomationTrigger.WindowTitle => $"“{value}” başlıklı pencere öne geldi.",
        AutomationTrigger.ScreenText => $"Ekranda “{value}” göründü.",
        AutomationTrigger.Phrase => $"“{value}” dedin.",
        AutomationTrigger.BatteryBelow => $"Pil yüzde {value}'in altına indi; şarja takmak isteyebilirsin.",
        AutomationTrigger.CpuAbove => $"İşlemci yarım dakikadır yüzde {value}'ın üstünde çalışıyor.",
        AutomationTrigger.InternetLost => "İnternet bağlantısı gitti.",
        _ => "İnternet geri geldi."
    };

    // "Bir kural ekle:", "otomasyon kur:", "bundan sonra", "artık", "lütfen": baştaki giriş sözleri.
    [GeneratedRegex(@"^(?:(?:bir )?(?:kural|otomasyon)(?: ekle| kur| oluştur| yap)?[:,]\s*|bundan sonra\s+|bundan böyle\s+|artık\s+|lütfen\s+|şöyle bir şey yap[:,]?\s*)+", RegexOptions.IgnoreCase)]
    private static partial Regex AutomationLead();

    [GeneratedRegex(@"^(?:o zaman|bana|lütfen|hemen|otomatik(?: olarak)?|sen|direkt|direk|da|de)\b[,]?\s*")]
    private static partial Regex ActionLead();

    [GeneratedRegex(@"(?:hiç ?bir şey|bir şey|hiçbir söz|hiç) (?:demeden|söylemeden|sormadan|konuşmadan)|sessizce|sesini çıkarmadan|ses çıkarmadan")]
    private static partial Regex SilentWords();

    [GeneratedRegex(@"^(?:haber ver|bana haber ver|bildir|bana bildir|söyle|bana söyle|uyar|beni uyar|haberim olsun)$")]
    private static partial Regex NoticeAction();

    [GeneratedRegex(@"(?:https?://|www\.)\S+")]
    private static partial Regex WebAddress();

    [GeneratedRegex(@"(?:aç|oynat|başlat|göster)$")]
    private static partial Regex OpensSomething();

    // "açmanı istiyorum" → "aç", "kapatır mısın" → "kapat", "söyler misin" → "söyle".
    [GeneratedRegex(@"(?<v>\p{L}+?)(?:man[ıi]|men[i]) istiyorum$|(?<v>\p{L}+?)(?:ar|er|ır|ir|ur|ür) m[ıiuü]s[ıiuü]n$")]
    private static partial Regex RequestForm();

    [GeneratedRegex(@"(?:istiyorum|isterim|istiyoruz|lazım|gerekiyor|gerek|olur mu|ne dersin)$")]
    private static partial Regex Wish();

    [GeneratedRegex(@"^(?:bunu|şunu|onu|sayfayı|kapıyı|pencereyi|gözümü|gözlerimi|ağzımı|kitabı|defteri|bilgisayarın kapağını|ışığı|ekranı)$")]
    private static partial Regex NotAnApp();

    [GeneratedRegex(@"^(?<d>her gün|hergün|her sabah|her akşam|her gece|her öğlen?|her öğleden sonra|hafta içi(?: her gün)?|her hafta içi|hafta ?sonu|hafta ?sonları|her hafta ?sonu)(?: (?<p>sabah|akşam|gece|öğlen?|öğleden sonra))?(?: saat)?(?: (?<t>\d{1,2}(?:[:.]\d{2})?)(?:['’]?(?:da|de|ta|te|ye|ya|e|a))?)?(?: olunca| olduğunda| gelince)?[,]? (?<y>.+)$")]
    private static partial Regex TimeAutomation();

    [GeneratedRegex(@"^(?:her gün )?saat (?<t>\d{1,2}(?:[:.]\d{2})?)(?:['’]?(?:e|a|ye|ya|ı|i|u|ü))? (?:olunca|olduğunda|gelince|geldiğinde|olursa)[,]? (?<y>.+)$")]
    private static partial Regex ClockAutomation();

    [GeneratedRegex(@"^(?:ne zaman )?(?:pil(?:im)?|şarj(?:ım)?|batarya(?:m)?)(?: seviyesi| seviyem)?(?: (?:yüzde ?|%)(?<n>\d{1,2})| (?<n>\d{1,2}))?(?:['’]?\p{L}{1,3})?(?: (?:altına|aşağısına|aşağı))? (?:düşünce|düştüğünde|düşerse|inince|indiğinde|inerse|azalınca|azaldığında|azalırsa|bitmek üzereyken|bitmeye yakın(?:ken)?|bitince|biterken|zayıflayınca)[,]? (?<y>.+)$")]
    private static partial Regex BatteryAutomation();

    [GeneratedRegex(@"^(?:ne zaman )?(?:işlemci|cpu)(?: kullanımı| yükü)?(?: (?:yüzde ?|%)(?<n>\d{1,3})| (?<n>\d{1,3}))(?:['’]?\p{L}{1,3})?(?: (?:üstüne|üzerine))? (?:çıkınca|çıktığında|çıkarsa|geçince|geçtiğinde|geçerse|aşınca|aştığında|aşarsa)[,]? (?<y>.+)$")]
    private static partial Regex CpuAutomation();

    [GeneratedRegex(@"^(?:ne zaman )?(?:işlemci|cpu|bilgisayar)(?: çok)? (?:yüklenince|yüklendiğinde|zorlanınca|zorlandığında|kasınca|kastığında|tavan yapınca)[,]? (?<y>.+)$")]
    private static partial Regex CpuBusyAutomation();

    [GeneratedRegex(@"^(?:ne zaman )?(?:internet|bağlantı|wi-?fi|ağ)(?: bağlantısı| bağlantım)? (?:gidince|gittiğinde|giderse|kopunca|koptuğunda|koparsa|kesilince|kesildiğinde|kesilirse|düşünce|düştüğünde)[,]? (?<y>.+)$")]
    private static partial Regex InternetLostAutomation();

    [GeneratedRegex(@"^(?:ne zaman )?(?:internet|bağlantı|wi-?fi|ağ)(?: bağlantısı| bağlantım)? (?:geri )?(?:gelince|geldiğinde|gelirse|bağlanınca|bağlandığında|düzelince|düzeldiğinde)[,]? (?<y>.+)$")]
    private static partial Regex InternetBackAutomation();

    [GeneratedRegex(@"^(?:ne zaman )?(?:pencere |sekme )?(?:başlığında|başlıkta|adında) (?<x>.{2,40}?)(?: yazısı| sözü| kelimesi)? (?:geçince|geçtiğinde|geçerse|olunca|olduğunda|görününce|yazınca)[,]? (?<y>.+)$")]
    private static partial Regex WindowTitleAutomation();

    [GeneratedRegex(@"^(?:ne zaman )?(?:başlığında|adında) (?<x>.{2,40}?) (?:geçen|olan|yazan) (?:bir )?(?:pencere|sekme) (?:açılınca|açıldığında|öne gelince)[,]? (?<y>.+)$")]
    private static partial Regex WindowTitleOpenAutomation();

    [GeneratedRegex(@"^(?:ne zaman )?(?:ekranda|ekranımda|ekrana)(?: bir yerde)? (?<x>.{2,40}?)(?: diye bir şey| diye bir yazı| yazısı| yazan bir şey| uyarısı| hatası| kelimesi| ismi| adı)? (?:çıkınca|çıktığında|çıkarsa|belirince|belirdiğinde|görününce|göründüğünde|görünürse|yazınca|yazdığında|gelince|geldiğinde)[,]? (?<y>.+)$")]
    private static partial Regex ScreenShownAutomation();

    [GeneratedRegex(@"^(?:ne zaman )?(?:ekranda |ekranımda )?(?<x>.{2,40}?)(?: diye bir şey| yazısını| ismini| adını| kelimesini| sözünü| ifadesini| yazan bir şey)? (?:görünce|gördüğünde|gördüğün an(?:da)?|gördüğün zaman|görürsen|görüldüğünde)[,]? (?<y>.+)$")]
    private static partial Regex ScreenSeenAutomation();

    [GeneratedRegex(@"^(?:ne zaman |her )?(?<a>[\p{L}\d .+'’-]{2,30}?) (?:kapanınca|kapandığında|kapanırsa|kapandığı an(?:da)?|kapandığı zaman|kapatınca|kapattığımda|kapatırsam|kapattığım an(?:da)?|kapattığım zaman)[,]? (?<y>.+)$")]
    private static partial Regex AppClosedAutomation();

    [GeneratedRegex(@"^(?:ne zaman )?(?<a>[\p{L}\d .+-]{2,30}?)['’]?(?:dan|den|tan|ten) (?:çıkınca|çıktığımda|çıkarsam|çıktığım an(?:da)?)[,]? (?<y>.+)$")]
    private static partial Regex AppExitAutomation();

    [GeneratedRegex(@"^(?:ne zaman |her )?(?<a>[\p{L}\d .+'’-]{2,30}?) (?:açılınca|açıldığında|açılırsa|açıldığı an(?:da)?|açıldığı zaman|açınca|açtığımda|açarsam|açtığım an(?:da)?|açtığım zaman|başlayınca|başladığında|öne gelince|öne geldiğinde)[,]? (?<y>.+)$")]
    private static partial Regex AppOpenedAutomation();

    [GeneratedRegex(@"^(?:ne zaman )?(?<a>[\p{L}\d .+-]{2,30}?)['’]?(?:ya|ye|na|ne|a|e) (?:girince|girdiğimde|girersem|girdiğim an(?:da)?)[,]? (?<y>.+)$")]
    private static partial Regex AppEnterAutomation();

    [GeneratedRegex(@"^(?:otomasyonlar(?:ım)?|kurallar(?:ım)?|otomasyon kurallar(?:ım)?)(?: neler| hangileri| listesi)?$|^(?:otomasyonları|kuralları|otomasyonlarımı|kurallarımı) (?:listele|say|oku|göster)$|^hangi otomasyonlar(?:ım)? var$")]
    private static partial Regex AutomationListRequest();

    [GeneratedRegex(@"^(?<x>.{2,40}?) (?:otomasyonunu|kuralını|otomasyonu|kuralı) (?<v>sil|kaldır|kapat|durdur|aç|aktif et|etkinleştir|yeniden aç|tekrar aç)$")]
    private static partial Regex AutomationManageRequest();
}
