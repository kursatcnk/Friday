namespace Friday.Core;

/// <summary>Haftanın bir günü: kısa adı, bilgisayar başında ve odakta geçen dakikalar.</summary>
public sealed record WeekDay(string Label, int ActiveMinutes, int FocusMinutes);

/// <summary>Panodaki bir satır: adı, okunacak değeri ve en büyüğe göre payı (0–1, çubuk genişliği).</summary>
public sealed record WeekItem(string Name, string Value, double Share);

/// <summary>
/// "Haftam" panosu: son 7 günün ekran ve odak süresi, en çok kullanılan uygulamalar, alışkanlıklar, harcamalar ve biten
/// işler tek sayfada; üstte kayıtlardan çıkan tek cümlelik yorum. Bunlar eskiden yalnızca bir Markdown rapor dosyasında
/// ya da ayrı sayfalarda görülebiliyordu. Dil modeli kullanılmaz.
/// </summary>
public sealed record WeekBoard(string Range, string Comment, IReadOnlyList<WeekDay> Days, IReadOnlyList<WeekItem> Apps,
    IReadOnlyList<WeekItem> Habits, IReadOnlyList<WeekItem> Spending, string SpentTotal, int TodosDone)
{
    /// <summary>Haftanın toplam odak süresi (dakika).</summary>
    public int FocusMinutes => Days.Sum(day => day.FocusMinutes);

    /// <summary>Haftanın toplam bilgisayar başı süresi (dakika).</summary>
    public int ActiveMinutes => Days.Sum(day => day.ActiveMinutes);

    /// <summary>Değerleri en büyüğe göre paylara çevirir.</summary>
    public static IReadOnlyList<WeekItem> Shares(IEnumerable<(string Name, double Amount, string Value)> items)
    {
        var list = items.ToList();
        var top = list.Count == 0 ? 0 : list.Max(item => item.Amount);
        return [.. list.Select(item => new WeekItem(item.Name, item.Value, top <= 0 ? 0 : item.Amount / top))];
    }
}
