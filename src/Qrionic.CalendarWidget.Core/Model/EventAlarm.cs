using System.Globalization;

namespace Qrionic.CalendarWidget.Core.Model;

/// <summary>
/// One reminder of an event (iCalendar <c>VALARM</c>), either relative to the start or end of
/// each occurrence, or at a fixed moment.
/// </summary>
public sealed record EventAlarm
{
    /// <summary>Offset from the start (or end); negative means before. Ignored when <see cref="AbsoluteLocal"/> is set.</summary>
    public TimeSpan Offset { get; init; }

    /// <summary>The offset counts from the end of the occurrence (<c>RELATED=END</c>).</summary>
    public bool RelativeToEnd { get; init; }

    /// <summary>Fixed reminder time (wall clock, display time zone), for <c>TRIGGER;VALUE=DATE-TIME</c>.</summary>
    public DateTime? AbsoluteLocal { get; init; }

    /// <summary>A reminder <paramref name="minutes"/> before the start.</summary>
    public static EventAlarm MinutesBefore(int minutes) => new() { Offset = TimeSpan.FromMinutes(-minutes) };

    /// <summary>When this alarm goes off for <paramref name="occurrence"/>.</summary>
    public DateTime FireTime(EventOccurrence occurrence)
    {
        ArgumentNullException.ThrowIfNull(occurrence);
        return AbsoluteLocal ?? (RelativeToEnd ? occurrence.End : occurrence.Start) + Offset;
    }

    /// <summary>Short stable description, part of a reminder's identity.</summary>
    public string Id => AbsoluteLocal is { } at
        ? "A" + at.ToString("yyyyMMddTHHmm", CultureInfo.InvariantCulture)
        : (RelativeToEnd ? "E" : "S") + ((long)Offset.TotalMinutes).ToString(CultureInfo.InvariantCulture);
}
