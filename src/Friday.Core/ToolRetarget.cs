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
}
