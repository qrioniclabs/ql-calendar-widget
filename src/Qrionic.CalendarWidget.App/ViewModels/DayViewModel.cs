using Microsoft.UI.Xaml;
using Qrionic.CalendarWidget.Core.Agenda;
using Qrionic.CalendarWidget.Core.Formatting;

namespace Qrionic.CalendarWidget.App.ViewModels;

/// <summary>One day block of the agenda: date tile, label and its rows.</summary>
public sealed class DayViewModel
{
    public DayViewModel(AgendaDay day, DateOnly today, bool isFirst, DisplayFormatter formatter, IReadOnlyList<AgendaItemViewModel> items, TypographyViewModel typography)
    {
        Date = day.Date;
        IsToday = day.IsToday;
        DayNumber = formatter.DayNumber(day.Date);
        MonthShort = formatter.MonthShort(day.Date).ToUpper(formatter.FormatCulture);
        Title = formatter.DayTitle(day.Date, today);
        Subtitle = day.Date == today || day.Date == today.AddDays(1) ? formatter.WeekdayLong(day.Date) : string.Empty;
        Items = items;
        Typography = typography;
        DividerVisibility = isFirst ? Visibility.Collapsed : Visibility.Visible;
        Signature = string.Join('#', Date.DayNumber, IsToday, Title, Subtitle, MonthShort, isFirst)
            + "#" + string.Join('#', items.Select(i => i.Signature));
    }

    public DateOnly Date { get; }

    public bool IsToday { get; }

    public Visibility TodayVisibility => IsToday ? Visibility.Visible : Visibility.Collapsed;

    public Visibility NotTodayVisibility => IsToday ? Visibility.Collapsed : Visibility.Visible;

    public string DayNumber { get; }

    public string MonthShort { get; }

    public string Title { get; }

    public string Subtitle { get; }

    public bool HasSubtitle => Subtitle.Length > 0;

    public Visibility DividerVisibility { get; }

    public IReadOnlyList<AgendaItemViewModel> Items { get; }

    public TypographyViewModel Typography { get; }

    public string Signature { get; }
}
