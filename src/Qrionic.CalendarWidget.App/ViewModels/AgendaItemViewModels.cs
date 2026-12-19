using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Qrionic.CalendarWidget.Core.Agenda;
using Qrionic.CalendarWidget.Core.Formatting;
using Qrionic.CalendarWidget.Core.Ics;
using Qrionic.CalendarWidget.Core.Localization;
using Qrionic.CalendarWidget.Core.Model;
using Qrionic.CalendarWidget.Core.Settings;
using Windows.UI;

namespace Qrionic.CalendarWidget.App.ViewModels;

/// <summary>
/// Base type of the rows inside a day. Rows are updated in place when only "live" values change
/// (now line, progress, past/ongoing), so the list does not re-create elements every minute.
/// </summary>
public abstract partial class AgendaItemViewModel(TypographyViewModel typography) : ObservableObject
{
    public TypographyViewModel Typography { get; } = typography;

    /// <summary>Identity across renders.</summary>
    public abstract string Key { get; }

    /// <summary>Everything that shapes the row except live values. Equal → update in place.</summary>
    public abstract string StaticSignature { get; }

    /// <summary>Copies the live values of a freshly built row with the same key and static signature.</summary>
    public abstract void UpdateLiveFrom(AgendaItemViewModel next);
}

/// <summary>The red "now" line between today's events.</summary>
public sealed partial class NowMarkerViewModel(TypographyViewModel typography, string timeText) : AgendaItemViewModel(typography)
{
    [ObservableProperty]
    public partial string TimeText { get; set; } = timeText;

    public override string Key => "now";

    public override string StaticSignature => "now";

    public override void UpdateLiveFrom(AgendaItemViewModel next) => TimeText = ((NowMarkerViewModel)next).TimeText;
}

/// <summary>One event row (timed or all-day).</summary>
public sealed partial class EventItemViewModel : AgendaItemViewModel
{
    private static readonly Dictionary<string, SolidColorBrush> BrushCache = new(StringComparer.Ordinal);

    public EventItemViewModel(AgendaEntry entry, string calendarName, string calendarColor, Uri? webLink, DisplayFormatter formatter, Localizer loc, TypographyViewModel typography)
        : base(typography)
    {
        var occ = entry.Occurrence;
        var info = occ.Event;
        Title = string.IsNullOrWhiteSpace(info.Title) ? loc["Agenda_NoTitle"] : info.Title;
        IsAllDay = entry.ShowsAsAllDay;
        IsTentative = info.Status == EventStatus.Tentative;
        Location = info.Location;
        Description = TextSanitizer.ToPlainText(info.Description);
        Url = info.Url is { Scheme: "https" or "http" } ? info.Url : null;
        WebLink = webLink;
        EditTooltip = loc["Card_Edit"];
        CalendarName = calendarName;
        ColorHex = info.ColorHex ?? calendarColor;
        ColorBrush = GetBrush(ColorHex);
        ApplyLive(entry);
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
        Key = $"{occ.Key}|{entry.Part}";
        StaticSignature = string.Join('|', Title, TimeText, MetaText, ColorHex, DayBadge, CalendarName, IsTentative,
            Location, Description, Url, WebLink, DetailWhen, EditTooltip);
    }

    public string Title { get; }

    public bool IsAllDay { get; }

    public bool IsTentative { get; }

    public string TimeText { get; }

    public string MetaText { get; }

    public bool HasMeta => MetaText.Length > 0;

    public string? Location { get; }

    public string? Description { get; }

    /// <summary>Link from the event itself (URL property), http(s) only.</summary>
    public Uri? Url { get; }

    /// <summary>Link to the event in the provider's web UI (e.g. Google Calendar), if known.</summary>
    public Uri? WebLink { get; }

    public string CalendarName { get; }

    /// <summary>The hover pencil opens the event in the provider's web UI (no own editor yet).</summary>
    public Visibility EditVisibility => WebLink is null ? Visibility.Collapsed : Visibility.Visible;

    public string EditTooltip { get; }

    public string ColorHex { get; }

    public SolidColorBrush ColorBrush { get; }

    [ObservableProperty]
    public partial double ItemOpacity { get; set; }

    [ObservableProperty]
    public partial double Progress { get; set; }

    /// <summary>Vertical scale of the colour stripe: 1, or the elapsed part while it shows progress.</summary>
    [ObservableProperty]
    public partial double StripeScale { get; set; } = 1;

    /// <summary>The faded full-height stripe behind the elapsed part (progress style "stripe").</summary>
    [ObservableProperty]
    public partial Visibility StripeTrackVisibility { get; set; } = Visibility.Collapsed;

    /// <summary>The light colour fill from the left (progress style "fill").</summary>
    [ObservableProperty]
    public partial Visibility FillVisibility { get; set; } = Visibility.Collapsed;

    public string? DayBadge { get; }

    public bool HasDayBadge => DayBadge is not null;

    public string DetailWhen { get; }

    public Windows.UI.Text.FontStyle TitleStyle => IsTentative ? Windows.UI.Text.FontStyle.Italic : Windows.UI.Text.FontStyle.Normal;

    public override string Key { get; }

    public override string StaticSignature { get; }

    /// <summary>Plain-text summary for the clipboard.</summary>
    public string ToClipboardText() =>
        string.Join(Environment.NewLine, new[] { Title, DetailWhen, Location }.Where(s => !string.IsNullOrWhiteSpace(s)));

    public override void UpdateLiveFrom(AgendaItemViewModel next)
    {
        var other = (EventItemViewModel)next;
        ItemOpacity = other.ItemOpacity;
        Progress = other.Progress;
        StripeScale = other.StripeScale;
        StripeTrackVisibility = other.StripeTrackVisibility;
        FillVisibility = other.FillVisibility;
    }

    private void ApplyLive(AgendaEntry entry)
    {
        ItemOpacity = entry.IsPast ? 0.5 : 1.0;
        Progress = Math.Round(entry.Progress, 3);
        var style = entry.IsOngoing && !IsAllDay ? Typography.ProgressStyle : ProgressStyle.Off;
        StripeScale = style == ProgressStyle.Stripe ? Progress : 1;
        StripeTrackVisibility = style == ProgressStyle.Stripe ? Visibility.Visible : Visibility.Collapsed;
        FillVisibility = style == ProgressStyle.Fill ? Visibility.Visible : Visibility.Collapsed;
    }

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
