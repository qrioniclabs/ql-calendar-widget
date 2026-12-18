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

    /// <summary>
    /// Default time slot for a new appointment on <paramref name="date"/>: the next full hour
    /// today, 09:00 on other days; one hour long.
    /// </summary>
    public static (DateTime Start, DateTime End) DefaultSlot(DateOnly date, DateTime now)
    {
        var start = date == DateOnly.FromDateTime(now)
            ? now.Date.AddHours(now.Hour + 1)
            : date.ToDateTime(new TimeOnly(9, 0));
        return (start, start.AddHours(1));
    }

    /// <summary>
    /// Opens Google Calendar's "new event" form pre-filled with the given time (wall clock in
    /// <paramref name="timeZone"/>; sent as UTC so Google shows it correctly in any account time
    /// zone). <paramref name="accountId"/> picks the signed-in account when several are open.
    /// </summary>
    public static Uri BuildNewEventLink(DateTime start, DateTime end, TimeZoneInfo timeZone, string? accountId = null)
    {
        ArgumentNullException.ThrowIfNull(timeZone);
        var startUtc = ToUtc(start, timeZone);
        var endUtc = ToUtc(end > start ? end : start.AddHours(1), timeZone);
        return new Uri(string.Create(CultureInfo.InvariantCulture,
            $"https://calendar.google.com/calendar/render?action=TEMPLATE&dates={startUtc:yyyyMMdd'T'HHmmss'Z'}%2F{endUtc:yyyyMMdd'T'HHmmss'Z'}{AuthUserQuery(accountId, '&')}"));
    }

    /// <summary>
    /// The account to use for links that are not tied to one event: the first personal calendar
    /// id (an account address) among <paramref name="calendarIds"/>.
    /// </summary>
    public static string? PickAccount(IEnumerable<string?> calendarIds) =>
        calendarIds.FirstOrDefault(id => id is not null && !id.EndsWith(".calendar.google.com", StringComparison.OrdinalIgnoreCase));

    private static DateTime ToUtc(DateTime wallClock, TimeZoneInfo tz)
    {
        var unspecified = DateTime.SpecifyKind(wallClock, DateTimeKind.Unspecified);
        if (tz.IsInvalidTime(unspecified))
        {
            unspecified = unspecified.AddHours(1); // inside a DST gap
        }

        return TimeZoneInfo.ConvertTimeToUtc(unspecified, tz);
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
