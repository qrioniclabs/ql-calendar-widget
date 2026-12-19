using System.Globalization;
using Ical.Net;
using Ical.Net.CalendarComponents;
using Ical.Net.DataTypes;
using Ical.Net.Evaluation;
using Qrionic.CalendarWidget.Core.Model;
using EventStatus = Qrionic.CalendarWidget.Core.Model.EventStatus;
using IcalCalendar = Ical.Net.Calendar;

namespace Qrionic.CalendarWidget.Core.Ics;

/// <summary>Thrown when an ICS document cannot be parsed at all.</summary>
public sealed class IcsParseException : Exception
{
    public IcsParseException(string message) : base(message) { }

    public IcsParseException(string message, Exception inner) : base(message, inner) { }

    public IcsParseException() { }
}

/// <summary>
/// A parsed iCalendar document that can expand its (recurring) events into
/// <see cref="EventOccurrence"/>s for a given window.
/// </summary>
/// <remarks>
/// Ical.Net objects are not thread-safe; all expansion is serialized through a lock.
/// Expansion is defensive: a single broken event never takes the whole calendar down.
/// </remarks>
public sealed class IcsCalendar
{
    /// <summary>Hard cap of occurrences per expansion (protects against pathological feeds).</summary>
    public const int DefaultMaxOccurrences = 5000;

    private static readonly TimeSpan MaxEventSpan = TimeSpan.FromDays(400);
    private static readonly TimeSpan QueryMargin = TimeSpan.FromDays(2);
    private static readonly TimeSpan MaxAlarmOffset = TimeSpan.FromDays(60);
    private const int MaxAlarmsPerEvent = 10;

    private readonly IcalCalendar _calendar;
    private readonly Lock _gate = new();
    private readonly TimeSpan _longestEvent;

    private IcsCalendar(IcalCalendar calendar, Guid sourceId)
    {
        _calendar = calendar;
        SourceId = sourceId;
        CalendarName = ReadCalendarProperty(calendar, "X-WR-CALNAME");
        EventCount = calendar.Events.Count;
        _longestEvent = ComputeLongestEvent(calendar);
    }

    public Guid SourceId { get; }

    /// <summary>Calendar display name if the feed provides one (<c>X-WR-CALNAME</c>).</summary>
    public string? CalendarName { get; }

    /// <summary>Number of VEVENT components (masters + overrides).</summary>
    public int EventCount { get; }

    /// <summary>
    /// Parses an ICS document.
    /// </summary>
    /// <exception cref="IcsParseException">The content is not a usable iCalendar document.</exception>
    public static IcsCalendar Parse(string icsText, Guid sourceId)
    {
        ArgumentNullException.ThrowIfNull(icsText);
        if (!LooksLikeICalendar(icsText))
        {
            throw new IcsParseException("Content is not an iCalendar document (missing BEGIN:VCALENDAR).");
        }

        IcalCalendar? calendar;
        try
        {
            calendar = IcalCalendar.Load(icsText);
        }
        catch (Exception ex)
        {
            throw new IcsParseException("The iCalendar document could not be parsed.", ex);
        }

        return calendar is null
            ? throw new IcsParseException("The iCalendar document is empty.")
            : new IcsCalendar(calendar, sourceId);
    }

    /// <summary>Cheap sniffing used to reject HTML error/login pages before parsing.</summary>
    public static bool LooksLikeICalendar(string text)
    {
        var span = text.AsSpan().TrimStart().TrimStart('\uFEFF').TrimStart();
        return span.StartsWith("BEGIN:VCALENDAR", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Returns all non-cancelled occurrences overlapping <c>[fromLocal, toLocal)</c>
    /// (wall clock in <paramref name="timeZone"/>), sorted by start.
    /// </summary>
    public IReadOnlyList<EventOccurrence> GetOccurrences(
        DateTime fromLocal,
        DateTime toLocal,
        TimeZoneInfo timeZone,
        int maxOccurrences = DefaultMaxOccurrences)
    {
        ArgumentNullException.ThrowIfNull(timeZone);
        if (toLocal <= fromLocal)
        {
            return [];
        }

        // Query a wider UTC window: events that started before the window but are still
        // running, and floating/all-day values whose UTC comparison is fuzzy. Exact filtering
        // happens afterwards on wall-clock values.
        var queryStart = ToUtcSafe(fromLocal - _longestEvent - QueryMargin, timeZone);
        var queryEnd = ToUtcSafe(toLocal + QueryMargin, timeZone);

        lock (_gate)
        {
            List<Occurrence> raw;
            try
            {
                raw = Expand(_calendar.GetOccurrences<CalendarEvent>(queryStart, CreateOptions()), queryEnd, maxOccurrences);
            }
            catch (Exception)
            {
                // One malformed component (e.g. an invalid RRULE) can break calendar-wide
                // evaluation. Fall back to evaluating each event individually.
                raw = ExpandPerEvent(queryStart, queryEnd, maxOccurrences);
            }

            var infoCache = new Dictionary<CalendarEvent, CalendarEventInfo>(ReferenceEqualityComparer.Instance);
            var result = new List<EventOccurrence>(raw.Count);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var occurrence in raw)
            {
                if (occurrence.Source is not CalendarEvent evt)
                {
                    continue;
                }

                if (!infoCache.TryGetValue(evt, out var info))
                {
                    info = ToInfo(evt, SourceId, timeZone);
                    infoCache[evt] = info;
                }

                if (info.Status == EventStatus.Cancelled)
                {
                    continue;
                }

                var mapped = Map(occurrence, info, timeZone);
                if (mapped is null || mapped.End <= fromLocal || mapped.Start >= toLocal)
                {
                    continue;
                }

                if (seen.Add(mapped.Key))
                {
                    result.Add(mapped);
                }
            }

            result.Sort(static (a, b) =>
            {
                var c = a.Start.CompareTo(b.Start);
                return c != 0 ? c : a.End.CompareTo(b.End);
            });
            return result;
        }
    }

    private static EvaluationOptions CreateOptions() => new() { MaxUnmatchedIncrementsLimit = 10_000 };

    private static List<Occurrence> Expand(IEnumerable<Occurrence> source, CalDateTime queryEnd, int max)
    {
        var list = new List<Occurrence>();
        foreach (var occurrence in source.TakeWhileBefore(queryEnd))
        {
            list.Add(occurrence);
            if (list.Count >= max)
            {
                break;
            }
        }

        return list;
    }

    private List<Occurrence> ExpandPerEvent(CalDateTime queryStart, CalDateTime queryEnd, int max)
    {
        // Overrides (RECURRENCE-ID) replace instances of their master. Evaluating events one by
        // one loses that link, so we suppress master instances that have an override.
        var overridden = new HashSet<(string Uid, DateTime Utc)>();
        foreach (var evt in _calendar.Events)
        {
            if (evt.RecurrenceIdentifier?.StartTime is { } rid && evt.Uid is { } uid)
            {
                overridden.Add((uid, SafeUtc(rid)));
            }
        }

        var list = new List<Occurrence>();
        foreach (var evt in _calendar.Events)
        {
            try
            {
                foreach (var occurrence in Expand(evt.GetOccurrences(queryStart, CreateOptions()), queryEnd, max))
                {
                    if (evt.RecurrenceIdentifier is null && evt.Uid is { } uid
                        && overridden.Contains((uid, SafeUtc(occurrence.Period.StartTime))))
                    {
                        continue;
                    }

                    list.Add(occurrence);
                }
            }
            catch (Exception)
            {
                // Skip only the broken event.
            }

            if (list.Count >= max)
            {
                break;
            }
        }

        list.Sort(static (a, b) => SafeUtc(a.Period.StartTime).CompareTo(SafeUtc(b.Period.StartTime)));
        return list;
    }

    private static EventOccurrence? Map(Occurrence occurrence, CalendarEventInfo info, TimeZoneInfo tz)
    {
        var period = occurrence.Period;
        var startCal = period.StartTime;
        if (startCal is null)
        {
            return null;
        }

        var isAllDay = !startCal.HasTime;
        var start = ToWallClock(startCal, tz);

        DateTime end;
        var endCal = SafeEffectiveEnd(period);
        if (endCal is null)
        {
            end = isAllDay ? start.AddDays(1) : start;
        }
        else
        {
            end = isAllDay && endCal.HasTime ? endCal.Date.ToDateTime(TimeOnly.MinValue) : ToWallClock(endCal, tz);
        }

        if (isAllDay && end <= start)
        {
            end = start.AddDays(1);
        }
        else if (end < start)
        {
            end = start;
        }

        return new EventOccurrence
        {
            Event = info,
            IsAllDay = isAllDay,
            Start = start,
            End = end,
            RecurrenceInstance = GetRecurrenceInstance(occurrence.Source as CalendarEvent, startCal),
        };
    }

    private static string? GetRecurrenceInstance(CalendarEvent? evt, CalDateTime occurrenceStart)
    {
        if (evt is null || (evt.RecurrenceRule is null && evt.RecurrenceIdentifier is null))
        {
            return null;
        }

        var original = evt.RecurrenceIdentifier?.StartTime ?? occurrenceStart;
        return original.HasTime
            ? SafeUtc(original).ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture)
            : original.Date.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
    }

    private static CalDateTime? SafeEffectiveEnd(Period period)
    {
        try
        {
            return period.EffectiveEndTime;
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>Converts an iCalendar date/time to wall-clock time of the display zone.</summary>
    internal static DateTime ToWallClock(CalDateTime value, TimeZoneInfo tz)
    {
        if (!value.HasTime)
        {
            return value.Date.ToDateTime(TimeOnly.MinValue);
        }

        if (value.IsFloating)
        {
            // Floating time means "the same clock time everywhere".
            return DateTime.SpecifyKind(value.Value, DateTimeKind.Unspecified);
        }

        var utc = DateTime.SpecifyKind(value.AsUtc, DateTimeKind.Utc);
        return DateTime.SpecifyKind(TimeZoneInfo.ConvertTimeFromUtc(utc, tz), DateTimeKind.Unspecified);
    }

    private static DateTime SafeUtc(CalDateTime value)
    {
        try
        {
            return value.HasTime && !value.IsFloating ? value.AsUtc : value.Value;
        }
        catch (Exception)
        {
            return value.Value;
        }
    }

    private static CalDateTime ToUtcSafe(DateTime wallClock, TimeZoneInfo tz)
    {
        var unspecified = DateTime.SpecifyKind(wallClock, DateTimeKind.Unspecified);
        if (tz.IsInvalidTime(unspecified))
        {
            // Inside a DST gap: move forward out of it.
            unspecified = unspecified.AddHours(1);
        }

        var utc = TimeZoneInfo.ConvertTimeToUtc(unspecified, tz);
        return new CalDateTime(utc, "UTC", true);
    }

    private static CalendarEventInfo ToInfo(CalendarEvent evt, Guid sourceId, TimeZoneInfo tz)
    {
        string? color = null;
        var colorProp = evt.Properties.Get<string>("COLOR");
        if (CssColor.TryParse(colorProp, out var hex))
        {
            color = hex;
        }

        return new CalendarEventInfo
        {
            SourceId = sourceId,
            Uid = evt.Uid ?? string.Empty,
            Title = (evt.Summary ?? string.Empty).Trim(),
            Description = NullIfBlank(evt.Description),
            Location = NullIfBlank(evt.Location),
            Url = evt.Url,
            Status = ParseStatus(evt.Status),
            ColorHex = color,
            Categories = evt.Categories?.Where(c => !string.IsNullOrWhiteSpace(c)).Select(c => c.Trim()).ToArray() ?? [],
            Alarms = ReadAlarms(evt, tz),
        };
    }

    /// <summary>
    /// Reminders that should pop up: display and audio alarms. E-mail and procedure alarms are
    /// someone else's job, and <c>ACTION:NONE</c> (Apple) marks a switched-off default.
    /// </summary>
    private static EventAlarm[] ReadAlarms(CalendarEvent evt, TimeZoneInfo tz)
    {
        if (evt.Alarms.Count == 0)
        {
            return [];
        }

        var result = new List<EventAlarm>();
        foreach (var alarm in evt.Alarms)
        {
            try
            {
                var action = alarm.Action?.Trim().ToUpperInvariant();
                if (action is "EMAIL" or "PROCEDURE" or "NONE" || alarm.Trigger is not { } trigger)
                {
                    continue;
                }

                EventAlarm? mapped = null;
                if (trigger.Duration is { } duration)
                {
                    var offset = duration.ToTimeSpanUnspecified();
                    if (offset.Duration() <= MaxAlarmOffset)
                    {
                        mapped = new EventAlarm { Offset = offset, RelativeToEnd = trigger.Related == TriggerRelation.End };
                    }
                }
                else if (trigger.DateTime is { } at)
                {
                    mapped = new EventAlarm { AbsoluteLocal = ToWallClock(at, tz) };
                }

                if (mapped is not null && !result.Contains(mapped))
                {
                    result.Add(mapped);
                }
            }
            catch (Exception)
            {
                // A malformed alarm only loses that reminder.
            }

            if (result.Count >= MaxAlarmsPerEvent)
            {
                break;
            }
        }

        return [.. result];
    }

    private static EventStatus ParseStatus(string? status) => status?.Trim().ToUpperInvariant() switch
    {
        "CANCELLED" => EventStatus.Cancelled,
        "TENTATIVE" => EventStatus.Tentative,
        _ => EventStatus.Confirmed,
    };

    private static string? NullIfBlank(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private static string? ReadCalendarProperty(IcalCalendar calendar, string name)
    {
        try
        {
            return NullIfBlank(calendar.Properties.Get<string>(name));
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static TimeSpan ComputeLongestEvent(IcalCalendar calendar)
    {
        var longest = TimeSpan.FromDays(1);
        foreach (var evt in calendar.Events)
        {
            try
            {
                var span = evt.EffectiveDuration.ToTimeSpanUnspecified();
                if (span > longest)
                {
                    longest = span;
                }
            }
            catch (Exception)
            {
                // Ignore malformed durations; the evaluation step handles the event itself.
            }
        }

        return longest > MaxEventSpan ? MaxEventSpan : longest;
    }
}
