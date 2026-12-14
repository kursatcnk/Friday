using System.Globalization;
using System.Text.RegularExpressions;

namespace Friday.Core;

/// <summary>Kalıbı belli bir komutun doğrudan çalıştırılacak aracı.</summary>
/// <param name="Tentative">
/// Kalıp tuttu ama komutun gerçekten yapılabileceği araçta anlaşılır (ör. "X'i aç"ta X bir uygulama mı?). Araç
/// yapamazsa soru dil modeline gider.
/// </param>
public sealed record QuickCommand(string Tool, IReadOnlyDictionary<string, string> Arguments, bool Tentative = false);

/// <summary>
/// Günlük komutların çoğu kalıptır: "saat kaç", "yarın hava nasıl", "dolar kaç", "sesi kıs", "10 dakika sonra
/// hatırlat", "Spotify'ı aç". Bunlar dil modeline hiç sorulmadan tanınır ve yarım saniyenin altında cevaplanır; model
/// böyle bir soruda önce düşünüp sonra araç çağırdığı için 3–8 sn harcıyordu. Kalıba uymayan her şey modele gider.
/// </summary>
public static partial class QuickIntents
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>"dışarıda hava nasıl" gibi cümlelerde şehir sanılmaması gereken sözcükler.</summary>
    private static readonly HashSet<string> NotCities = ["dışarı", "bura", "ora", "şura", "ev", "iş", "ofis", "hava"];

    private static readonly Dictionary<string, int> Ones = new()
    {
        ["bir"] = 1, ["iki"] = 2, ["üç"] = 3, ["dört"] = 4, ["beş"] = 5, ["altı"] = 6, ["yedi"] = 7, ["sekiz"] = 8, ["dokuz"] = 9
    };

    private static readonly Dictionary<string, int> Tens = new()
    {
        ["on"] = 10, ["yirmi"] = 20, ["otuz"] = 30, ["kırk"] = 40, ["elli"] = 50, ["altmış"] = 60, ["yetmiş"] = 70, ["seksen"] = 80, ["doksan"] = 90
    };

    /// <param name="routines">Tanımlı rutinlerin adları ("çalışma modu", "mola"…).</param>
    /// <param name="triggers">Özel komutların ifadeleri ("baha"); cümlenin herhangi bir yerinde geçince çalışır.</param>
    public static QuickCommand? Match(string text, IEnumerable<string>? routines = null, IEnumerable<string>? triggers = null)
    {
        var routineNames = routines?.ToList();
        var triggerNames = triggers?.ToList();
        return MatchOnce(text, routineNames, triggerNames)
               ?? (TimeAfterVerb(text) is { } moved && MatchOnce(moved, routineNames, triggerNames) is { Tool: "hatirlatici", Tentative: false } reordered
                   ? reordered
                   : null)
               ?? AboutTheDocument(text, routineNames, triggerNames);
    }

    /// <summary>
    /// "Kısaca bu pdf'i analiz eder misin? Ne anlatıyor?": son cümle tek başına bir şey söylemiyor; istek bir önceki
    /// cümlede. Yalnızca önündeki belgeye dair isteklerde önceki cümleye bakılır.
    /// </summary>
    private static QuickCommand? AboutTheDocument(string text, List<string>? routines, List<string>? triggers)
    {
        var parts = SentenceBreak().Split(text.Trim()).Where(part => part.Trim().Length > 0).ToArray();
        return parts.Length > 1 && DocumentTail().IsMatch(Normalize(parts[^1]))
            && MatchOnce(string.Join(". ", parts[..^1]), routines, triggers) is { Tool: "onumdeki" } front
            ? front
            : null;
    }

    [GeneratedRegex(@"^(?:peki |yani )?(?:ne anlatıyor|ne diyor|ne yazıyor|ne hakkında|içinde ne var|neler var|ne istiyor)$")]
    private static partial Regex DocumentTail();

    /// <summary>
    /// Fiilden sonra söylenen zaman öne alınır: "kira ödemesini her ay hatırlatsana ayın beşinde" → "her ayın 5'inde kira
    /// ödemesini hatırlat", "faturayı hatırlat yarın sabah" → "yarın sabah faturayı hatırlat". Hızlı yol bu sırayı
    /// tanımıyordu; model de ara sıra gizlice düşünüp 20 sn susuyor ya da kira tutarını soruyordu.
    /// </summary>
    public static string? TimeAfterVerb(string text)
    {
        var match = TrailingTime().Match(text.Trim());
        if (!match.Success)
        {
            return null;
        }

        var when = TurkishTime.Spoken(match.Groups["t"].Value.Trim().ToLower(Turkish));
        if (when.Split(' ').Length > 4 || TurkishTime.Parse(when, DateTime.Now) is null && !MonthDay().IsMatch(when))
        {
            return null;
        }

        var what = match.Groups["x"].Value.Trim().TrimEnd(',');
        if (MonthDay().IsMatch(when) && EveryMonth().IsMatch(what))
        {
            // "her ay … ayın 5'inde" → "her ayın 5'inde …".
            return $"her {when} {EveryMonth().Replace(what, " ").Trim()} hatırlat";
        }

        return $"{when} {what} hatırlat";
    }

    [GeneratedRegex(@"^(?<x>.+?),? (?:hatırlat|hatırlatsana|hatırlatır mısın|hatırlatırsın|unutturma)[,]? (?<t>[^,.!?]+?)[.!?]?$", RegexOptions.IgnoreCase)]
    private static partial Regex TrailingTime();

    [GeneratedRegex(@"\b(?:ekle|yaz|kaydet|sil|kapat|gönder|başlat|kur|listeye|yapılacaklara|notlarıma)\b")]
    private static partial Regex CommandVerb();

    private const string DayOrHour = @"(?:bugün|yarın|öbür gün|pazartesi|salı|çarşamba|perşembe|cumartesi|cuma|pazar|(?:saat )?\d{1,2}(?:[:.]\d{2})?)(?:['’]?(?:de|da|te|ta|ye|ya|e|a))?";

    [GeneratedRegex(@"^(?:[^,]+, ?)?(?<x>\p{L}[\p{L}'’]*(?: \p{L}[\p{L}'’]*){0,2}) (?<old>" + DayOrHour + @") değil,? (?<new>(?:(?:bugün|yarın|öbür gün|pazartesi|salı|çarşamba|perşembe|cumartesi|cuma|pazar)(?: günü)? ?)?(?:(?:sabah|öğleden sonra|öğlen|akşam|gece) ?)?(?:(?:saat )?\d{1,2}(?:[:.]\d{2})?)?(?:['’]?(?:de|da|te|ta|ye|ya|e|a))?)(?:'?(?:dı|di|du|dü|ydı|ydi))?$")]
    private static partial Regex NotThenButThis();

    [GeneratedRegex(@"^ayın \d{1,2}")]
    private static partial Regex MonthDay();

    [GeneratedRegex(@"(?:^| )her ay(?: |$)")]
    private static partial Regex EveryMonth();

    private static QuickCommand? MatchOnce(string text, IReadOnlyList<string>? routines, IReadOnlyList<string>? triggers)
    {
        if (TypeText(text) is { } type)
        {
            return type;
        }

        if (ClipboardPasteOrdinal(text) is { } paste)
        {
            return paste;
        }

        if (SnippetDefinition(text) is { } snippet)
        {
            return Command("kisaltma", ("islem", "ekle"), ("ad", snippet.Name), ("metin", snippet.Text));
        }

        if (CustomCommand(text) is { } custom)
        {
            return Command("ozel_komut", ("ifade", custom.Phrase), ("adim", custom.Step));
        }

        // "Spotify açılınca sesi 30 yap", "ekranda X görünce Y": olunca-yap kuralı. Genel kalıplardan önce bakılır;
        // yoksa "Spotify açılınca Discord'u aç" düz uygulama açma sanılır.
        if (AutomationCommand(text) is { } automation)
        {
            return automation;
        }

        if (LearningCommand(text) is { } learning)
        {
            return learning;
        }

        if (WritingRequest(text) is { } writing)
        {
            return writing;
        }

        var sentence = Normalize(text);
        if (sentence.Length == 0)
        {
            return null;
        }

        return Cased(text, MatchNormalized(text, sentence, routines, triggers));
    }

    /// <summary>Metin taşıyan argümanlar: küçük harfe çevrilmiş cümleden alınsalar da asıl yazılışlarına döndürülür.</summary>
    private static readonly string[] TextArguments = ["metin", "oge", "not", "aciklama", "bilgi", "icerik", "alici", "istek"];

    /// <summary>
    /// Komutlar küçük harfli cümleden çıkarılır; "Ela'yı yüzmeden al" hatırlatması "ela'yı yüzmeden al" diye kaydedilip
    /// okunuyordu. Metin argümanı asıl cümlede (Türkçe büyük/küçük harf farkı gözetmeden) aynen geçiyorsa oradaki yazılışı alınır.
    /// </summary>
    internal static QuickCommand? Cased(string original, QuickCommand? command)
    {
        if (command is null || !command.Arguments.Keys.Any(TextArguments.Contains))
        {
            return command;
        }

        var arguments = new Dictionary<string, string>(command.Arguments);
        foreach (var key in TextArguments)
        {
            if (!arguments.TryGetValue(key, out var value) || value.Length < 2)
            {
                continue;
            }

            if (Turkish.CompareInfo.IndexOf(original, value, CompareOptions.IgnoreCase) is var at and >= 0)
            {
                arguments[key] = original.Substring(at, value.Length);
            }
            else
            {
                // Metin cümleden dönüştürülerek çıkarıldıysa ("…gününün 5 Ağustos olduğunu" → "…günü 5 Ağustos") her sözcüğün
                // cümledeki yazılışı alınır: "mert'in" değil "Mert'in".
                var words = original.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(word => word.Trim(',', '.', '!', '?', ':', ';')).ToList();
                arguments[key] = string.Join(' ', value.Split(' ').Select(word =>
                    words.FirstOrDefault(said => Turkish.CompareInfo.Compare(said, word, CompareOptions.IgnoreCase) == 0) ?? word));
            }
        }

        return command with { Arguments = arguments };
    }

    private static QuickCommand? MatchNormalized(string text, string sentence, IEnumerable<string>? routines, IEnumerable<string>? triggers)
    {
        // "Bu sayfayı sesli oku" önündeki belgeyi açıklama değil, sesli okuma isteğidir; Front'tan önce bakılır.
        return ReadAloudCommand(sentence)
            ?? Interpreter(sentence)
            ?? Captions(sentence)
            ?? FileHistoryRequest(sentence)
            ?? PhoneSend(sentence)
            ?? Chat(sentence)
            ?? Front(sentence)
            ?? WindowsSetting(sentence)
            ?? ShowOnScreen(sentence)
            ?? Steam(sentence)
            ?? VoiceTest(sentence)
            ?? CameraLook(sentence)
            ?? DaySpanQuestion(sentence)
            ?? AgendaBatch(sentence)
            ?? AgendaAdd(sentence)
            ?? Email(sentence)
            ?? RoutineCreate(sentence)
            ?? Tidy(sentence)
            ?? (DuplicateRequest().Match(sentence) is { Success: true } copies ? Command("kopyalar", ("yer", copies.Groups["p"].Value.StartsWith("masaüst", StringComparison.Ordinal) ? "masaustu" : copies.Groups["p"].Value.StartsWith("indir", StringComparison.Ordinal) ? "indirilenler" : "")) : null)
            ?? (NotificationQuestion().IsMatch(sentence) ? Command("bildirimler") : null)
            ?? Reading(sentence)
            ?? Closing(sentence)
            ?? Trigger(sentence, triggers ?? [])
            ?? StatusReport(sentence)
            ?? SystemControl(sentence)
            ?? Watch(sentence)
            ?? Luck(sentence)
            ?? Stopwatch(sentence)
            ?? Selection(sentence)
            ?? Dictation(sentence)
            ?? Deep(sentence)
            ?? Creative(sentence)
            ?? Triggers(sentence)
            ?? Quiet(sentence)
            ?? ScreenTime(sentence)
            ?? Workspace(sentence)
            ?? WindowLayout(sentence)
            ?? News(sentence)
            ?? Research(sentence)
            ?? CalendarQuestion(sentence)
            ?? Downloads(sentence)
            ?? DayEnd(sentence)
            ?? Hearing(sentence)
            ?? Pronounce(sentence)
            ?? Style(sentence)
            ?? TimelineQuestion(sentence)
            ?? PastDayQuestion(sentence)
            ?? Recall(sentence)
            ?? Undo(sentence)
            ?? Life(sentence)
            ?? Snippets(sentence)
            ?? Planning(sentence)
            ?? Bills(sentence)
            ?? Alerts(sentence)
            ?? Todo(sentence)
            ?? RecurringReminder(sentence)
            ?? Ambient(sentence)
            ?? ClipboardHistory(sentence)
            ?? FoundFileAgain(sentence)
            ?? Homework(sentence)
            ?? FileOpen(sentence)
            ?? Repeat(sentence)
            ?? CurrencyConversion(sentence)
            ?? WakeUp(sentence)
            ?? Spotify(sentence)
            ?? Video(sentence)
            ?? Clock(sentence)
            ?? Weather(sentence)
            ?? Currency(sentence)
            ?? AppVolume(sentence)
            ?? Volume(sentence)
            ?? Media(sentence)
            ?? ReminderAt(sentence)
            ?? Timer(sentence)
            ?? Reminders(sentence)
            ?? Notes(sentence)
            ?? Calculation(text)
            ?? Countdown(text)
            ?? Rhythm(sentence)
            ?? Routine(sentence, routines ?? [])
            ?? SnippetUse(sentence)
            ?? BillPaid(sentence)
            ?? HabitDone(sentence)
            ?? TodoDone(sentence)
            ?? CloseApp(sentence)
            ?? App(sentence)
            ?? DoneSaid(sentence)
            ?? ReminderWithoutTime(sentence);
    }

    /// <summary>
    /// "Annemi aradım", "raporu gönderdim", "mail attım": birinci tekil geçmiş zamanlı kısa bir cümle açık bir işi
    /// karşılıyor olabilir (bkz. <see cref="DoneStatement"/>). Kesin değildir: eşleşen iş yoksa soru dil modeline gider.
    /// </summary>
    /// <summary>
    /// "Annemi aramayı hatırlat", "faturayı ödemeyi unutma": zaman söylenmemiş. Friday ne zaman diye sorar; sonraki söz
    /// ("akşam 9'da") bununla birleşip hatırlatma kurulur. Eskiden model kendisi bir saat uyduruyordu (yarın 09:00, 23:59,
    /// "1 dakikalık zamanlayıcı").
    /// </summary>
    private static QuickCommand? ReminderWithoutTime(string sentence) =>
        UntimedReminder().Match(sentence) is { Success: true } match && match.Groups["x"].Value.Trim() is { Length: > 3 } what
            && !TimeHint().IsMatch(what) && what is not ("bunu" or "şunu" or "onu" or "beni")
            ? Command("hatirlatici", ("islem", "sor"), ("metin", what))
            : null;

    [GeneratedRegex(@"^(?<x>.+?) (?:hatırlat|hatırlatır mısın|hatırlatsana|hatırlatırsın|unutma|unutturma)$")]
    private static partial Regex UntimedReminder();

    [GeneratedRegex(@"\d|\b(?:sabah|öğlen|öğle|akşam|gece|yarın|yarından|bugün|haftasonu|saat|dakika|gün|hafta|ay|pazartesi|salı|çarşamba|perşembe|cuma|cumartesi|pazar|sonra|önce|her|bir|iki|üç|beş|on|yarım|dönünce|gelince|açılınca|açınca|olunca|bitince)\b")]
    private static partial Regex TimeHint();

    private static QuickCommand? DoneSaid(string sentence) =>
        sentence.Split(' ').Length is >= 2 and <= 7 && DoneStatement.IsDoneStatement(sentence)
            ? new QuickCommand("yapilacak", new Dictionary<string, string> { ["islem"] = "yaptim", ["metin"] = sentence }, Tentative: true)
            : null;

    /// <summary>"5", "beş", "on beş", "yarım", "bir buçuk", "iki buçuk" → sayı.</summary>
    public static double? ParseNumber(string text)
    {
        var words = text.Trim().ToLower(Turkish).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
        {
            return null;
        }

        if (words is ["yarım"])
        {
            return 0.5;
        }

        if (double.TryParse(words[0].Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var digits))
        {
            return words.Length == 1 ? digits : words is [_, "buçuk"] ? digits + 0.5 : null;
        }

        double total = 0;
        var matched = false;
        foreach (var word in words)
        {
            if (word == "buçuk" && matched)
            {
                total += 0.5;
            }
            else if (Ones.TryGetValue(word, out var one))
            {
                total += one;
                matched = true;
            }
            else if (Tens.TryGetValue(word, out var ten))
            {
                total += ten;
                matched = true;
            }
            else
            {
                return null;
            }
        }

        return matched ? total : null;
    }

    /// <summary>
    /// Yalnızca son cümleye bakılır ("İyiyim. YouTube'dan X aç." → "YouTube'dan X aç"). Hitap, nezaket sözleri ve
    /// noktalama atılır; "dinlemek istiyorum", "açar mısın", "çal" gibi biçimler "aç"a çevrilir.
    /// </summary>
    internal static string Normalize(string text)
    {
        var sentences = SentenceBreak().Split(text.Trim()).Where(part => part.Trim().Length > 0).ToArray();
        // "Bugün neler var. Teşekkürler." son cümle yalnızca teşekkürse istek ondan öncekidir; eskiden yalnızca
        // "Rica ederim" deniyor, istek kayboluyordu.
        var last = sentences.Length - 1;
        // Önceki cümle de yalnızca onay ya da kapanışsa ("Tamam. Teşekkürler.") bütünü kapanıştır, geri gidilmez.
        static string Bare(string part) => part.Trim().TrimEnd('.', '!', ' ').Replace(",", "", StringComparison.Ordinal).ToLower(Turkish);
        while (last > 0 && ThanksOnly().IsMatch(Bare(sentences[last]))
            && !ClosingWords().IsMatch(Bare(sentences[last - 1])) && !AckOnly().IsMatch(Bare(sentences[last - 1])))
        {
            last--;
        }

        var sentence = (sentences.Length > 0 ? sentences[last] : text).Trim().TrimEnd('.', '!', '?', ' ').ToLower(Turkish);
        sentence = Address().Replace(sentence, "");
        sentence = LeadingConjunction().Replace(sentence, "");
        // Whisper'ın sık yanlış yazdıkları (ses ölçümü): "sesi kız" (kıs), "eurokaç" (euro kaç).
        sentence = MisheardVolume().Replace(sentence, "$1 kıs");
        sentence = MergedRate().Replace(sentence, "$1 kaç");
        // "Not al, …" → "Total …", "mola ver…" → "bola ver…" (Friday'in kendi sesiyle her ölçümde).
        sentence = MisheardNote().Replace(sentence, "not al ");
        sentence = MisheardBreak().Replace(sentence, "mola $1");
        // "Pomodoro başlat" → "Komodoro başlat" (birleşik komut ölçümünde).
        sentence = MisheardPomodoro().Replace(sentence, "pomodoro");
        sentence = Politeness().Replace(" " + sentence, " ");
        sentence = OpenVerbs().Replace(sentence, " aç");
        sentence = Whitespace().Replace(sentence, " ").Trim().TrimEnd(',').Trim();
        // "Zamanlayıcı kur, teşekkürler": sondaki teşekkür atılır; yalnızca teşekkür ise ("tamam teşekkürler") kapanıştır.
        var unpunctuated = sentence.Replace(",", "", StringComparison.Ordinal);
        return ClosingWords().IsMatch(unpunctuated)
            ? unpunctuated
            : TrailingThanks().Replace(sentence, "").Trim().TrimEnd(',').Trim();
    }

    private static QuickCommand Command(string tool, params (string Key, string Value)[] arguments) =>
        new(tool, arguments.Where(pair => pair.Value.Length > 0).ToDictionary(pair => pair.Key, pair => pair.Value));

    /// <summary>"yeni sohbet", "konuyu değiştirelim" → yeni sohbet; "sohbeti temizle" → açık sohbeti sil.</summary>
    private static QuickCommand? Chat(string sentence) =>
        NewChat().IsMatch(sentence) ? Command("sohbet", ("islem", "yeni"))
        : ClearChat().IsMatch(sentence) ? Command("sohbet", ("islem", "temizle"))
        : null;

    /// <summary>
    /// "Spotify'da Open Hearts şarkısını aç", "Open Hearts'ı Spotify'dan çal", "Spotify üzerinden şarkı aç". Eskiden "şarkısını
    /// aç" kalıbı yüzünden YouTube açılıyordu. Şarkı adı yoksa ("şarkı", "müzik") Spotify açılıp kaldığı yerden çalar;
    /// yalnızca "Spotify'ı aç" uygulama açmadır.
    /// </summary>
    private static QuickCommand? Spotify(string sentence)
    {
        if (!sentence.Contains("spotify", StringComparison.Ordinal))
        {
            return null;
        }

        foreach (var pattern in new[] { SpotifyFirst(), SpotifyLast() })
        {
            var match = pattern.Match(sentence);
            if (!match.Success)
            {
                continue;
            }

            var query = SongSuffix().Replace(match.Groups["q"].Value.Trim(), "").Trim();
            if (query.StartsWith("ve ", StringComparison.Ordinal))
            {
                return null;
            }

            return Command("spotify_cal", ("arama", GenericMusic().IsMatch(query) ? "" : query));
        }

        return null;
    }

    private static QuickCommand? Video(string sentence)
    {
        if (sentence.Contains("spotify", StringComparison.Ordinal))
        {
            return null;
        }

        foreach (var pattern in new[] { YouTubeFirst(), YouTubeLast(), VideoLast() })
        {
            var match = pattern.Match(sentence);
            if (match.Success && match.Groups["q"].Value.Trim() is { Length: > 1 } query)
            {
                return Command("video_ac", ("arama", query));
            }
        }

        return null;
    }

    private static QuickCommand? Clock(string sentence)
    {
        // "Tokyo'da saat kaç", "Londra'da şu an saat kaç": yalnızca bilinen yerler; bilinmeyen yer dil modeline gider.
        if (WorldTimeQuestion().Match(sentence) is { Success: true } world && WorldClock.Knows(world.Groups["p"].Value))
        {
            return Command("saat_ve_tarih", ("odak", "dunya"), ("yer", world.Groups["p"].Value.Trim()));
        }

        // "1990 doğumlu biri kaç yaşında", "15 Mart 1990'da doğan kaç yaşında"
        if (AgeQuestion().Match(sentence) is { Success: true } age && TurkishTime.Age(age.Groups["d"].Value, DateOnly.FromDateTime(DateTime.Now)) is not null)
        {
            return Command("saat_ve_tarih", ("odak", "yas"), ("dogum", age.Groups["d"].Value.Trim()));
        }

        // "Bugünden 45 gün sonra hangi gün", "2 hafta sonra ne tarih", "100 gün önce hangi gündü"
        if (DateOffsetQuestion().Match(sentence) is { Success: true } offset && ParseNumber(offset.Groups["n"].Value) is { } amount && amount is > 0 and <= 36500)
        {
            var days = (int)(amount * (offset.Groups["u"].Value switch { "hafta" => 7, "ay" => 30, "yıl" => 365, _ => 1 }));
            return Command("saat_ve_tarih", ("odak", "ileri"), ("gun", (offset.Groups["d"].Value == "önce" ? -days : days).ToString(CultureInfo.InvariantCulture)));
        }

        // "3 Mart ile 15 Nisan arası kaç gün", "3 Mart'tan 15 Nisan'a kaç gün var"
        if (DateSpanQuestion().Match(sentence) is { Success: true } span
            && TurkishTime.DayOf(span.Groups["a"].Value, DateTime.Now) is not null && TurkishTime.DayOf(span.Groups["b"].Value, DateTime.Now) is not null)
        {
            return Command("saat_ve_tarih", ("odak", "aralik"), ("bas", span.Groups["a"].Value.Trim()), ("son", span.Groups["b"].Value.Trim()));
        }

        // "15 Mart 2027 hangi güne denk geliyor", "23 Nisan ne günü", "ayın 5'i haftanın hangi günü"
        if (WeekdayQuestion().Match(sentence) is { Success: true } weekday && TurkishTime.DayOf(weekday.Groups["d"].Value, DateTime.Now) is not null)
        {
            return Command("saat_ve_tarih", ("odak", "haftagunu"), ("tarih", weekday.Groups["d"].Value.Trim()));
        }

        if (TimeQuestion().IsMatch(sentence))
        {
            return Command("saat_ve_tarih", ("odak", "saat"));
        }

        return DateQuestion().IsMatch(sentence) ? Command("saat_ve_tarih", ("odak", "tarih")) : null;
    }

    private static QuickCommand? Weather(string sentence)
    {
        var match = WeatherQuestion().Match(sentence);
        if (!match.Success)
        {
            return null;
        }

        var city = match.Groups["city"].Value.Trim();
        if (NotCities.Contains(city) || city.Split(' ').Length > 3)
        {
            city = "";
        }

        var when = (match.Groups["w1"].Value + match.Groups["w2"].Value).Trim();
        var (focus, days) = when switch
        {
            "yarın" => ("yarin", "2"),
            "bu hafta" or "haftaya" => ("hafta", "7"),
            "hafta sonu" => ("haftasonu", "7"),
            _ => ("bugun", "2")
        };
        var rain = match.Groups["rain"].Success ? "yagmur" : "";
        return Command("hava_durumu", ("sehir", city), ("gun", days), ("odak", focus), ("soru", rain));
    }

    private static QuickCommand? Currency(string sentence)
    {
        var match = CurrencyQuestion().Match(sentence);
        return match.Success ? Command("doviz", ("birim", match.Groups["c"].Value)) : null;
    }

    private static QuickCommand? Media(string sentence)
    {
        var command = sentence switch
        {
            _ when Pause().IsMatch(sentence) => "oynat_duraklat",
            _ when Next().IsMatch(sentence) => "sonraki",
            _ when Previous().IsMatch(sentence) => "onceki",
            _ when VolumeUp().IsMatch(sentence) => "ses_ac",
            _ when VolumeDown().IsMatch(sentence) => "ses_kis",
            _ when Mute().IsMatch(sentence) => "sessiz",
            _ when NowPlaying().IsMatch(sentence) => "ne_caliyor",
            _ => ""
        };
        return command.Length > 0 ? Command("medya", ("komut", command)) : null;
    }

    /// <summary>
    /// "Ajandama cuma 3'te dişçi ekle", "bunu takvimime yaz": Ajanda sayfasındaki Ekle kutusuyla aynı yol (saat varsa
    /// hatırlatma, yoksa son günlü iş). Eskiden model bunu saatini işin metnine katarak yapılacaklara ekliyordu.
    /// </summary>
    private static QuickCommand? AgendaAdd(string sentence) =>
        AgendaAddRequest().Match(sentence) is { Success: true } match && match.Groups["x"].Value.Trim() is { Length: > 1 } item
            ? Command("ajanda_ekle", ("metin", item))
            : null;

    [GeneratedRegex(@"^(?:(?:ajandam|ajanda|takvimim|takvim|programım|program)(?:a|ya|e|ye) (?<x>.+?)|(?<x>.+?) (?:ajandam|ajanda|takvimim|takvim|programım|program)(?:a|ya|e|ye)) (?:ekle|yaz|koy|kaydet|gir|not et)(?:ir misin|er misin|ebilir misin|sene)?$")]
    private static partial Regex AgendaAddRequest();

    /// <summary>"Zamanlayıcıyı iptal et", "geri sayımı durdur": çalışan zamanlayıcılar kaldırılır.</summary>
    [GeneratedRegex(@"^(?:(?:bütün |tüm |çalışan )?(?:zamanlayıcı(?:yı|ları|larımı|mı)?|geri sayım(?:ı|ları)?)) (?:iptal et|iptal|durdur|kapat|sil|kaldır|sustur|bitir)(?:ir misin|er misin|sene)?$")]
    private static partial Regex TimerCancel();

    /// <summary>"Son notumu sil", "süt notunu sil": son not ya da içinde o söz geçen son not silinir.</summary>
    [GeneratedRegex(@"^(?:(?:en )?son (?:notu|notumu|yazdığım notu|aldığım notu|eklediğim notu)|(?<x>.+?) notunu) (?:sil|kaldır|unut)(?:ir misin|ebilir misin|sene)?$")]
    private static partial Regex NoteDelete();

    /// <summary>"Bugün kaç bardak su içtim": soru; eskiden su sayacına bir bardak ekleniyordu.</summary>
    [GeneratedRegex(@"^(?:bugün )?(?:kaç bardak|ne kadar) su içtim$|^(?:bugün )?kaç bardak su (?:oldu|içmişim)$")]
    private static partial Regex WaterQuestion();

    [GeneratedRegex(@"^(?<w>[\p{L} ]{2,30}?) için (?<n>[\p{L}\d,.]+(?: [\p{L}]+)?) (?<u>dakika|saniye|saat)(?:lık)? (?:tut|kur|ayarla|say|zamanlayıcı kur|geri sayım kur|alarm kur)$")]
    private static partial Regex TimerFor();

    private static QuickCommand? Timer(string sentence)
    {
        if (TimerCancel().IsMatch(sentence))
        {
            return Command("zamanlayici", ("islem", "iptal"));
        }

        // "Ne kadar kaldı", "zamanlayıcıda ne kadar kaldı": çalışan zamanlayıcıların ve odağın kalan süresi.
        if (TimeLeftQuestion().IsMatch(sentence))
        {
            return Command("zamanlayici", ("islem", "kalan"));
        }

        // "5 dakikalık kronometre başlat", "10 dakikalık geri sayım kur": süre söylenmişse bu bir zamanlayıcıdır.
        if (TimedStopwatch().Match(sentence) is { Success: true } timed && ParseNumber(timed.Groups["n"].Value) is { } count && count > 0)
        {
            var span = timed.Groups["u"].Value switch { "saniye" => count / 60, "saat" => count * 60, _ => count };
            return Command("zamanlayici", ("dakika", span.ToString("0.###", CultureInfo.InvariantCulture)), ("not", ""));
        }

        // "Makarna için 9 dakika tut", "çay için 5 dakikalık zamanlayıcı kur": ne için kurulduğu not olur.
        if (TimerFor().Match(sentence) is { Success: true } purpose && ParseNumber(purpose.Groups["n"].Value) is { } length && length > 0)
        {
            var forMinutes = purpose.Groups["u"].Value switch { "saniye" => length / 60, "saat" => length * 60, _ => length };
            return Command("zamanlayici", ("dakika", forMinutes.ToString("0.###", CultureInfo.InvariantCulture)), ("not", purpose.Groups["w"].Value.Trim()));
        }

        var match = TimerRequest().Match(sentence);
        if (!match.Success)
        {
            // "Çayı demledim, on beş dakika sonra söyle": başta bir açıklama olan zamanlayıcı.
            match = TimerAfterContext().Match(sentence);
        }

        if (!match.Success || ParseNumber(match.Groups["n"].Value) is not { } amount || amount <= 0)
        {
            return null;
        }

        var minutes = match.Groups["u"].Value switch
        {
            "saniye" => amount / 60,
            "saat" => amount * 60,
            _ => amount
        };
        // Baştaki söz virgülle ayrılmışsa bir açıklamadır ("çayı demledim,"); değilse işin kendisidir ("fırındaki keki …
        // kontrol etmemi"): not olur ve sondaki sözle birleşir.
        var note = match.Groups["note"].Value.Trim();
        if (match.Groups["pre"].Success)
        {
            var pre = match.Groups["pre"].Value.Trim();
            var after = match.Groups["after"].Value.Trim();
            // "Matematik ödevimi yapılacaklara ekle, sonra da 1 saat sonra hatırlat": baştaki söz bir açıklama değil başka bir
            // komuttur; bütün cümle zamanlayıcı sayılırsa ödev eklenmiyordu. Birleşik komut olarak bölünsün.
            if (pre.Contains(',', StringComparison.Ordinal) && CommandVerb().IsMatch(pre))
            {
                return null;
            }

            note = pre.Contains(',', StringComparison.Ordinal) ? after : (pre + " " + after).Trim();
        }

        // "Bir saat önce hatırlat": bir etkinliğe göre öncelik süresidir, şimdiden bir saat sonrası değil.
        if (note.StartsWith("önce", StringComparison.Ordinal))
        {
            return null;
        }

        return Command("zamanlayici",
            ("dakika", minutes.ToString("0.###", CultureInfo.InvariantCulture)), ("not", note));
    }

    private static QuickCommand? Volume(string sentence)
    {
        if (VolumeSet().Match(sentence) is { Success: true } set && int.TryParse(set.Groups["n"].Value, CultureInfo.InvariantCulture, out var level))
        {
            return Command("medya", ("komut", "ses_ayarla"), ("deger", Math.Clamp(level, 0, 100).ToString(CultureInfo.InvariantCulture)));
        }

        return VolumeQuestion().IsMatch(sentence) ? Command("medya", ("komut", "ses_seviyesi")) : null;
    }

    /// <summary>"yarın 9'da doktoru hatırlat", "akşam 8'de ilacımı hatırlat", "pazartesi 10:30'da toplantıyı hatırlat".</summary>
    private static QuickCommand? ReminderAt(string sentence)
    {
        // "yarın on bir buçukta dişçiyi hatırlat": sözle söylenen saat önce rakama çevrilir; yoksa kalıp zamanı "yarın"
        // diye alıp "on bir buçukta"yı nota katıyor, hatırlatma 09:00'a kuruluyordu.
        // Türkçede iş çoğu kez önce söylenir: "dişçiyi yarın 9'da hatırlat", "toplantıyı pazartesi 10:30'da hatırlat".
        // Zaman başta gelmezse ikinci kalıp denenir; ölçümde 14 söyleyişten 8'i bu yüzden dil modeline gidiyordu.
        // "Yarın 9'da dişçim var, unutmayayım" / "unutturma": hatırlatma isteğidir.
        if (ForgetNot().Match(sentence) is { Success: true } forget && !sentence.EndsWith("hatırlat", StringComparison.Ordinal))
        {
            return ReminderAt(forget.Groups["x"].Value.Trim().TrimEnd(',') + " hatırlat");
        }

        // "Bu akşam 7'de", "bu sabah 9'da": "bu" gün bölümünün parçasıdır, notun değil.
        var spoken = ThisPart().Replace(TurkishTime.Spoken(sentence), "$1 ");
        var match = ReminderRequest().Match(spoken);
        if (!match.Success || match.Groups["when"].Value.Trim().Length == 0 || TurkishTime.Parse(match.Groups["when"].Value, DateTime.Now) is null)
        {
            match = ReminderNoteFirst().Match(spoken);
        }

        // "Buna yarın akşam tekrar bakmamı hatırlat": gösterme sözü başta, zaman ortada. Söz ayrılıp kalan cümle zamanla
        // başlayan kalıba uydurulur; not "buna tekrar bakmamı" olur (öndeki şey bağlam olarak saklanır).
        var lead = "";
        if ((!match.Success || match.Groups["when"].Value.Trim().Length == 0 || TurkishTime.Parse(match.Groups["when"].Value, DateTime.Now) is null)
            && PointingLead().Match(spoken) is { Success: true } pointing)
        {
            match = ReminderRequest().Match(pointing.Groups["r"].Value);
            lead = pointing.Groups["d"].Value + " ";
        }

        if (!match.Success || match.Groups["when"].Value.Trim().Length == 0 || TurkishTime.Parse(match.Groups["when"].Value, DateTime.Now) is null)
        {
            return null;
        }

        // "Bunu yarın hatırlat": neyin kastedildiğini sohbetten dil modeli bilir; hızlı yol "bunu" diye kurmaz.
        var note = lead + match.Groups["note"].Value.Trim();
        // "Bana yarın için bir plan yap ve sınavı hatırlat": "yarın için" bir zaman değildir.
        return note is "bunu" or "şunu" or "onu" or "bunları" or "şunları" or "onları" or "bunu da" or "onu da"
               || note.StartsWith("için ", StringComparison.Ordinal)
            ? null
            : Command("hatirlatici", ("islem", "ekle"), ("zaman", match.Groups["when"].Value.Trim()), ("metin", note));
    }

    private static QuickCommand? Reminders(string sentence)
    {
        if (ReminderList().IsMatch(sentence))
        {
            return Command("hatirlatici", ("islem", "listele"));
        }

        // "dişçi hatırlatmasını yarın 3'e al", "toplantı hatırlatmasını cumaya ertele", "hatırlatmayı bir saat ileri al".
        // "Hatırlatmayı 10 dakika ertele" az önce çalan hatırlatmanın ertelenmesidir (ertele komutu), taşıma değil.
        if (ReminderMove().Match(sentence) is { Success: true } move && move.Groups["when"].Value.Trim() is { Length: > 0 } when
            && !(move.Groups["x"].Value.Length == 0 && move.Groups["v"].Value == "ertele" && when.EndsWith("dakika", StringComparison.Ordinal)))
        {
            return Command("hatirlatici", ("islem", "tasi"), ("metin", move.Groups["x"].Value.Trim()), ("zaman", when));
        }

        // "Ben hep yanlış söylüyorum, dişçi yarın değil perşembe": söylenen gün ya da saat düzeltmesi bir taşımadır. Model
        // "güncelledim" deyip hiçbir şey yapmıyor, yinelemede de hatırlatma kurmayı teklif ediyordu (16 sn).
        if (NotThenButThis().Match(sentence) is { Success: true } fix)
        {
            return Command("hatirlatici", ("islem", "tasi"), ("metin", fix.Groups["x"].Value.Trim()), ("zaman", fix.Groups["new"].Value.Trim()));
        }

        // "Dişçiye ne zaman gidiyordum", "Mert'i ne zaman arayacaktım", "toplantı ne zamandı": kayıtlı hatırlatmadan.
        if (ReminderWhen().Match(sentence) is { Success: true } asked)
        {
            return Command("hatirlatici", ("islem", "ne_zaman"), ("metin", asked.Groups["x"].Value.Trim()));
        }

        return ReminderCancel().Match(sentence) is { Success: true } cancel
            ? Command("hatirlatici", ("islem", "sil"), ("metin", cancel.Groups["x"].Value.Trim()))
            : null;
    }

    [GeneratedRegex(@"^(?<x>\p{L}+?)(?:['’]?(?:ya|ye|a|e|yı|yi|ı|i))? ne zaman (?:gidiyordum|gidecektim|gidiyorum|gideceğim|arayacaktım|arıyordum|görüşecektim)$|^(?<x>\p{L}+(?: \p{L}+)?) ne zaman(?:dı|ydı)?$")]
    private static partial Regex ReminderWhen();

    [GeneratedRegex(@"^(?:(?<x>.+?) hatırlatma(?:sını|yı)|hatırlatmayı) (?<when>.+?) (?<v>al|ertele|kaydır|taşı|çek|yap)$")]
    private static partial Regex ReminderMove();

    private static QuickCommand? Notes(string sentence)
    {
        if (NoteDelete().Match(sentence) is { Success: true } delete)
        {
            var which = delete.Groups["x"].Value.Trim();
            return Command("not", ("islem", "sil"), ("metin", which is "son" or "en son" ? "" : which));
        }

        if (NoteTake().Match(sentence) is { Success: true } take && take.Groups["x"].Value.Trim() is { Length: > 1 } note)
        {
            return Command("not", ("islem", "ekle"), ("metin", note));
        }

        if (LastNote().IsMatch(sentence))
        {
            return Command("not", ("islem", "son"));
        }

        return NoteRead().IsMatch(sentence) ? Command("not", ("islem", "oku")) : null;
    }

    private static QuickCommand? Calculation(string text) =>
        SpokenMath.Answer(Address().Replace(text.Trim().ToLower(Turkish), "")) is not null ? Command("hesap", ("soru", text.Trim())) : null;

    private static QuickCommand? Countdown(string text) =>
        DayCountdown.Target(Address().Replace(text.Trim().ToLower(Turkish), "")) is { Length: > 1 } target ? Command("gun_sayaci", ("hedef", target)) : null;

    private static QuickCommand? Rhythm(string sentence)
    {
        if (FocusStart().Match(sentence) is { Success: true } focus)
        {
            var minutes = ParseNumber(focus.Groups["n"].Value) is { } value ? value : 25;
            return Command("ritim", ("islem", "odak"), ("dakika", minutes.ToString("0.###", CultureInfo.InvariantCulture)));
        }

        if (TodoImportant().Match(sentence) is { Success: true } important)
        {
            return Command("yapilacak", ("islem", "onemli"), ("metin", important.Groups["x"].Value.Trim()));
        }

        if (FocusSpent(sentence) is { } spent)
        {
            return spent;
        }

        if (BreakExtend().Match(sentence) is { Success: true } longer)
        {
            var minutes = ParseNumber(longer.Groups["n"].Value) is { } value ? value : 5;
            return Command("ritim", ("islem", "mola_uzat"), ("dakika", minutes.ToString("0.###", CultureInfo.InvariantCulture)));
        }

        if (FocusExtend().Match(sentence) is { Success: true } extend)
        {
            var minutes = ParseNumber(extend.Groups["n"].Value) is { } value ? value : 10;
            return Command("ritim", ("islem", "odak_uzat"), ("dakika", minutes.ToString("0.###", CultureInfo.InvariantCulture)));
        }

        if (SnoozeRequest().Match(sentence) is { Success: true } snooze)
        {
            var minutes = ParseNumber(snooze.Groups["n"].Value) is { } value ? value : 15;
            return Command("ritim", ("islem", "ertele"), ("dakika", minutes.ToString("0.###", CultureInfo.InvariantCulture)));
        }

        var action = sentence switch
        {
            _ when FocusPause().IsMatch(sentence) => "odak_duraklat",
            _ when FocusResume().IsMatch(sentence) => "odak_devam",
            _ when FocusEnd().IsMatch(sentence) => "odak_bitir",
            _ when BreakEnd().IsMatch(sentence) => "mola_bitir",
            _ when BreakRequest().IsMatch(sentence) => "mola",
            _ when BreathingRequest().IsMatch(sentence) => "nefes",
            _ when StretchRequest().IsMatch(sentence) => "esneme",
            _ when WaterQuestion().IsMatch(sentence) => "su_durum",
            _ when WaterLog().IsMatch(sentence) => "su",
            _ when DayStatus().IsMatch(sentence) => "durum",
            _ when WeekStatus().IsMatch(sentence) => "hafta",
            _ => ""
        };
        return action.Length > 0 ? Command("ritim", ("islem", action)) : null;
    }

    /// <summary>
    /// "bu hafta rapora ne kadar çalıştım", "sunuma kaç saat odaklandım", "bugün neye odaklandım", "bu ay en çok neye çalıştım".
    /// İş adı olmayan "bugün ne kadar çalıştım" günün özetine kalır.
    /// </summary>
    private static QuickCommand? FocusSpent(string sentence)
    {
        var period = FocusPeriod().Match(sentence) is { Success: true } said
            ? said.Value.Trim() switch
            {
                "dün" => "dun",
                "bu hafta" or "bu hafta içinde" or "son bir hafta" or "son bir haftada" => "hafta",
                "bu ay" or "son bir ay" or "son bir ayda" => "ay",
                _ => "bugun"
            }
            : "";
        var rest = string.Join(' ', FocusPeriod().Replace(sentence, " ").Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (FocusBreakdown().IsMatch(rest))
        {
            return Command("ritim", ("islem", "odaklar"), ("is", ""), ("donem", period.Length > 0 ? period : "bugun"));
        }

        if (FocusOnTaskSpent().Match(rest) is not { Success: true } match)
        {
            return null;
        }

        var task = match.Groups["x"].Value.Trim();
        return task.Length < 3 || task is "ne" or "neye" or "toplam"
            ? null
            : Command("ritim", ("islem", "odaklar"), ("is", task), ("donem", period.Length > 0 ? period : "hafta"));
    }

    private static QuickCommand? Routine(string sentence, IEnumerable<string> routines)
    {
        var opened = OpenObject().Match(sentence) is { Success: true } open ? open.Groups["x"].Value : null;
        var named = RoutineRun().Match(sentence) is { Success: true } run ? run.Groups["x"].Value : null;
        foreach (var routine in routines)
        {
            var name = routine.ToLower(Turkish);
            // "çalışma modu rutinini çalıştır", "sabah rutini aç" (panelin Çalıştır düğmesi de böyle gönderir).
            if (named == name)
            {
                return Command("rutin", ("ad", routine));
            }

            // "mola", "günaydın" tek başına; "çalışma modunu aç" → "çalışma modu"(nu).
            // "derin çalışma modunu başlat", "akşam kapanışı rutinini aç": adın arkasına gelen "modu/rutini" de kabul edilir.
            if (sentence == name || (opened is not null && (opened == name || (opened.StartsWith(name, StringComparison.Ordinal)
                && (opened.Length - name.Length <= 3 || RoutineTail().IsMatch(opened[name.Length..]))))))
            {
                return Command("rutin", ("ad", routine));
            }
        }

        return null;
    }

    private static QuickCommand? App(string sentence)
    {
        var match = OpenObject().Match(sentence);
        if (!match.Success)
        {
            return null;
        }

        var name = match.Groups["x"].Value.Trim();
        return name.Length < 2 || name.Split(' ').Length > 4
            ? null
            : new QuickCommand("uygulama_ac", new Dictionary<string, string> { ["ad"] = name }, Tentative: true);
    }

    // "youtube'da lofi aç", "youtube'dan power to resist şarkısını aç"
    [GeneratedRegex(@"^youtube['’]?(?:da|de|ta|te|dan|den|tan|ten)\s+(?<q>.+?)(?:\s+(?:videosunu|klibini|şarkısını|şarkısının klibini|parçasını|müziğini))?\s+aç$")]
    private static partial Regex YouTubeFirst();

    // "power to resist'i youtube'dan aç"
    [GeneratedRegex(@"^(?<q>.+?)\s+youtube['’]?(?:da|de|ta|te|dan|den|tan|ten)\s+aç$")]
    private static partial Regex YouTubeLast();

    // "tarkan'ın kuzu kuzu klibini aç", "kedi videosu aç", "naruto kokuten şarkısını aç"
    [GeneratedRegex(@"^(?<q>.+?)\s+(?:videosunu|videosu|klibini|klibi|şarkısını|şarkısının klibini|parçasını|müziğini)\s+aç$")]
    private static partial Regex VideoLast();

    [GeneratedRegex(@"^spotify(?:['’]?(?:da|dan|de|den|ta|tan|te|ten))?(?: üzerinden| ile| uygulamasından| uygulamasında)?\s+(?<q>.+?)(?:\s+(?:şarkısını|şarkısı|parçasını|parçası|albümünü|çalma listesini|listesini|müziğini|şarkılarını))?\s+aç$")]
    private static partial Regex SpotifyFirst();

    [GeneratedRegex(@"^(?<q>.+?)(?:\s+(?:şarkısını|şarkısı|parçasını|parçası|albümünü|çalma listesini|listesini|müziğini|şarkılarını))?\s+spotify(?:['’]?(?:da|dan|de|den|ta|tan|te|ten))?(?: üzerinden| ile)?\s+aç$")]
    private static partial Regex SpotifyLast();

    [GeneratedRegex(@"['’](?:y?[ıiuü]|n[ıiuü])$")]
    private static partial Regex SongSuffix();

    [GeneratedRegex(@"^(?:(?:bir|biraz|rastgele|güzel|bana|bir kaç|birkaç) )*(?:şarkı|şarkılar|müzik|bir şey|bir şeyler|şey|parça|liste)(?:yı|yi|ları|leri|ı|i)?$")]
    private static partial Regex GenericMusic();

    [GeneratedRegex(@"^(?:şu an |şimdi )?(?:saat kaç(?: oldu)?|saati söyle(?:r misin)?|saat ne)$")]
    private static partial Regex TimeQuestion();

    [GeneratedRegex(@"^(?:bugün )?(?:ayın kaçı|günlerden ne|hangi gündeyiz|tarih ne|bugünün tarihi(?: ne)?|ne günü)$")]
    private static partial Regex DateQuestion();

    // "hava nasıl", "yarın hava nasıl olacak", "ankara'da hava nasıl", "bu hafta izmir'de hava", "yarın yağmur yağacak mı"
    [GeneratedRegex(@"^(?<w1>bugün |yarın |bu hafta |haftaya |hafta sonu )?(?:(?<city>[\p{L} ]+?)['’]?(?:da|de|ta|te) )?(?<w2>bugün |yarın |bu hafta |haftaya |hafta sonu )?(?:hava(?: durumu)?(?: nasıl(?: olacak| görünüyor)?| ne durumda)?|(?<rain>yağmur|kar) yağ(?:acak|ar|ıyor) mı|(?:dışarısı|dışarı|havalar) (?:soğuk|sıcak|serin|ılık|güzel|kapalı|güneşli) mu|dışarıda kaç derece)$")]
    private static partial Regex WeatherQuestion();

    // "dolar kaç", "euro ne kadar", "dolar ve euro kaç lira", "sterlin kuru"
    [GeneratedRegex(@"^(?:bugün |şu an )?(?<c>(?:dolar|euro|avro|sterlin|frank|yen|ruble)(?:(?: ve |, )(?:dolar|euro|avro|sterlin|frank|yen|ruble))*)(?: kuru)?(?: bugün| şu an)? (?:kaç(?: lira| tl| para)?|ne kadar|ne oldu|kaç oldu)$|^(?<c>dolar|euro|avro|sterlin) kuru$")]
    private static partial Regex CurrencyQuestion();

    [GeneratedRegex(@"^(?:(?:müziği|şarkıyı|videoyu|müzik|şarkı) )?(?:durdur|duraklat|dursun)$|^(?:müziği|şarkıyı|videoyu|müzik) (?:devam ettir|devam et|aç)$")]
    private static partial Regex Pause();

    [GeneratedRegex(@"^(?:bir )?(?:sonraki|sıradaki|diğer) (?:şarkı|parça)(?:ya geç)?$|^(?:şarkıyı|parçayı) (?:geç|değiştir|atla)$")]
    private static partial Regex Next();

    [GeneratedRegex(@"^(?:bir )?önceki (?:şarkı|parça)(?:ya (?:geç|dön))?$")]
    private static partial Regex Previous();

    // "Ses biraz az geldi, aç şunu": dil modeli bu basit istekte iki ölçümde de gizlice düşünüp 11-14 sn sustu.
    [GeneratedRegex(@"^sesi (?:biraz )?(?:aç|artır|yükselt)$|^ses (?:biraz |çok )?(?:az|kısık|düşük)(?: geldi)?,? (?:sesi |onu |şunu )?(?:biraz )?(?:aç|artır|yükselt)(?: şunu| onu| biraz)?$|^(?:biraz )?(?:artır|yükselt) (?:şunu|onu|sesi)(?: biraz)?$")]
    private static partial Regex VolumeUp();

    // "Ses biraz fazla, kıs şunu".
    [GeneratedRegex(@"^sesi (?:biraz )?(?:kıs|azalt|düşür)$|^ses (?:biraz |çok )?(?:fazla|yüksek)(?: geldi)?,? (?:sesi |onu |şunu )?(?:biraz )?(?:kıs|azalt|düşür)(?: şunu| onu| biraz)?$|^(?:biraz )?(?:kıs|azalt) (?:şunu|onu|sesi)(?: biraz)?$")]
    private static partial Regex VolumeDown();

    [GeneratedRegex(@"^(?:sesi (?:kapat|sustur)|sessize al)$")]
    private static partial Regex Mute();

    [GeneratedRegex(@"^(?:şu an )?(?:ne çalıyor|bu (?:şarkı|parça) ne|hangi (?:şarkı|parça) (?:çalıyor|bu)|çalan (?:şarkı|parça) ne)$")]
    private static partial Regex NowPlaying();

    // "10 dakika sonra beni uyar", "yarım saat sonra toplantıyı hatırlat", "beş dakikalık zamanlayıcı kur"
    [GeneratedRegex(@"^(?<n>[\p{L}\d,.]+(?: [\p{L}]+)?) (?<u>dakika|saniye|saat)(?:lık)? (?:(?:sonra|içinde) )?(?:(?<note>.+?) )??(?:için )?(?:beni |bana )?(?:uyar|uyandır|hatırlat|haber ver|alarm kur|(?:bir )?(?:zamanlayıcı|sayaç|alarm) kur)$")]
    private static partial Regex TimerRequest();

    // "odak modu", "25 dakika odaklanacağım", "pomodoro başlat", "elli dakikalık odak aç"
    [GeneratedRegex(@"^(?:(?<n>[\p{L}\d]+(?: [\p{L}]+)?) dakika(?:lık)? )?(?:odak(?: modu(?:nu)?)?(?: aç)?|odaklan(?:mam lazım|mak istiyorum|acağım|alım)?|pomodoro(?: aç)?)(?: (?<n>[\p{L}\d]+(?: [\p{L}]+)?) dakika(?:lık)?)?$")]
    private static partial Regex FocusStart();

    [GeneratedRegex(@"^(?:odak(?: modu(?:nu)?)?|odağı) (?:bitir|kapat|durdur|sonlandır)$")]
    private static partial Regex FocusEnd();

    [GeneratedRegex(@"^(?<d>.+?)(?:['’]?(?:da|de|ta|te|ı|i|u|ü|sı|si|su|sü))? (?:hangi güne (?:denk )?(?:geliyor|gelir|düşüyor|rastlıyor)|hangi gün(?:e)? (?:denk geliyor|oluyor|düşüyor)|ne günü|ne güne (?:denk )?geliyor|haftanın hangi günü|hangi gün)(?: acaba)?$")]
    private static partial Regex WeekdayQuestion();

    [GeneratedRegex(@"^(?:peki |daha )?ne kadar (?:kaldı|var)$|^(?:zamanlayıcıda|zamanlayıcıya|zamanlayıcının bitmesine|sayaçta|geri sayımda) (?:daha )?ne kadar (?:kaldı|var)$|^(?:zamanlayıcı|geri sayım) (?:ne durumda|kaç dakika kaldı)$|^kaç dakika kaldı$")]
    private static partial Regex TimeLeftQuestion();

    // "30 saniyelik kronometre başlat", "kronometreyi 30 saniyeye kur", "30 saniyelik kronometre". Whisper cümle sonundaki
    // "başlat"ı sık sık "başladı" diye yazıyor; süre ve kronometre birlikte söylenmişse bu da başlatma sayılır.
    [GeneratedRegex(@"^(?<n>\d+|\p{L}+(?: \p{L}+)?) (?<u>saniye|dakika|saat)(?:lık|lik)? (?:kronometre|geri sayım|sayaç|zamanlayıcı)(?:yı|yi|ı|i)?(?: (?:başlat|başladı|başlar|başlasın|kur|aç|ayarla|tut))?$|^(?:kronometre|geri sayım|sayaç|zamanlayıcı)(?:yı|yi|ı|i)? (?<n>\d+|\p{L}+(?: \p{L}+)?) (?<u>saniye|dakika|saat)(?:ya|ye|lık|lik)? (?:başlat|başladı|başlar|aç|kur|ayarla|tut)$")]
    private static partial Regex TimedStopwatch();

    [GeneratedRegex(@"^(?:bugünden |bugünden itibaren )?(?<n>\d+|\p{L}+(?: \p{L}+)?) (?<u>gün|hafta|ay|yıl) (?<d>sonra|önce)(?:sı|ki)? (?:hangi gün(?:dü)?|ne günü|ne tarih|hangi tarih(?:ti)?|ayın kaçı|günlerden ne)(?: olur| oluyor| eder|e denk geliyor)?$")]
    private static partial Regex DateOffsetQuestion();

    [GeneratedRegex(@"^(?<d>\d{4}|\d{1,2} \p{L}+ \d{4})(?:['’]?(?:da|de|ta|te))? (?:doğumlu|doğan|doğmuş)(?: biri| birisi| kişi| bir kişi| çocuk)? (?:şu an |bugün )?kaç yaşında(?:dır)?$")]
    private static partial Regex AgeQuestion();

    [GeneratedRegex(@"^(?<a>.+?) ile (?<b>.+?) arası(?:nda)? (?:kaç gün|ne kadar zaman)(?: var| eder)?$|^(?<a>.+?)['’]?(?:dan|den|tan|ten) (?<b>.+?)['’]?(?:ya|ye|a|e) (?:kaç gün|ne kadar zaman)(?: var| eder| kaldı)?$")]
    private static partial Regex DateSpanQuestion();

    [GeneratedRegex(@"^(?<p>\p{L}+(?: \p{L}+)?)['’]?(?:da|de|ta|te|nda|nde) (?:şu an |şimdi )?saat kaç(?: oldu)?$|^(?<p>\p{L}+(?: \p{L}+)?) saati(?:yle)? (?:şu an )?(?:kaç|ne)$")]
    private static partial Regex WorldTimeQuestion();

    // "sunum işini önemli olarak işaretle", "kirayı önemli yap", "raporu yıldızla"
    [GeneratedRegex(@"^(?<x>.+?)(?: işini| görevini)? (?:önemli (?:olarak )?(?:işaretle|yap|say)|yıldızla)$")]
    private static partial Regex TodoImportant();

    [GeneratedRegex(@"(?:^| )(?:bugün|dün|bu hafta(?: içinde)?|son bir hafta(?:da)?|bu ay|son bir ay(?:da)?)(?= |$)")]
    private static partial Regex FocusPeriod();

    // "neye odaklandım", "en çok neye çalıştım", "neye ne kadar odaklandım", "odak oturumlarım"
    [GeneratedRegex(@"^(?:en çok )?(?:neye|hangi işe|hangi işlere) (?:ne kadar )?(?:odaklandım|odaklanmışım|çalıştım|çalışmışım|(?:zaman|vakit) (?:harcadım|harcamışım|ayırdım|ayırmışım))$|^odak (?:oturumlarım|geçmişim|dökümüm)(?: neler| ne)?$")]
    private static partial Regex FocusBreakdown();

    // "rapora ne kadar çalıştım", "sunum için kaç saat odaklandım", "faturalara ne kadar zaman harcadım". "Harcadım" yalnızca
    // "zaman" ya da "kaç dakika/saat" ile süre sorusudur: "dışarıda yemeğe ne kadar harcadım" para sorusudur.
    [GeneratedRegex(@"^(?<x>\p{L}[\p{L}\d ]{1,40}?)(?:['’]?(?:ya|ye|na|ne|a|e)| için| işine| üzerinde) (?:toplam )?(?:(?:ne kadar|kaç (?:dakika|saat)) (?:zaman )?(?:çalıştım|odaklandım|uğraştım)|(?:ne kadar zaman|kaç (?:dakika|saat)(?: zaman)?) harcadım)$")]
    private static partial Regex FocusOnTaskSpent();

    // "odağı duraklat", "odağa ara ver", "odağı beklet"
    [GeneratedRegex(@"(?:^|, )(?:odağı|odak(?: modunu)?|pomodoroyu|sayacı) (?:biraz |bir dakika |bir saniye |bir süre |kısa bir süre )?(?:duraklat|beklet|dondur)$|(?:^|, )odağa (?:biraz |kısa bir )?ara ver$")]
    private static partial Regex FocusPause();

    // "odağa devam", "odağı sürdür", "odağı devam ettir"
    [GeneratedRegex(@"(?:^|, )(?:kaldığım yerden |kaldığı yerden )?(?:odağa|odaklanmaya|pomodoroya|sayaca) (?:kaldığım yerden |kaldığı yerden )?devam(?: et| edelim| ediyorum| edeyim)?$|(?:^|, )odağı (?:sürdür|devam ettir)$|(?:^|, )(?:sayaç|odak|pomodoro) kaldığı yerden (?:sürsün|devam etsin|başlasın)$")]
    private static partial Regex FocusResume();

    // "molayı 5 dakika uzat", "molayı uzat", "beş dakika daha mola"
    [GeneratedRegex(@"^molayı(?: (?<n>[\p{L}\d]+(?: [\p{L}]+)?) dakika)? uzat$|^(?<n>[\p{L}\d]+(?: [\p{L}]+)?) dakika daha mola(?: ver(?:eyim)?| istiyorum)?$|^molam (?:biraz )?uza(?:sın|tılsın)(?:, (?<n>[\p{L}\d]+(?: [\p{L}]+)?) dakika daha)?$")]
    private static partial Regex BreakExtend();

    // "odağı 10 dakika uzat", "odağı uzat", "on dakika daha odaklanayım"
    [GeneratedRegex(@"^(?:odağı|odak süresini)(?: (?<n>[\p{L}\d]+(?: [\p{L}]+)?) dakika)? uzat$|^(?<n>[\p{L}\d]+(?: [\p{L}]+)?) dakika daha (?:odaklan(?:ayım|alım)?|odak)$")]
    private static partial Regex FocusExtend();

    [GeneratedRegex(@"^(?:molayı (?:bitir|sonlandır|kapat)|moladan (?:döndüm|geldim)|mola bitti|(?:ben )?geri döndüm)$")]
    private static partial Regex BreakEnd();

    [GeneratedRegex(@"^yeni (?:bir )?(?:sohbet|konuşma)(?: aç)?$|^(?:sohbeti|konuşmayı) (?:sıfırla|yenile|baştan aç)$|^konuyu değiştir(?:elim)?$|^(?:hadi )?baştan başlayalım$")]
    private static partial Regex NewChat();

    [GeneratedRegex(@"^(?:bu )?(?:sohbeti|konuşmayı) (?:temizle|sil)$")]
    private static partial Regex ClearChat();

    [GeneratedRegex(@"^(?<x>.+?) (?:rutin(?:ini|i)?|protokol(?:ünü|ü)?) (?:çalıştır|aç|devreye sok)$")]
    private static partial Regex RoutineRun();

    [GeneratedRegex(@"^(?:bir )?mola(?: ver(?:elim|eyim|iyorum|mek istiyorum)?| zamanı)?$|^molaya (?:çıkıyorum|çıkalım|gidiyorum)$|^(?:biraz )?mola (?:vermem|versem) (?:lazım|gerek|iyi olur)$|(?:^|, )(?:kısa |küçük |ufak )?bir mola (?:verelim|vereyim|ver|vermem lazım|vermek istiyorum)$|(?:^|, )(?:biraz )?(?:kısa |küçük )?mola verelim$")]
    private static partial Regex BreakRequest();

    [GeneratedRegex(@"^(?:molayı |hatırlatmayı )?(?:(?<n>[\p{L}\d]+(?: [\p{L}]+)?) dakika )?ertele$|^(?:sonra hatırlat|şimdi değil)$")]
    private static partial Regex SnoozeRequest();

    [GeneratedRegex(@"^(?:bir )?nefes (?:egzersizi|çalışması|alalım)(?: yap(?:alım)?| aç)?$|^(?:beni )?rahatlat$")]
    private static partial Regex BreathingRequest();

    [GeneratedRegex(@"^(?:bir )?esneme(?: hareketi| hareketleri| molası)?(?: yap(?:alım)?| aç)?$")]
    private static partial Regex StretchRequest();

    [GeneratedRegex(@"^(?:bir )?(?:bardak )?su içtim$")]
    private static partial Regex WaterLog();

    [GeneratedRegex(@"^bugün (?:ne kadar (?:çalıştım|odaklandım|aktiftim)|kaç mola verdim)$|^(?:günüm nasıl geçti|ritmim nasıl)$")]
    private static partial Regex DayStatus();

    [GeneratedRegex(@"^(?:ben )?(?:ne yapıyordum|nerede kalmıştım|nerede kalmıştık|kaldığım yer(?: neydi| neresi)?|kaldığım yerden devam edelim|en son ne(?:yle)? (?:yapıyordum|uğraşıyordum)|en son neyle meşguldüm)$")]
    private static partial Regex WhereWasI();

    // "sesi yüzde 30 yap", "sesi 40'a ayarla", "ses seviyesini yüzde 50 yap"
    [GeneratedRegex(@"^(?:sesi|ses seviyesini|sesin seviyesini) (?:yüzde )?(?<n>\d{1,3})['’]?(?:e|a|ye|ya)? (?:yap|ayarla|getir|indir|çıkar|düşür|kıs|aç)$")]
    private static partial Regex VolumeSet();

    [GeneratedRegex(@"^(?:ses seviyesi|ses) (?:kaç|ne kadar|yüzde kaç)$")]
    private static partial Regex VolumeQuestion();

    // "<zaman> <not> hatırlat"; zaman: "yarın 9'da", "saat 15:30'da", "akşam 8'de", "pazartesi sabah", "öğleden sonra 3'te",
    // "23 kasım'da", "ayın 15'inde"
    [GeneratedRegex(@"^(?<when>(?:(?:\d{1,2} (?:ocak|şubat|mart|nisan|mayıs|haziran|temmuz|ağustos|eylül|ekim|kasım|aralık)|ayın \d{1,2})(?:['’]?\p{L}+)? ?)?(?:(?:bugün|yarından sonra|yarın|öbür gün|ertesi gün|hafta sonu|haftasonu|pazartesi|salı|çarşamba|perşembe|cumartesi|cuma|pazar)(?: günü)? ?)?(?:(?:sabahı|sabah|öğleden sonra|öğlen|öğle|akşamı|akşam|gecesi|gece) ?)?(?:saat ?)?(?:\d{1,2}(?:[:.]\d{2})?(?:['’]?(?:de|da|te|ta))?)?) (?!(?:dakika|saniye|saat|gün|hafta|ay|yıl|buçuk)\b)(?:bana)?(?<note>.+?) (?:için )?(?:beni |bana )?(?:hatırlat|hatırlatır mısın|uyar|haber ver)$")]
    private static partial Regex ReminderRequest();

    [GeneratedRegex(@"^(?<x>.+? (?:var|olacak|lazım|gerek|gideceğim|gitmem lazım|yapacağım))[,]? (?:unutmayayım|unutturma|unutmamalıyım|unutmamam lazım|unutmamam gerek|aklında olsun)$")]
    private static partial Regex ForgetNot();

    [GeneratedRegex(@"^bu (sabah|öğleden sonra|öğlen|akşam|gece) ")]
    private static partial Regex ThisPart();

    // "<not> <zaman> hatırlat": "dişçiyi yarın 9'da hatırlat", "faturayı ödemeyi ayın 15'inde hatırlat"
    [GeneratedRegex(@"^(?:bana )?(?<note>.+?) (?<when>(?:(?:\d{1,2} (?:ocak|şubat|mart|nisan|mayıs|haziran|temmuz|ağustos|eylül|ekim|kasım|aralık)|ayın \d{1,2})(?:['’]?\p{L}+)? ?)?(?:(?:bugün|yarın|öbür gün|ertesi gün|pazartesi|salı|çarşamba|perşembe|cumartesi|cuma|pazar)(?: günü)? ?)?(?:(?:sabah|öğleden sonra|öğlen|öğle|akşam|gece) ?)?(?:saat ?)?(?:\d{1,2}(?:[:.]\d{2})?(?:['’]?(?:de|da|te|ta))?)?) (?:bana )?(?:hatırlat|hatırlatır mısın|uyar|haber ver)$")]
    private static partial Regex ReminderNoteFirst();

    [GeneratedRegex(@"^(?:hatırlatmalarım|hatırlatıcılarım|kurulu hatırlatmalar|hangi hatırlatmalar var|hatırlatmalarımı (?:oku|söyle|listele|göster)|hatırlatıcılarımı (?:oku|söyle|listele|göster))(?: neler| ne| var mı)?$|^(?:yarın|bugün)(?: için)? (?:hatırlatman|hatırlatmam|hatırlatıcım|hatırlatmalarım|hatırlatıcılarım) var mı$")]
    private static partial Regex ReminderList();

    // "dişçi hatırlatmasını sil/iptal et/kaldır/unut", "dişçiyle ilgili hatırlatmayı sil", "dişçi hatırlatmasına gerek yok"
    [GeneratedRegex(@"^(?<x>.+?)(?:(?:y?l[ae]) ilgili)? hatırlatma(?:sını|yı|sına|ya)? (?:iptal et|sil|kaldır|unut|gerek yok|gerek kalmadı|lazım değil|ihtiyaç yok)$")]
    private static partial Regex ReminderCancel();

    // "not al: süt al", "şunu not et: yarın bankaya git", "süt almayı not al"
    [GeneratedRegex(@"^(?:(?:bir )?not (?:al|et|ekle)|(?:şunu|bunu) not (?:al|et)|not tut)[:,]? (?<x>.+)$|^(?<x>.+?) (?:diye )?not (?:al|et)$")]
    private static partial Regex NoteTake();

    // "Çayı demledim, on beş dakika sonra söyle", "fırındaki keki 25 dakika sonra kontrol etmemi söyle".
    [GeneratedRegex(@"^(?<pre>.+?) (?<n>[\p{L}\d,.]+(?: [\p{L}]+)?) (?<u>dakika|saniye|saat) sonra (?:(?<after>.+?) )?(?:bana )?(?:söyle|haber ver|uyar|seslen|hatırlat)$")]
    private static partial Regex TimerAfterContext();

    [GeneratedRegex(@"^ (?:modu|modunu|moduna|rutini|rutinini|rutinine)$")]
    private static partial Regex RoutineTail();

    /// <summary>"Son notumu oku", "son notum neydi": yalnızca en son not.</summary>
    [GeneratedRegex(@"^(?:son notum (?:ne|neydi)|son not(?:umu|u) (?:oku|söyle|göster))$")]
    private static partial Regex LastNote();

    [GeneratedRegex(@"^(?:notlarımı (?:oku|söyle|göster)|notlarım (?:neler|ne)|son notlarımı (?:oku|söyle|göster)|notlarım)$")]
    private static partial Regex NoteRead();

    [GeneratedRegex(@"^bu hafta (?:ne kadar (?:çalıştım|odaklandım)|kaç mola verdim)$")]
    private static partial Regex WeekStatus();

    // "spotify'ı aç", "not defterini aç", "çalışma modunu aç"; Whisper bazen "Zipotifiyo'a aç" diye yönelme ekiyle yazar.
    [GeneratedRegex(@"^(?<x>[\p{L}\d .+-]{2,40}?)(?:['’]?(?:yı|yi|yu|yü|ı|i|u|ü|nı|ni|nu|nü)|['’](?:ya|ye|a|e))? aç$")]
    private static partial Regex OpenObject();

    [GeneratedRegex(@"[.!?]+\s+")]
    private static partial Regex SentenceBreak();

    [GeneratedRegex(@"^(?:hey\s+)?friday[,\s]+")]
    private static partial Regex Address();

    /// <summary>
    /// Baştaki bağlaç: "Spotify'ı aç" dedikten sonra kısa bir duraklamayla gelen "ve sesi kıs" ayrı bir söz olarak
    /// yazıya dökülür; bağlaç yüzünden hiçbir kalıba uymayıp dil modeline gidiyordu. "Sonra" bilerek yok: cümle başında
    /// "daha sonra" anlamına da gelir.
    /// </summary>
    [GeneratedRegex(@"^(?:ve sonra|ve|bir de|ayrıca|ardından|peki)\s+")]
    private static partial Regex LeadingConjunction();

    [GeneratedRegex(@"\b(sesi|sesini|müziğin sesini|müziği) kız\b")]
    private static partial Regex MisheardVolume();

    [GeneratedRegex(@"\b(dolar|euro|avro|sterlin|altın|frank|yen)kaç\b")]
    private static partial Regex MergedRate();

    /// <summary>Cümle başındaki "total" ardından en az iki söz geliyorsa "not al"dır ("Total toplantı perşembeye kaldı").</summary>
    [GeneratedRegex(@"^total,?\s+(?=\S+\s+\S)")]
    private static partial Regex MisheardNote();

    [GeneratedRegex(@"\bbola (ver\p{L}*)")]
    private static partial Regex MisheardBreak();

    [GeneratedRegex(@"\b(?:komodoro|pomodor|bomodoro|pomodora)\b")]
    private static partial Regex MisheardPomodoro();

    [GeneratedRegex(@"\s+(?:lütfen|bana|benim için)(?=\s|$)")]
    private static partial Regex Politeness();

    [GeneratedRegex(@"^(?:(?:tamam(?:dır)?|peki|süper|harika|güzel|çok),? )*(?:teşekkürler|teşekkür ederim|teşekkür ediyorum|sağ ?ol(?:asın)?|eyvallah)(?:,? friday)?$")]
    private static partial Regex ThanksOnly();

    [GeneratedRegex(@"^(?:(?:tamam(?:dır)?|peki|süper|harika|güzel|oldu|anladım|okey|ok|evet|mükemmel|çok güzel|harikasın|süpersin)(?: friday)? ?)+$")]
    private static partial Regex AckOnly();

    [GeneratedRegex(@"(?<=\S)[,\s]+(?:çok )?(?:teşekkürler|teşekkür ederim|teşekkür ediyorum|sağ ?ol(?:asın)?|eyvallah)(?:,? friday)?$")]
    private static partial Regex TrailingThanks();

    // "aç" anlamına gelen söyleyişler: oynat, çal, başlat, dinlemek istiyorum, izlemek istiyorum, açar mısın…
    [GeneratedRegex(@"\s+(?:açar mısın|açabilir misin|açsana|açıver|aç|oynatır mısın|oynatabilir misin|oynatsana|oynat|çalar mısın|çalabilir misin|çalsana|çal|başlat|başlatır mısın|dinlemek istiyorum|dinlemek isterim|dinleyelim|dinlet|izlemek istiyorum|izlemek isterim|izleyelim|izlet)$")]
    private static partial Regex OpenVerbs();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
