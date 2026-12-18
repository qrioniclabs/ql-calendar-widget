using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Qrionic.CalendarWidget.Core.Agenda;
using Qrionic.CalendarWidget.Core.Formatting;
using Qrionic.CalendarWidget.Core.Ics;
using Qrionic.CalendarWidget.Core.Localization;
using Qrionic.CalendarWidget.Core.Model;
using Windows.UI;

namespace Qrionic.CalendarWidget.App.ViewModels;

/// <summary>Base type of the rows inside a day.</summary>
public abstract class AgendaItemViewModel
{
    protected AgendaItemViewModel(TypographyViewModel typography) => Typography = typography;

    public TypographyViewModel Typography { get; }

    /// <summary>Everything that influences rendering; used to skip unchanged days.</summary>
    public abstract string Signature { get; }
}

/// <summary>The red "now" line between today's events.</summary>
public sealed class NowMarkerViewModel(TypographyViewModel typography, string timeText) : AgendaItemViewModel(typography)
{
    public string TimeText { get; } = timeText;

    public override string Signature => "now|" + TimeText;
}

/// <summary>One event row (timed or all-day).</summary>
public sealed class EventItemViewModel : AgendaItemViewModel
{
    private static readonly Dictionary<string, SolidColorBrush> BrushCache = new(StringComparer.Ordinal);

    public EventItemViewModel(AgendaEntry entry, string calendarName, string calendarColor, DisplayFormatter formatter, Localizer loc, TypographyViewModel typography)
        : base(typography)
    {
        var occ = entry.Occurrence;
        var info = occ.Event;
        Entry = entry;
        Title = string.IsNullOrWhiteSpace(info.Title) ? loc["Agenda_NoTitle"] : info.Title;
        IsAllDay = entry.ShowsAsAllDay;
        IsTentative = info.Status == EventStatus.Tentative;
        Location = info.Location;
        Description = TextSanitizer.ToPlainText(info.Description);
        Url = info.Url is { Scheme: "https" or "http" } ? info.Url : null;
        CalendarName = calendarName;
        ColorHex = info.ColorHex ?? calendarColor;
        ColorBrush = GetBrush(ColorHex);
        ItemOpacity = entry.IsPast ? 0.5 : 1.0;
        IsOngoing = entry.IsOngoing;
        Progress = entry.Progress;
        DayBadge = entry.DayCount > 1 ? loc.Format("Agenda_DayOfDays", entry.DayIndex, entry.DayCount) : null;

        switch (entry.Part)
        {
            case EntryPart.Last when !occ.IsAllDay:
                TimeText = loc.Format("Agenda_Until", formatter.FormatTime(occ.End));
                break;
            case EntryPart.SingleDay or EntryPart.First when !occ.IsAllDay:
                TimeText = formatter.FormatTime(occ.Start);
                break;
            default:
                TimeText = loc["Agenda_AllDay"];
                break;
        }

        var meta = new List<string>(2);
        if (!IsAllDay && entry.Part == EntryPart.SingleDay && occ.End > occ.Start)
        {
            meta.Add(loc.Format("Agenda_Until", formatter.FormatTime(occ.End)));
        }
        else if (!IsAllDay && entry.Part == EntryPart.First)
        {
            meta.Add(loc.Format("Agenda_Until", $"{formatter.WeekdayShort(DateOnly.FromDateTime(occ.End))} {formatter.FormatTime(occ.End)}"));
        }

        if (Location is not null)
        {
            meta.Add(Location);
        }

        MetaText = string.Join(" · ", meta);
        DetailWhen = BuildDetailWhen(occ, formatter, loc);
        Signature = string.Join('|', occ.Key, Title, TimeText, MetaText, ColorHex, entry.IsPast, entry.IsOngoing,
            Math.Round(entry.Progress * 50), DayBadge, CalendarName, IsTentative);
    }

    public AgendaEntry Entry { get; }

    public string Title { get; }

    public bool IsAllDay { get; }

    public bool IsTentative { get; }

    public string TimeText { get; }

    public string MetaText { get; }

    public bool HasMeta => MetaText.Length > 0;

    public string? Location { get; }

    public string? Description { get; }

    public Uri? Url { get; }

    public string CalendarName { get; }

    public string ColorHex { get; }

    public SolidColorBrush ColorBrush { get; }

    public double ItemOpacity { get; }

    public bool IsOngoing { get; }

    public double Progress { get; }

    public string? DayBadge { get; }

    public bool HasDayBadge => DayBadge is not null;

    public string DetailWhen { get; }

    public Windows.UI.Text.FontStyle TitleStyle => IsTentative ? Windows.UI.Text.FontStyle.Italic : Windows.UI.Text.FontStyle.Normal;

    public Visibility ProgressVisibility => IsOngoing ? Visibility.Visible : Visibility.Collapsed;

    public override string Signature { get; }

    private static string BuildDetailWhen(EventOccurrence occ, DisplayFormatter f, Localizer loc)
    {
        var startDate = DateOnly.FromDateTime(occ.Start);
        if (occ.IsAllDay)
        {
            var lastDate = DateOnly.FromDateTime(occ.End.AddDays(-1));
            return lastDate > startDate
                ? $"{f.MediumDate(startDate)} – {f.MediumDate(lastDate)}"
                : $"{f.MediumDate(startDate)} · {loc["Agenda_AllDay"]}";
        }

        var endDate = DateOnly.FromDateTime(occ.End);
        if (endDate == startDate || (occ.End.TimeOfDay == TimeSpan.Zero && endDate == startDate.AddDays(1)))
        {
            return occ.End > occ.Start
                ? $"{f.MediumDate(startDate)} · {f.FormatTimeRange(occ.Start, occ.End)}"
                : $"{f.MediumDate(startDate)} · {f.FormatTime(occ.Start)}";
        }

        return $"{f.MediumDate(startDate)} {f.FormatTime(occ.Start)} – {f.MediumDate(endDate)} {f.FormatTime(occ.End)}";
    }

    private static SolidColorBrush GetBrush(string hex)
    {
        if (BrushCache.TryGetValue(hex, out var brush))
        {
            return brush;
        }

        var color = CssColor.TryParse(hex, out var normalized)
            ? ToColor(normalized)
            : Colors.SteelBlue;
        brush = new SolidColorBrush(color);
        BrushCache[hex] = brush;
        return brush;
    }

    internal static Color ToColor(string hex)
    {
        var (r, g, b) = CssColor.ToRgb(hex);
        return Color.FromArgb(255, r, g, b);
    }
}
