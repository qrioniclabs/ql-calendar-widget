using System.Globalization;
using System.Text.RegularExpressions;
using Qrionic.CalendarWidget.Core.Localization;
using Qrionic.CalendarWidget.Core.Settings;

namespace Qrionic.CalendarWidget.Core.Formatting;

/// <summary>
/// All date/time text of the UI. Words ("Today") come from the UI language, while patterns
/// (order, month names, 12/24 h) come from the format culture – exactly like Windows separates
/// "display language" and "regional format".
/// </summary>
public sealed partial class DisplayFormatter
{
    private readonly Localizer _localizer;
    private readonly string _timePattern;
    private readonly bool _appendInvariantDesignator;
    private readonly string _dateWithYearPattern;

    public DisplayFormatter(CultureInfo formatCulture, ClockFormat clock, Localizer localizer)
    {
        ArgumentNullException.ThrowIfNull(formatCulture);
        FormatCulture = formatCulture;
        Clock = clock;
        _localizer = localizer;
        (_timePattern, _appendInvariantDesignator) = ResolveTimePattern(formatCulture, clock);
        _dateWithYearPattern = StripWeekday(formatCulture.DateTimeFormat.LongDatePattern);
        Uses12HourClock = _timePattern.Contains('h', StringComparison.Ordinal);
    }

    public CultureInfo FormatCulture { get; }

    public ClockFormat Clock { get; }

    public bool Uses12HourClock { get; }

    /// <summary>Resolves the culture used for formats (<c>system</c> = current regional format).</summary>
    public static CultureInfo ResolveFormatCulture(string? setting, CultureInfo systemCulture)
    {
        if (string.IsNullOrWhiteSpace(setting) || setting == LanguageSetting.System || !SettingsNormalizer.IsValidFormatCulture(setting))
        {
            return systemCulture;
        }

        return CultureInfo.GetCultureInfo(setting);
    }

    public string FormatTime(DateTime time)
    {
        var text = time.ToString(_timePattern, FormatCulture).Trim();
        return _appendInvariantDesignator ? $"{text} {(time.Hour < 12 ? "AM" : "PM")}" : text;
    }

    public string FormatTimeRange(DateTime start, DateTime end) => $"{FormatTime(start)} – {FormatTime(end)}";

    public string DayNumber(DateOnly date) => date.Day.ToString(FormatCulture);

    /// <summary>Abbreviated weekday without trailing dot, e.g. "Fr" / "Fri".</summary>
    public string WeekdayShort(DateOnly date) =>
        FormatCulture.DateTimeFormat.GetAbbreviatedDayName(date.DayOfWeek).TrimEnd('.');

    /// <summary>Abbreviated month without trailing dot, e.g. "Dez" / "Dec".</summary>
    public string MonthShort(DateOnly date) =>
        FormatCulture.DateTimeFormat.GetAbbreviatedMonthName(date.Month).TrimEnd('.');

    /// <summary>Medium date for detail views, e.g. "Fr., 18. Dez. 2026" / "Fri, Dec 18, 2026".</summary>
    public string MediumDate(DateOnly date)
    {
        var dtf = FormatCulture.DateTimeFormat;
        var pattern = _dateWithYearPattern.Replace("MMMM", "MMM", StringComparison.Ordinal);
        var weekday = dtf.GetAbbreviatedDayName(date.DayOfWeek);
        return $"{weekday}, {date.ToString(pattern, FormatCulture)}";
    }

    public string WeekdayLong(DateOnly date) =>
        Capitalize(FormatCulture.DateTimeFormat.GetDayName(date.DayOfWeek));

    /// <summary>"Today", "Tomorrow" or the weekday name.</summary>
    public string DayTitle(DateOnly date, DateOnly today)
    {
        if (date == today)
        {
            return _localizer["Agenda_Today"];
        }

        return date == today.AddDays(1) ? _localizer["Agenda_Tomorrow"] : WeekdayLong(date);
    }

    /// <summary>
    /// Heading of a day in the agenda, always with the weekday: "Today, Friday",
    /// "Tomorrow, Saturday", "Sunday". The weekday keeps the culture's own casing after the comma.
    /// </summary>
    public string DayHeading(DateOnly date, DateOnly today) =>
        date == today || date == today.AddDays(1)
            ? $"{DayTitle(date, today)}, {FormatCulture.DateTimeFormat.GetDayName(date.DayOfWeek)}"
            : WeekdayLong(date);

    /// <summary>
    /// Compact date next to the day heading: "21. Dez." / "Dec 21". Adds the year only when it
    /// differs from today's.
    /// </summary>
    public string DaySubtitle(DateOnly date, DateOnly today)
    {
        var pattern = (date.Year == today.Year ? FormatCulture.DateTimeFormat.MonthDayPattern : _dateWithYearPattern)
            .Replace("MMMM", "MMM", StringComparison.Ordinal);
        return date.ToString(pattern, FormatCulture);
    }

    /// <summary>"December 2026".</summary>
    public string MonthYear(DateOnly date) =>
        Capitalize(date.ToString(FormatCulture.DateTimeFormat.YearMonthPattern, FormatCulture));

    /// <summary>Full date for detail views, e.g. "Friday, 18 December 2026".</summary>
    public string LongDate(DateOnly date) => Capitalize(date.ToString(FormatCulture.DateTimeFormat.LongDatePattern, FormatCulture));

    /// <summary>Short relative time stamp for status lines (time if today, otherwise date + time).</summary>
    public string Timestamp(DateTime local, DateTime now) =>
        local.Date == now.Date
            ? FormatTime(local)
            : $"{local.ToString(FormatCulture.DateTimeFormat.ShortDatePattern, FormatCulture)} {FormatTime(local)}";

    internal static (string Pattern, bool AppendInvariantDesignator) ResolveTimePattern(CultureInfo culture, ClockFormat clock)
    {
        var pattern = culture.DateTimeFormat.ShortTimePattern;
        var cultureIs12h = pattern.Contains('h', StringComparison.Ordinal);
        return clock switch
        {
            ClockFormat.H24 when cultureIs12h => ("HH:mm", false),

            // Cultures with a 24 h default often have empty AM/PM designators: fall back to AM/PM.
            ClockFormat.H12 when !cultureIs12h => string.IsNullOrEmpty(culture.DateTimeFormat.AMDesignator)
                ? ("h:mm", true)
                : ("h:mm tt", false),
            _ => (pattern, false),
        };
    }

    private string StripWeekday(string longDatePattern)
    {
        var stripped = WeekdayRegex().Replace(longDatePattern, string.Empty).Trim(' ', ',');
        return stripped.Length == 0 ? FormatCulture.DateTimeFormat.ShortDatePattern : stripped;
    }

    private string Capitalize(string s) =>
        string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0], FormatCulture) + s[1..];

    [GeneratedRegex(@"d{4,}[,\.]?\s*")]
    private static partial Regex WeekdayRegex();
}
