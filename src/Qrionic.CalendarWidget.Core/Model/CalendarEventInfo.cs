namespace Qrionic.CalendarWidget.Core.Model;

/// <summary>Participation / confirmation status of an event as reported by the source.</summary>
public enum EventStatus
{
    Confirmed,
    Tentative,
    Cancelled,
}

/// <summary>
/// Source-independent description of a calendar event (the "master" data shared by all
/// occurrences of a recurring event). Provider specifics (ICS, Google API, CalDAV …) are mapped
/// onto this record so that the agenda and the UI never depend on a concrete provider.
/// </summary>
public sealed record CalendarEventInfo
{
    /// <summary>Id of the <see cref="Settings.CalendarSourceSettings"/> this event came from.</summary>
    public required Guid SourceId { get; init; }

    /// <summary>Provider UID (stable across syncs).</summary>
    public required string Uid { get; init; }

    /// <summary>Event title. Empty if the source has none; the UI shows a localized placeholder.</summary>
    public required string Title { get; init; }

    public string? Description { get; init; }

    public string? Location { get; init; }

    public Uri? Url { get; init; }

    public EventStatus Status { get; init; } = EventStatus.Confirmed;

    /// <summary>
    /// Per-event colour as <c>#RRGGBB</c> if the provider delivers one (RFC 7986 <c>COLOR</c>,
    /// later Google API <c>colorId</c>). <c>null</c> means "use the calendar colour".
    /// </summary>
    public string? ColorHex { get; init; }

    public IReadOnlyList<string> Categories { get; init; } = [];

    /// <summary>Reminders set in the calendar for this event (display and sound alarms only).</summary>
    public IReadOnlyList<EventAlarm> Alarms { get; init; } = [];
}
