using Qrionic.CalendarWidget.Core.Model;

namespace Qrionic.CalendarWidget.Core.Agenda;

/// <summary>How an occurrence relates to the day it is shown on.</summary>
public enum EntryPart
{
    /// <summary>Starts and ends on this day (or is a one-day all-day event).</summary>
    SingleDay,

    /// <summary>First day of a multi-day occurrence.</summary>
    First,

    /// <summary>A full day in the middle of a multi-day occurrence.</summary>
    Middle,

    /// <summary>Last day of a multi-day occurrence.</summary>
    Last,
}

/// <summary>An occurrence as placed on one agenda day.</summary>
public sealed record AgendaEntry
{
    public required EventOccurrence Occurrence { get; init; }

    public required EntryPart Part { get; init; }

    /// <summary>1-based index of this day within the occurrence (for "Day 2/3").</summary>
    public required int DayIndex { get; init; }

    /// <summary>Number of days the occurrence touches.</summary>
    public required int DayCount { get; init; }

    public required bool IsPast { get; init; }

    public required bool IsOngoing { get; init; }

    /// <summary>0..1 progress of a running timed occurrence, otherwise 0.</summary>
    public required double Progress { get; init; }

    /// <summary>True if the entry belongs to the all-day section of its day.</summary>
    public bool ShowsAsAllDay => Occurrence.IsAllDay || Part == EntryPart.Middle;
}

/// <summary>One day of the agenda.</summary>
public sealed record AgendaDay
{
    public required DateOnly Date { get; init; }

    public required bool IsToday { get; init; }

    public required IReadOnlyList<AgendaEntry> AllDay { get; init; }

    public required IReadOnlyList<AgendaEntry> Timed { get; init; }

    /// <summary>
    /// Index in <see cref="Timed"/> before which the "now" marker belongs, or <c>null</c>
    /// if no marker is shown on this day.
    /// </summary>
    public int? NowMarkerIndex { get; init; }

    public bool IsEmpty => AllDay.Count == 0 && Timed.Count == 0;
}

/// <summary>Options controlling which entries the agenda contains.</summary>
public sealed record AgendaOptions
{
    /// <summary>Number of days including today (1..365).</summary>
    public int DaysAhead { get; init; } = 14;

    /// <summary>Keep already finished events of today (rendered dimmed).</summary>
    public bool IncludePastEventsToday { get; init; } = true;
}
