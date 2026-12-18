using Qrionic.CalendarWidget.Core.Ics;
using Qrionic.CalendarWidget.Core.Model;
using static Qrionic.CalendarWidget.Core.Tests.TestSupport;

namespace Qrionic.CalendarWidget.Core.Tests;

public class IcsCalendarTests
{
    [Fact]
    public void Parse_reads_calendar_name_and_event_count()
    {
        var calendar = LoadSample();

        Assert.Equal("Testkalender", calendar.CalendarName);
        Assert.True(calendar.EventCount >= 10);
        Assert.Equal(SourceId, calendar.SourceId);
    }

    [Theory]
    [InlineData("<!DOCTYPE html><html><body>Sign in</body></html>")]
    [InlineData("")]
    [InlineData("hello world")]
    public void Parse_rejects_non_icalendar_content(string content)
    {
        Assert.Throws<IcsParseException>(() => IcsCalendar.Parse(content, SourceId));
    }

    [Fact]
    public void LooksLikeICalendar_accepts_bom_and_whitespace()
    {
        Assert.True(IcsCalendar.LooksLikeICalendar("\uFEFF  \r\nBEGIN:VCALENDAR\r\nEND:VCALENDAR"));
    }

    [Fact]
    public void Recurring_event_is_expanded_and_exdate_is_honoured()
    {
        var standups = SampleWindow().Where(o => o.Event.Uid == "standup@test").ToList();

        var days = standups.Select(o => o.Start.Day).ToArray();
        Assert.Equal([18, 22, 23, 24, 25, 28, 29, 30, 31], days);
        Assert.DoesNotContain(standups, o => o.Start.Day == 21); // EXDATE
    }

    [Fact]
    public void Override_replaces_the_original_instance()
    {
        var onTuesday = SampleWindow().Where(o => o.Event.Uid == "standup@test" && o.Start.Day == 22).ToList();

        var single = Assert.Single(onTuesday);
        Assert.Equal(new DateTime(2026, 12, 22, 10, 30, 0), single.Start);
        Assert.Equal("Standup (moved)", single.Event.Title);
    }

    [Fact]
    public void Cancelled_events_are_excluded()
    {
        Assert.DoesNotContain(SampleWindow(), o => o.Event.Uid == "cancelled@test");
    }

    [Fact]
    public void Utc_times_are_converted_to_the_display_zone()
    {
        var call = Assert.Single(SampleWindow(), o => o.Event.Uid == "utc-call@test");

        Assert.Equal(new DateTime(2026, 12, 18, 16, 0, 0), call.Start);
        Assert.Equal(new DateTime(2026, 12, 18, 17, 0, 0), call.End);
        Assert.False(call.IsAllDay);
    }

    [Fact]
    public void Utc_times_follow_another_display_zone()
    {
        var newYork = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
        var occurrences = LoadSample().GetOccurrences(Now.Date, Now.Date.AddDays(1), newYork);

        var call = Assert.Single(occurrences, o => o.Event.Uid == "utc-call@test");
        Assert.Equal(new DateTime(2026, 12, 18, 10, 0, 0), call.Start);
    }

    [Fact]
    public void All_day_events_keep_date_semantics()
    {
        var vacation = Assert.Single(SampleWindow(), o => o.Event.Uid == "vacation@test");

        Assert.True(vacation.IsAllDay);
        Assert.Equal(new DateTime(2026, 12, 23), vacation.Start);
        Assert.Equal(new DateTime(2026, 12, 27), vacation.End);
    }

    [Fact]
    public void Events_that_started_before_the_window_are_included()
    {
        var project = Assert.Single(SampleWindow(), o => o.Event.Uid == "project@test");

        Assert.Equal(new DateTime(2026, 12, 10), project.Start);
    }

    [Fact]
    public void Events_after_the_window_are_excluded()
    {
        Assert.DoesNotContain(SampleWindow(), o => o.Event.Uid == "newyear@test");
    }

    [Fact]
    public void Floating_times_stay_wall_clock_times()
    {
        var lunch = Assert.Single(SampleWindow(), o => o.Event.Uid == "floating@test");

        Assert.Equal(new DateTime(2026, 12, 28, 12, 0, 0), lunch.Start);
    }

    [Fact]
    public void Event_details_colour_status_and_categories_are_mapped()
    {
        var workshop = Assert.Single(SampleWindow(), o => o.Event.Uid == "workshop@test").Event;

        Assert.Equal("#FF6347", workshop.ColorHex);
        Assert.Equal(EventStatus.Tentative, workshop.Status);
        Assert.Equal("Room 4.01, Main building", workshop.Location);
        Assert.Contains("Bring laptop.", workshop.Description, StringComparison.Ordinal);
        Assert.Equal(new Uri("https://example.com/workshop"), workshop.Url);
        Assert.Equal(["Work", "Training"], workshop.Categories);
        Assert.Equal(SourceId, workshop.SourceId);
    }

    [Fact]
    public void Weekly_event_keeps_wall_clock_time_across_dst_change()
    {
        var occurrences = LoadSample()
            .GetOccurrences(new DateTime(2027, 3, 1), new DateTime(2027, 4, 15), Berlin)
            .Where(o => o.Event.Uid == "weekly-dst@test")
            .ToList();

        Assert.Equal(6, occurrences.Count);
        Assert.All(occurrences, o => Assert.Equal(9, o.Start.Hour));
        Assert.Contains(occurrences, o => o.Start == new DateTime(2027, 4, 5, 9, 0, 0)); // after DST switch on 28 Mar
    }

    [Fact]
    public void Results_are_sorted_by_start()
    {
        var occurrences = SampleWindow();

        Assert.Equal(occurrences.OrderBy(o => o.Start).Select(o => o.Key), occurrences.Select(o => o.Key));
    }

    [Fact]
    public void Empty_window_returns_nothing()
    {
        Assert.Empty(LoadSample().GetOccurrences(Now, Now, Berlin));
    }

    [Fact]
    public void Broken_recurrence_rule_does_not_break_other_events()
    {
        var ics = ReadTestFile("sample.ics").Replace(
            "RRULE:FREQ=WEEKLY;COUNT=6",
            "RRULE:FREQ=WEEKLY;COUNT=6;BYDAY=XX",
            StringComparison.Ordinal);

        IcsCalendar calendar;
        try
        {
            calendar = IcsCalendar.Parse(ics, SourceId);
        }
        catch (IcsParseException)
        {
            // Rejecting the whole document is acceptable as long as it is a controlled error.
            return;
        }

        var occurrences = calendar.GetOccurrences(Now.Date, Now.Date.AddDays(14), Berlin);
        Assert.Contains(occurrences, o => o.Event.Uid == "workshop@test");
    }

    [Fact]
    public void Max_occurrences_guard_limits_output()
    {
        var occurrences = LoadSample().GetOccurrences(Now.Date, Now.Date.AddDays(14), Berlin, maxOccurrences: 3);

        Assert.True(occurrences.Count <= 3);
    }
}
