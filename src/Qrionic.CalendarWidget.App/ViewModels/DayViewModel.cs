using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Qrionic.CalendarWidget.Core.Agenda;
using Qrionic.CalendarWidget.Core.Collections;
using Qrionic.CalendarWidget.Core.Formatting;

namespace Qrionic.CalendarWidget.App.ViewModels;

/// <summary>One day block of the agenda: a header line ("Today, Friday  18. Dez.") and its rows.</summary>
public sealed class DayViewModel
{
    public DayViewModel(AgendaDay day, DateOnly today, bool isFirst, DisplayFormatter formatter, IReadOnlyList<AgendaItemViewModel> items, TypographyViewModel typography, string? addTooltip)
    {
        Date = day.Date;
        IsToday = day.IsToday;
        Title = formatter.DayHeading(day.Date, today);
        Subtitle = formatter.DaySubtitle(day.Date, today);
        Items = new ObservableCollection<AgendaItemViewModel>(items);
        Typography = typography;
        DividerVisibility = isFirst ? Visibility.Collapsed : Visibility.Visible;
        AddTooltip = addTooltip ?? string.Empty;
        AddVisibility = addTooltip is null ? Visibility.Collapsed : Visibility.Visible;
        StaticSignature = string.Join('#', Date.DayNumber, IsToday, Title, Subtitle, isFirst, AddTooltip);
    }

    public DateOnly Date { get; }

    public bool IsToday { get; }

    public Visibility TodayVisibility => IsToday ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Sundays have their own heading colour; "today" wins when both apply.</summary>
    public Visibility SundayVisibility => !IsToday && Date.DayOfWeek == DayOfWeek.Sunday ? Visibility.Visible : Visibility.Collapsed;

    public Visibility PlainDayVisibility => !IsToday && Date.DayOfWeek != DayOfWeek.Sunday ? Visibility.Visible : Visibility.Collapsed;

    public string Title { get; }

    public string Subtitle { get; }

    public Visibility DividerVisibility { get; }

    /// <summary>The "+" next to the day heading (only when appointments can be created).</summary>
    public Visibility AddVisibility { get; }

    public string AddTooltip { get; }

    public ObservableCollection<AgendaItemViewModel> Items { get; }

    public TypographyViewModel Typography { get; }

    public string Key => Date.ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Header-related values; if they differ the whole day is replaced.</summary>
    public string StaticSignature { get; }

    /// <summary>Takes over the rows of a freshly built day with the same header, changing as little as possible.</summary>
    public bool TryMerge(DayViewModel next)
    {
        if (StaticSignature != next.StaticSignature)
        {
            return false;
        }

        ListMerge.Apply(Items, next.Items, static i => i.Key, static (current, fresh) =>
        {
            if (current.StaticSignature != fresh.StaticSignature)
            {
                return false;
            }

            current.UpdateLiveFrom(fresh);
            return true;
        });
        return true;
    }
}
