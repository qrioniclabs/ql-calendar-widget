namespace Qrionic.CalendarWidget.Core.Model;

/// <summary>
/// One concrete occurrence of an event, already converted to wall-clock time of the display
/// time zone. Times use <see cref="DateTimeKind.Unspecified"/> on purpose: they represent what
/// the user sees on the clock, which makes day grouping trivial and DST-safe.
/// </summary>
public sealed record EventOccurrence
{
    public required CalendarEventInfo Event { get; init; }

    /// <summary>All-day events have date semantics only; Start/End are midnights.</summary>
    public required bool IsAllDay { get; init; }

    /// <summary>Inclusive start (wall clock, display time zone).</summary>
    public required DateTime Start { get; init; }

    /// <summary>Exclusive end (wall clock, display time zone). Never earlier than <see cref="Start"/>.</summary>
    public required DateTime End { get; init; }

    /// <summary>
    /// For instances of recurring events: the original start of this instance (its
    /// RECURRENCE-ID), as UTC <c>yyyyMMddTHHmmssZ</c> or, for all-day events, <c>yyyyMMdd</c>.
    /// <see langword="null"/> for single events. Used to build links to the provider's web UI.
    /// </summary>
    public string? RecurrenceInstance { get; init; }

    /// <summary>Stable identity of this occurrence, e.g. for UI diffing.</summary>
    public string Key => $"{Event.SourceId:N}|{Event.Uid}|{Start:yyyyMMddTHHmm}";
}
