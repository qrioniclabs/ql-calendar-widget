using System.Globalization;
using System.Text;
using Qrionic.CalendarWidget.Core.Model;

namespace Qrionic.CalendarWidget.Core.Links;

/// <summary>
/// Builds links into the Google Calendar web UI for events that came from a Google iCal feed.
/// The calendar id is read from the feed address; the secret token in that address is never part
/// of the result.
/// </summary>
public static class GoogleCalendarLinks
{
    private const string GoogleUidSuffix = "@google.com";

    /// <summary>
    /// Extracts the calendar id (e.g. <c>someone@gmail.com</c> or
    /// <c>abc…@group.calendar.google.com</c>) from a Google iCal address such as
    /// <c>https://calendar.google.com/calendar/ical/{id}/private-…/basic.ics</c>.
    /// </summary>
    public static string? TryGetCalendarId(Uri? icsAddress)
    {
        if (icsAddress is null || !icsAddress.IsAbsoluteUri
            || !icsAddress.Host.Equals("calendar.google.com", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var segments = icsAddress.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var index = Array.FindIndex(segments, s => s.Equals("ical", StringComparison.OrdinalIgnoreCase));
        if (index < 0 || index + 1 >= segments.Length)
        {
            return null;
        }

        var id = Uri.UnescapeDataString(segments[index + 1]).Trim();
        return id.Length is > 0 and <= 320 && id.Contains('@', StringComparison.Ordinal) && !id.Any(char.IsWhiteSpace)
            ? id
            : null;
    }

    /// <summary>
    /// Link that opens the event in Google Calendar. Events whose UID was not issued by Google
    /// (e.g. invitations imported from other systems) have a different id inside Google, so for
    /// them the day view of the event is returned instead.
    /// </summary>
    public static Uri BuildEventLink(string calendarId, EventOccurrence occurrence)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(calendarId);
        ArgumentNullException.ThrowIfNull(occurrence);

        var uid = occurrence.Event.Uid;
        if (!uid.EndsWith(GoogleUidSuffix, StringComparison.OrdinalIgnoreCase) || uid.Length == GoogleUidSuffix.Length)
        {
            return BuildDayLink(DateOnly.FromDateTime(occurrence.Start), calendarId);
        }

        var eventId = uid[..^GoogleUidSuffix.Length];
        if (occurrence.RecurrenceInstance is { } instance)
        {
            eventId += "_" + instance;
        }

        // "eid" is the web-safe base64 of "<event id> <calendar id>" without padding.
        var eid = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{eventId} {calendarId}"))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');
        return new Uri($"https://calendar.google.com/calendar/event?eid={eid}{AuthUserQuery(calendarId, '&')}");
    }

    /// <summary>Link to the day view of Google Calendar.</summary>
    public static Uri BuildDayLink(DateOnly date, string? calendarId = null) =>
        new(string.Create(CultureInfo.InvariantCulture,
            $"https://calendar.google.com/calendar/r/day/{date.Year}/{date.Month}/{date.Day}{AuthUserQuery(calendarId, '?')}"));

    /// <summary>
    /// For personal calendars the id is the account's address: passing it as <c>authuser</c>
    /// opens the right account when several Google accounts are signed in. Shared/group
    /// calendars don't reveal the account, so nothing is added for them.
    /// </summary>
    private static string AuthUserQuery(string? calendarId, char separator) =>
        calendarId is null || calendarId.EndsWith(".calendar.google.com", StringComparison.OrdinalIgnoreCase)
            ? string.Empty
            : $"{separator}authuser={Uri.EscapeDataString(calendarId)}";
}
