using System.Globalization;
using System.Text.RegularExpressions;

namespace Friday.Core;

/// <summary>
/// Modelin açıkça istenenden başka bir kayıt aracını seçtiği çağrıları düzeltir. Ölçümde "Arkadaşım şunu yazdı: "Yarın
/// akşam 7'de Kadıköy'de buluşalım…" bunu hatırlatıcıya ekle" isteğine üç denemenin üçünde de zamanlı bir yapılacak işi
/// eklendi; kullanıcı hatırlatma istemişti ve uyarı hiç çalmayacaktı.
/// </summary>
public static partial class ToolRetarget
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>
    /// "30 saniyelik kronometre": süre söylenmişse bu bir geri sayımdır. Model yine de kronometreyi başlatırsa süresiz sayar,
    /// hiç durmaz ve süre dolunca haber verilmez; çağrı aynı süreli zamanlayıcıya çevrilir. Süre yoksa null.
    /// </summary>
    public static ToolCall? AsCountdown(ToolCall call, string request)
    {
        if (call.Name != "kronometre" || call.Arguments.GetValueOrDefault("islem") is { Length: > 0 } action && action != "baslat"
            || SaidDuration().Match(request.ToLower(Turkish)) is not { Success: true } match)
        {
            return null;
        }

        var number = match.Groups["p"].Success ? QuickIntents.ParseNumber(match.Groups["p"].Value + " " + match.Groups["n"].Value) : null;
        if ((number ?? QuickIntents.ParseNumber(match.Groups["n"].Value)) is not { } count || count <= 0)
        {
            return null;
        }

        var minutes = match.Groups["u"].Value switch { "saniye" => count / 60, "saat" => count * 60, _ => count };
        return new ToolCall("zamanlayici", new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["dakika"] = minutes.ToString("0.###", CultureInfo.InvariantCulture),
            ["not"] = ""
        });
    }

    // "otuz saniye", "on beş dakika", "30 saniyelik": iki sözcüklü sayılar için önceki sözcük de alınır.
    [GeneratedRegex(@"(?:(?<p>\p{L}+) )?(?<n>\d+|\p{L}+) (?<u>saniye|dakika|saat)")]
    private static partial Regex SaidDuration();

    /// <summary>
    /// Kullanıcı hatırlatma istediyse ve model aynı turda hatırlatma kurmadan zamanı belli bir yapılacak işi eklemeye
    /// kalktıysa çağrının hatırlatma hali; değilse null.
    /// </summary>
    public static ToolCall? AsReminder(ToolCall call, string request, IReadOnlyList<ToolCall> calls, DateTime now)
    {
        if (call.Name != "yapilacaklar" || call.Arguments.GetValueOrDefault("islem") != "ekle"
            || calls.Any(other => other.Name is "hatirlatici" or "kosullu_hatirlatici" or "zamanlayici"))
        {
            return null;
        }

        var text = request.ToLower(Turkish);
        if (!Reminder().IsMatch(text) || text.Contains("yapılacak", StringComparison.Ordinal))
        {
            return null;
        }

        var what = call.Arguments.GetValueOrDefault("metin") ?? "";
        var when = call.Arguments.GetValueOrDefault("zaman") is { Length: > 0 } said && TurkishTime.Parse(said, now) is { } at && at > now
            ? said
            : TurkishTime.Parse(what, now) is { } inText && inText > now ? what : null;
        return when is null || what.Length == 0
            ? null
            : new ToolCall("hatirlatici", new Dictionary<string, string>(StringComparer.Ordinal) { ["islem"] = "ekle", ["metin"] = what, ["zaman"] = when });
    }

    [GeneratedRegex(@"hatırlat|unutturma|haber ver")]
    private static partial Regex Reminder();

    /// <summary>
    /// Tek zaman alanına yazılmış birden çok zaman ("her sabah 9, her öğlen 1, her akşam 9", "salı 10'da ve perşembe 14'te"):
    /// her biri tek başına anlaşılıyorsa liste; değilse null. Model ilaç saatlerini böyle yazdı ve yalnızca biri kuruldu.
    /// </summary>
    public static IReadOnlyList<string>? SeveralTimes(string when, DateTime now)
    {
        var pieces = TimeSeparator().Split(when.Trim()).Select(piece => piece.Trim()).Where(piece => piece.Length > 0).ToList();
        return pieces.Count is >= 2 and <= 6
               && pieces.All(piece => piece.Any(char.IsDigit) && (RepeatRule.FromPhrase(piece) is not null || TurkishTime.Parse(piece, now) is not null))
            ? pieces
            : null;
    }

    [GeneratedRegex(@"\s*,\s*|\s+ve\s+")]
    private static partial Regex TimeSeparator();

    /// <summary>
    /// Hatırlatmanın zamanına kullanıcının söyleyip modelin yazmadığı günü, gün bölümünü ve tekrarı ekler: "yarın erken
    /// kalkacağım, 6'da uyandır" isteğinde model zamanı "6'da" yazdı ve hatırlatma bugün 18:00'e kuruldu; "pazartesiden
    /// itibaren her gün 7'de uyandır" her pazartesiye dönüştü. Değişiklik yoksa null.
    /// </summary>
    public static ToolCall? RepairTime(ToolCall call, string request)
    {
        if (call.Name != "hatirlatici" || call.Arguments.GetValueOrDefault("islem") is not ("ekle" or "kur")
            || call.Arguments.GetValueOrDefault("zaman") is not { Length: > 0 } said)
        {
            return null;
        }

        var text = request.ToLower(Turkish);
        var when = said.ToLower(Turkish);
        if (Relative().IsMatch(when))
        {
            // "30 dakika sonra", "2 saat sonra": şimdiye göredir, gün ya da gün bölümü eklenmez.
            return null;
        }

        var repaired = when;
        if (EveryDay().Match(text) is { Success: true } every && EveryWeekday().IsMatch(repaired) && !EveryWeekday().IsMatch(text))
        {
            repaired = EveryWeekday().Replace(repaired, every.Value);
        }

        // "Her salı ve perşembe 18:00'de": model ikinci günü tek seferlik yazıyordu ("perşembe 18:00'de").
        if (!repaired.Contains("her ", StringComparison.Ordinal) && EveryDays().Match(text) is { Success: true } days
            && DayWord().Match(repaired) is { Success: true } named && days.Value.Contains(named.Value, StringComparison.Ordinal))
        {
            repaired = "her " + repaired;
        }

        if (!repaired.Contains("her ", StringComparison.Ordinal) && !DayWord().IsMatch(repaired)
            && DayWord().Matches(text).Select(match => match.Value).Distinct().ToList() is [var day])
        {
            repaired = $"{day} {repaired}";
        }

        if (HourOnly().IsMatch(repaired) && !PartWord().IsMatch(repaired))
        {
            var part = PartWord().Matches(text).Select(match => match.Value).Distinct().ToList() is [var one] ? one
                : WakeUp().IsMatch(text) ? "sabah" : null;
            if (part is not null)
            {
                var hour = HourOnly().Match(repaired);
                repaired = repaired.Insert(hour.Index, part + " ");
            }
        }

        if (repaired == when)
        {
            return null;
        }

        var arguments = new Dictionary<string, string>(call.Arguments, StringComparer.Ordinal) { ["zaman"] = repaired };
        return call with { Arguments = arguments };
    }

    [GeneratedRegex(@"\b(?:bugün|yarından sonra|yarın|öbür gün|hafta sonu|pazartesi|salı|çarşamba|perşembe|cumartesi|cuma|pazar|\d{1,2} (?:ocak|şubat|mart|nisan|mayıs|haziran|temmuz|ağustos|eylül|ekim|kasım|aralık))(?=\b|['’ ]|$)")]
    private static partial Regex DayWord();

    [GeneratedRegex(@"\b(?:sabah|öğleden sonra|öğlen|öğle|akşamüstü|akşam|gece)")]
    private static partial Regex PartWord();

    // "11 aralık 20:00" içindeki 11 bir gündür, saat değil; 12 ve sonrası zaten gün bölümü gerektirmez.
    [GeneratedRegex(@"\b(?:0?\d|1[01])(?:[:.]\d{2})?(?:['’]?(?:de|da|te|ta))?\b(?! ?(?:ocak|şubat|mart|nisan|mayıs|haziran|temmuz|ağustos|eylül|ekim|kasım|aralık))(?![:.]?\d)")]
    private static partial Regex HourOnly();

    [GeneratedRegex(@"uyandır|uyanmam|kaldır beni|beni kaldır|kalkmam|kalkacağım")]
    private static partial Regex WakeUp();

    [GeneratedRegex(@"\b(?:dakika|saniye|saat|gün|hafta) (?:sonra|önce|içinde)|\bsonra\b")]
    private static partial Regex Relative();

    [GeneratedRegex(@"\bher (?:(?:pazartesi|salı|çarşamba|perşembe|cumartesi|cuma|pazar)(?:,| ve| ile)? ?)+")]
    private static partial Regex EveryDays();

    [GeneratedRegex(@"her (?:gün|sabah|akşam)")]
    private static partial Regex EveryDay();

    [GeneratedRegex(@"her (?:pazartesi|salı|çarşamba|perşembe|cumartesi|cuma|pazar)\b")]
    private static partial Regex EveryWeekday();

    /// <summary>
    /// Kayıt silen ya da iptal eden bir çağrı, kullanıcının sözünde silme, iptal ya da bitirme yokken mi yapılıyor? Ölçümde
    /// "bu akşam 9'dan sonra bildirim gelmesin" isteğine model çalışan iki zamanlayıcıyı iptal etti.
    /// </summary>
    public static bool UnaskedRemoval(ToolCall call, string request) => UnaskedDelete(call, request) || UnaskedChange(call, request);

    /// <summary>
    /// Kullanıcı istemeden ayar ya da kayıt değiştiren çağrılar: "annemin doğum gününe ne alsam, bütçem 1000 lira" aylık
    /// bütçeyi 1000'e çekmişti; "3 gün spora gittim, toplam kaç saat koşmuşum" iki anlamsız alışkanlık kaydı yapmıştı.
    /// </summary>
    private static bool UnaskedChange(ToolCall call, string request)
    {
        var text = request.ToLower(Turkish);
        var action = call.Arguments.GetValueOrDefault("islem")?.ToLower(Turkish) ?? "";
        return (call.Name, action) switch
        {
            ("harcama", "butce") => !BudgetSet().IsMatch(text),
            ("aliskanlik", "yaptim") => SumQuestion().IsMatch(text) && !text.Contains("işaretle", StringComparison.Ordinal),
            // "Toplantı notu: … bunu kaydet": pano_kaydet panodaki metni kaydeder; kullanıcı panodan söz etmediyse yanlış içeriktir.
            ("pano_kaydet", _) => !Clipboard().IsMatch(text),
            _ => false
        };
    }

    [GeneratedRegex(@"pano|kopyala|yapıştırdığım|seçili|seçtiğim")]
    private static partial Regex Clipboard();

    [GeneratedRegex(@"bütçe\p{L}* (?:[\p{L}\d.,'’]+ ){0,4}?(?:olsun|yap|ayarla|belirle|koy|çek|ayır|düşür|artır|güncelle)|aylık bütçe|bütçe(?:m|mi|yi) (?:kaldır|sil|sıfırla)")]
    private static partial Regex BudgetSet();

    [GeneratedRegex(@"\b(?:kaç|ne kadar|toplam|hesapla)\b")]
    private static partial Regex SumQuestion();

    private static bool UnaskedDelete(ToolCall call, string request)
    {
        var action = call.Arguments.GetValueOrDefault("islem")?.Trim('<', '|', '"', '>', ' ').ToLower(Turkish) ?? "";
        var removing = (call.Name, action) switch
        {
            ("zamanlayici", var a) when a.Contains("iptal", StringComparison.Ordinal) => true,
            ("hatirlatici" or "yapilacaklar" or "not" or "kosullu_hatirlatici", "sil") => true,
            ("harcama", "silson" or "sil") => true,
            ("liste", "temizle") => true,
            ("kronometre", "sifirla") => true,
            _ => false
        };
        return removing && !Removal().IsMatch(request.ToLower(Turkish));
    }

    [GeneratedRegex(@"\bsil|iptal|kaldır|temizle|vazgeç|unut|boşalt|sıfırla|gerek (?:yok|kalmadı)|lazım değil|istemiyorum|durdur|kapat|bitir|\bbitti|hallettim|yaptım|aldım|ödedim|ettim|yanlış|geri al|çıkar|at\b")]
    private static partial Regex Removal();
}
