using Friday.Core;

namespace Friday.Infrastructure;

/// <summary>Kullanıcının öğrenilen günlük ritmi (bkz. <see cref="ActiveHours"/>): akşam hatırlatmaları ve gün planı buna göre.</summary>
public sealed partial class AssistantTools
{
    /// <summary>Etkinlik izleyicisi; ekran süresi kaydı kapalıyken de verilir (önceden öğrenilen saatler için).</summary>
    public ActivityTracker? Tracker { get; set; }

    /// <summary>Kullanıcının günü genelde bitirdiği saat; öğrenilmediyse 23.00.</summary>
    public TimeSpan DayEnd(DateTime now) => Tracker?.DayEnd(now) ?? ActiveHours.DefaultEnd;

    /// <summary>
    /// "Dün gece kaçta yattım": yatma saati bilinmez, ama bilgisayarın en son kullanıldığı an bilinir (yalnızca saat dilimleri
    /// tutulur, uygulama ya da başlık yok).
    /// </summary>
    private string DaySpanAnswer(string which)
    {
        var now = DateTime.Now;
        var today = ActiveHours.DayOf(now);
        var day = which == "dun" ? today.AddDays(-1) : today;
        if (!Settings.ScreenTime && Tracker is null)
        {
            return "Ekran süresi kaydı kapalı olduğu için bilgisayar başında olduğun saatleri bilmiyorum.";
        }

        if (Tracker?.DaySpan(day) is not { } span)
        {
            return which == "dun" ? "Dün için bilgisayar kaydım yok." : "Bugün henüz bilgisayar başında geçen bir kaydım yok.";
        }

        return which == "dun"
            ? $"Yatma saatini bilemem ama bilgisayarı dün en son {Clock(span.End)} civarı bırakmışsın; güne {Clock(span.Start)} civarı başlamıştın."
            : $"Bugün bilgisayar başına {Clock(span.Start)} civarı geçtin.";
    }

    private QuickReply ActiveHoursAnswer()
    {
        var now = DateTime.Now;
        if (Tracker?.TypicalDay(now) is not { } day)
        {
            return new QuickReply(Settings.ScreenTime
                ? "Günlük ritmini öğrenmek için en az beş günlük kayıt gerekiyor. O zamana kadar akşam hatırlatmalarını 21.30 ile 23.00 arasında yapıyorum."
                : "Ekran süresi kaydı kapalı olduğu için hangi saatlerde bilgisayar başında olduğunu öğrenemiyorum; akşam hatırlatmalarını 21.30 ile 23.00 arasında yapıyorum.");
        }

        var end = DayEnd(now);
        var kind = ActiveHours.DayOf(now).DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? "Hafta sonları" : "Hafta içi";
        return new QuickReply($"{kind} günün genelde {Clock(day.Start)} civarı başlıyor, {Clock(day.End)} civarı bitiyor. "
            + $"Gün sonu sorusunu {Clock(end - TimeSpan.FromMinutes(90))} ile {Clock(end)} arasında, alışkanlık hatırlatmasını {Clock(end - TimeSpan.FromHours(3))} civarında yapıyorum.");
    }

    /// <summary>Gece yarısını geçen süreler saate çevrilir: 25:30 → 01:30.</summary>
    private static string Clock(TimeSpan time) =>
        TimeSpan.FromMinutes((((time.TotalMinutes % 1440) + 1440) % 1440)).ToString(@"hh\:mm", System.Globalization.CultureInfo.InvariantCulture);
}
