using System.Text;
using Qrionic.CalendarWidget.Core.Ics;
using Qrionic.CalendarWidget.Core.Links;
using static Qrionic.CalendarWidget.Core.Tests.TestSupport;

namespace Qrionic.CalendarWidget.Core.Tests;

public class GoogleCalendarLinksTests
{
    private const string Ics = """
        BEGIN:VCALENDAR
        VERSION:2.0
        PRODID:-//Google Inc//Google Calendar 70.9054//EN
        BEGIN:VEVENT
        UID:single123@google.com
        DTSTART:20261218T090000Z
        DTEND:20261218T100000Z
        SUMMARY:Single
        END:VEVENT
        BEGIN:VEVENT
        UID:weekly456@google.com
        DTSTART;TZID=Europe/Berlin:20261214T183000
        DTEND;TZID=Europe/Berlin:20261214T193000
        RRULE:FREQ=WEEKLY
        SUMMARY:Weekly
        END:VEVENT
        BEGIN:VEVENT
        UID:weekly456@google.com
        RECURRENCE-ID;TZID=Europe/Berlin:20261221T183000
        DTSTART;TZID=Europe/Berlin:20261221T200000
        DTEND;TZID=Europe/Berlin:20261221T210000
        SUMMARY:Weekly (moved)
        END:VEVENT
        BEGIN:VEVENT
        UID:birthday789@google.com
        DTSTART;VALUE=DATE:20151219
        DTEND;VALUE=DATE:20151220
        RRULE:FREQ=YEARLY
        SUMMARY:Birthday
        END:VEVENT
        BEGIN:VEVENT
        UID:040000008200E00074C5B7101A82E008@outlook
        DTSTART:20261222T120000Z
        DTEND:20261222T130000Z
        SUMMARY:Imported invitation
        END:VEVENT
        END:VCALENDAR
        """;

    private static readonly Uri Address =
        new("https://calendar.google.com/calendar/ical/someone%40gmail.com/private-0123456789abcdef/basic.ics");

    [Fact]
    public void Calendar_id_is_read_from_address_without_the_secret()
    {
        Assert.Equal("someone@gmail.com", GoogleCalendarLinks.TryGetCalendarId(Address));
        Assert.Equal(
            "abc123@group.calendar.google.com",
            GoogleCalendarLinks.TryGetCalendarId(new Uri("https://calendar.google.com/calendar/ical/abc123%40group.calendar.google.com/private-x/basic.ics")));
    }

    [Theory]
    [InlineData("https://example.com/calendar/ical/someone%40gmail.com/private-x/basic.ics")]
    [InlineData("https://calendar.google.com/calendar/embed?src=someone%40gmail.com")]
    [InlineData("https://calendar.google.com/calendar/ical/")]
    [InlineData("https://calendar.google.com/calendar/ical/not-an-id/basic.ics")]
    public void Calendar_id_is_null_for_other_addresses(string address) =>
        Assert.Null(GoogleCalendarLinks.TryGetCalendarId(new Uri(address)));

    [Fact]
    public void Single_event_link_encodes_event_and_calendar_id()
    {
        var occ = Occurrences().Single(o => o.Event.Title == "Single");

        var link = GoogleCalendarLinks.BuildEventLink("someone@gmail.com", occ);

        Assert.Equal("calendar.google.com", link.Host);
        Assert.Equal("single123 someone@gmail.com", DecodeEid(link));
        Assert.Contains("authuser=someone%40gmail.com", link.Query, StringComparison.Ordinal);
        Assert.DoesNotContain("private", link.AbsoluteUri, StringComparison.Ordinal);
    }

    [Fact]
    public void Recurring_instances_carry_their_original_start_in_utc()
    {
        var weekly = Occurrences().Where(o => o.Event.Uid == "weekly456@google.com").ToList();

        var regular = weekly.Single(o => o.Start == new DateTime(2026, 12, 28, 18, 30, 0));
        var moved = weekly.Single(o => o.Event.Title == "Weekly (moved)");

        Assert.Equal("weekly456_20261228T173000Z someone@gmail.com", DecodeEid(GoogleCalendarLinks.BuildEventLink("someone@gmail.com", regular)));
        // A moved instance keeps the id of the slot it replaced (RECURRENCE-ID), not its new start.
        Assert.Equal("20261221T173000Z", moved.RecurrenceInstance);
    }

    [Fact]
    public void All_day_recurring_instance_uses_date_only()
    {
        var birthday = Occurrences().Single(o => o.Event.Title == "Birthday");

        Assert.Equal("20261219", birthday.RecurrenceInstance);
        Assert.Equal("birthday789_20261219 someone@gmail.com", DecodeEid(GoogleCalendarLinks.BuildEventLink("someone@gmail.com", birthday)));
    }

    [Fact]
    public void Single_events_have_no_recurrence_instance() =>
        Assert.Null(Occurrences().Single(o => o.Event.Title == "Single").RecurrenceInstance);

    [Fact]
    public void Foreign_uid_falls_back_to_the_day_view()
    {
        var imported = Occurrences().Single(o => o.Event.Title == "Imported invitation");

        var link = GoogleCalendarLinks.BuildEventLink("someone@gmail.com", imported);

        Assert.Equal("/calendar/r/day/2026/12/22", link.AbsolutePath);
    }

    [Fact]
    public void Group_calendars_get_no_authuser() =>
        Assert.Equal(
            "https://calendar.google.com/calendar/r/day/2026/12/18",
            GoogleCalendarLinks.BuildDayLink(new DateOnly(2026, 12, 18), "abc@group.calendar.google.com").AbsoluteUri);

    [Fact]
    public void Default_slot_is_next_full_hour_today_and_nine_otherwise()
    {
        var today = GoogleCalendarLinks.DefaultSlot(DateOnly.FromDateTime(Now), Now); // Now = 13:42
        var later = GoogleCalendarLinks.DefaultSlot(new DateOnly(2026, 12, 21), Now);

        Assert.Equal((new DateTime(2026, 12, 18, 14, 0, 0), new DateTime(2026, 12, 18, 15, 0, 0)), today);
        Assert.Equal((new DateTime(2026, 12, 21, 9, 0, 0), new DateTime(2026, 12, 21, 10, 0, 0)), later);
    }

    [Fact]
    public void New_event_link_uses_utc_and_account()
    {
        var link = GoogleCalendarLinks.BuildNewEventLink(new DateTime(2026, 12, 21, 9, 0, 0), new DateTime(2026, 12, 21, 10, 0, 0), Berlin, "someone@gmail.com");

        Assert.Equal(
            "https://calendar.google.com/calendar/render?action=TEMPLATE&dates=20261221T080000Z%2F20261221T090000Z&authuser=someone%40gmail.com",
            link.OriginalString);
    }

    [Fact]
    public void Account_is_the_first_personal_calendar() =>
        Assert.Equal("me@example.org", GoogleCalendarLinks.PickAccount([null, "x@group.calendar.google.com", "me@example.org", "other@gmail.com"]));

    private static List<Model.EventOccurrence> Occurrences() =>
        IcsCalendar.Parse(Ics, SourceId).GetOccurrences(Now.Date, Now.Date.AddDays(14), Berlin).ToList();

    private static string DecodeEid(Uri link)
    {
        var eid = link.Query.TrimStart('?').Split('&').Single(p => p.StartsWith("eid=", StringComparison.Ordinal))[4..];
        var base64 = eid.Replace('-', '+').Replace('_', '/');
        base64 = base64.PadRight(base64.Length + ((4 - (base64.Length % 4)) % 4), '=');
        return Encoding.UTF8.GetString(Convert.FromBase64String(base64));
    }
}
