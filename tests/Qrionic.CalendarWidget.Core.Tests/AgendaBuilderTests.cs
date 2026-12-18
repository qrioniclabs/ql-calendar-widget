using Qrionic.CalendarWidget.Core.Agenda;
using static Qrionic.CalendarWidget.Core.Tests.TestSupport;

namespace Qrionic.CalendarWidget.Core.Tests;

public class AgendaBuilderTests
{
    private static readonly AgendaOptions Options = new() { DaysAhead = 14 };

    private static IReadOnlyList<AgendaDay> BuildSample(AgendaOptions? options = null) =>
        AgendaBuilder.Build(SampleWindow(), Now, options ?? Options);

    private static AgendaDay Day(IReadOnlyList<AgendaDay> days, int dayOfMonth) =>
        Assert.Single(days, d => d.Date == new DateOnly(2026, 12, dayOfMonth));

    [Fact]
    public void Days_are_sorted_start_today_and_skip_empty_days()
    {
        var days = BuildSample();

        Assert.True(days[0].IsToday);
        Assert.Equal(new DateOnly(2026, 12, 18), days[0].Date);
        Assert.Equal(days.OrderBy(d => d.Date).Select(d => d.Date), days.Select(d => d.Date));
        Assert.All(days, d => Assert.False(d.IsEmpty));
        Assert.DoesNotContain(days, d => d.Date == new DateOnly(2026, 12, 21)); // only the EXDATE'd standup
    }

    [Fact]
    public void Window_covers_exactly_days_ahead()
    {
        var (from, to) = AgendaBuilder.GetWindow(Now, Options);

        Assert.Equal(new DateTime(2026, 12, 18), from);
        Assert.Equal(new DateTime(2027, 1, 1), to);
        Assert.All(BuildSample(), d => Assert.True(d.Date < new DateOnly(2027, 1, 1)));
    }

    [Fact]
    public void Multi_day_all_day_event_appears_on_each_day_with_index()
    {
        var days = BuildSample();

        var parts = Enumerable.Range(23, 4)
            .Select(d => Assert.Single(Day(days, d).AllDay, e => e.Occurrence.Event.Uid == "vacation@test"))
            .ToList();

        Assert.Equal([1, 2, 3, 4], parts.Select(p => p.DayIndex));
        Assert.All(parts, p => Assert.Equal(4, p.DayCount));
        Assert.Equal([EntryPart.First, EntryPart.Middle, EntryPart.Middle, EntryPart.Last], parts.Select(p => p.Part));
        Assert.DoesNotContain(days.Where(d => d.Date > new DateOnly(2026, 12, 26)).SelectMany(d => d.AllDay),
            e => e.Occurrence.Event.Uid == "vacation@test");
    }

    [Fact]
    public void Event_started_before_window_continues_with_correct_day_index()
    {
        var entry = Assert.Single(Day(BuildSample(), 18).AllDay, e => e.Occurrence.Event.Uid == "project@test");

        Assert.Equal(9, entry.DayIndex);
        Assert.Equal(10, entry.DayCount);
        Assert.Equal(EntryPart.Middle, entry.Part);
    }

    [Fact]
    public void Overnight_timed_event_is_split_into_first_and_last_part()
    {
        var days = BuildSample();

        var first = Assert.Single(Day(days, 19).Timed, e => e.Occurrence.Event.Uid == "nightshift@test");
        var last = Assert.Single(Day(days, 20).Timed, e => e.Occurrence.Event.Uid == "nightshift@test");

        Assert.Equal(EntryPart.First, first.Part);
        Assert.Equal(EntryPart.Last, last.Part);
        Assert.Equal(2, last.DayCount);
    }

    [Fact]
    public void Three_day_timed_event_shows_middle_day_as_all_day()
    {
        var occ = Occ("Conference", new DateTime(2026, 12, 19, 18, 0, 0), new DateTime(2026, 12, 21, 12, 0, 0));

        var days = AgendaBuilder.Build([occ], Now, Options);

        Assert.Single(Day(days, 19).Timed);
        var middle = Assert.Single(Day(days, 20).AllDay);
        Assert.True(middle.ShowsAsAllDay);
        Assert.Single(Day(days, 21).Timed);
    }

    [Fact]
    public void Event_ending_at_midnight_does_not_spill_into_next_day()
    {
        var days = BuildSample();

        Assert.Contains(Day(days, 29).Timed, e => e.Occurrence.Event.Uid == "midnight@test");
        Assert.DoesNotContain(Day(days, 30).Timed, e => e.Occurrence.Event.Uid == "midnight@test");
        Assert.Equal(EntryPart.SingleDay, Day(days, 29).Timed.Single(e => e.Occurrence.Event.Uid == "midnight@test").Part);
    }

    [Fact]
    public void Past_and_ongoing_flags_and_progress_are_computed()
    {
        var today = Day(BuildSample(), 18);

        var breakfast = today.Timed.Single(e => e.Occurrence.Event.Uid == "breakfast@test");
        var workshop = today.Timed.Single(e => e.Occurrence.Event.Uid == "workshop@test");
        var call = today.Timed.Single(e => e.Occurrence.Event.Uid == "utc-call@test");

        Assert.True(breakfast.IsPast);
        Assert.False(breakfast.IsOngoing);
        Assert.True(workshop.IsOngoing);
        Assert.Equal(42d / 120d, workshop.Progress, 3);
        Assert.False(call.IsPast);
        Assert.False(call.IsOngoing);
    }

    [Fact]
    public void Past_events_can_be_hidden()
    {
        var today = Day(BuildSample(Options with { IncludePastEventsToday = false }), 18);

        Assert.DoesNotContain(today.Timed, e => e.IsPast);
        Assert.Contains(today.Timed, e => e.Occurrence.Event.Uid == "workshop@test");
    }

    [Fact]
    public void Timed_entries_are_sorted_and_now_marker_is_placed()
    {
        var today = Day(BuildSample(), 18);

        Assert.Equal(["breakfast@test", "standup@test", "workshop@test", "utc-call@test"],
            today.Timed.Select(e => e.Occurrence.Event.Uid));
        Assert.Equal(3, today.NowMarkerIndex); // after the running workshop, before the call
        Assert.All(BuildSample().Where(d => !d.IsToday), d => Assert.Null(d.NowMarkerIndex));
    }

    [Fact]
    public void All_day_entries_are_ordered_by_span_then_title()
    {
        var christmasEve = Day(BuildSample(), 24);

        Assert.Equal(["vacation@test", "xmas-eve@test"], christmasEve.AllDay.Select(e => e.Occurrence.Event.Uid));
    }

    [Fact]
    public void Zero_length_event_is_kept()
    {
        var reminder = Occ("Reminder", new DateTime(2026, 12, 20, 9, 0, 0), new DateTime(2026, 12, 20, 9, 0, 0));

        var days = AgendaBuilder.Build([reminder], Now, Options);

        Assert.Single(Day(days, 20).Timed);
    }

    [Fact]
    public void No_occurrences_yields_no_days()
    {
        Assert.Empty(AgendaBuilder.Build([], Now, Options));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1000, 365)]
    public void Days_ahead_is_clamped(int requested, int expectedDays)
    {
        var (from, to) = AgendaBuilder.GetWindow(Now, new AgendaOptions { DaysAhead = requested });

        Assert.Equal(expectedDays, (to - from).Days);
    }
}
