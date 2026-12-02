using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Friday.Core;

namespace Friday.Desktop;

/// <summary>Haftam panosunda bir günün çubukları (yükseklikler piksel).</summary>
public sealed record WeekDayView(string Label, double ActiveHeight, double FocusHeight, string Tip);

/// <summary>Panodaki yatay çubuklu bir satır (genişlik piksel).</summary>
public sealed record WeekItemView(string Name, string Value, double Width);

/// <summary>"Haftam" sayfası: son 7 gün tek bakışta (bkz. <see cref="WeekBoard"/>).</summary>
public sealed partial class PanelViewModel
{
    private const double DayBarHeight = 120;
    private const double ItemBarWidth = 180;

    public ObservableCollection<WeekDayView> WeekDays { get; } = [];

    public ObservableCollection<WeekItemView> WeekApps { get; } = [];

    public ObservableCollection<WeekItemView> WeekHabits { get; } = [];

    public ObservableCollection<WeekItemView> WeekSpending { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PageTitle), nameof(PageSubtitle))]
    private bool _isWeek;

    [ObservableProperty]
    private string _weekRange = "";

    [ObservableProperty]
    private string _weekComment = "";

    [ObservableProperty]
    private string _weekFocus = "—";

    [ObservableProperty]
    private string _weekActive = "—";

    [ObservableProperty]
    private string _weekSpent = "—";

    [ObservableProperty]
    private string _weekTodos = "—";

    [ObservableProperty]
    private bool _weekAppsEmpty;

    [ObservableProperty]
    private bool _weekHabitsEmpty;

    [ObservableProperty]
    private bool _weekSpendingEmpty;

    partial void OnIsWeekChanged(bool value)
    {
        if (value)
        {
            RefreshWeek();
        }
    }

    public void RefreshWeek()
    {
        if (_actions.Week() is not { } board)
        {
            return;
        }

        WeekRange = board.Range;
        WeekComment = board.Comment;
        WeekFocus = Duration(board.FocusMinutes);
        WeekActive = Duration(board.ActiveMinutes);
        WeekSpent = board.SpentTotal;
        WeekTodos = board.TodosDone.ToString(TurkishCulture);
        var top = Math.Max(1, board.Days.Max(day => Math.Max(day.ActiveMinutes, day.FocusMinutes)));
        Fill(WeekDays, board.Days.Select(day => new WeekDayView(day.Label, DayBarHeight * day.ActiveMinutes / top, DayBarHeight * day.FocusMinutes / top,
            $"{Duration(day.ActiveMinutes)} bilgisayar başında, {Duration(day.FocusMinutes)} odak")));
        Fill(WeekApps, board.Apps.Select(Item));
        Fill(WeekHabits, board.Habits.Select(Item));
        Fill(WeekSpending, board.Spending.Select(Item));
        (WeekAppsEmpty, WeekHabitsEmpty, WeekSpendingEmpty) = (WeekApps.Count == 0, WeekHabits.Count == 0, WeekSpending.Count == 0);
    }

    private static WeekItemView Item(WeekItem item) => new(item.Name, item.Value, Math.Max(4, ItemBarWidth * item.Share));

    private static void Fill<T>(ObservableCollection<T> target, IEnumerable<T> items)
    {
        target.Clear();
        foreach (var item in items)
        {
            target.Add(item);
        }
    }

    private static string Duration(int minutes) => minutes < 60 ? $"{minutes} dk" : $"{minutes / 60} sa {minutes % 60} dk";
}
