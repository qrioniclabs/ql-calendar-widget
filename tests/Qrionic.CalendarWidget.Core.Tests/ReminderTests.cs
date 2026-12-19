using Qrionic.CalendarWidget.Core.Ics;
using Qrionic.CalendarWidget.Core.Model;
using Qrionic.CalendarWidget.Core.Reminders;
using Qrionic.CalendarWidget.Core.Settings;
using static Qrionic.CalendarWidget.Core.Tests.TestSupport;

namespace Qrionic.CalendarWidget.Core.Tests;

public class ReminderTests
{
    private const string AlarmIcs = """
        BEGIN:VCALENDAR
        VERSION:2.0
        PRODID:-//test//EN
        BEGIN:VEVENT
        UID:alarms@test
        DTSTAMP:20261201T000000Z
        DTSTART:20261218T140000Z
        DTEND:20261218T150000Z
        SUMMARY:With alarms
        BEGIN:VALARM
        ACTION:DISPLAY
        DESCRIPTION:This is an event reminder
        TRIGGER:-P0DT0H30M0S
        END:VALARM
        BEGIN:VALARM
        ACTION:EMAIL
        SUMMARY:Mail
        DESCRIPTION:Mail
        ATTENDEE:mailto:someone@example.com
        TRIGGER:-PT1H
        END:VALARM
        BEGIN:VALARM
        ACTION:AUDIO
        TRIGGER;RELATED=END:-PT5M
        END:VALARM
        BEGIN:VALARM
        ACTION:DISPLAY
        DESCRIPTION:Fixed
        TRIGGER;VALUE=DATE-TIME:20261218T120000Z
        END:VALARM
        BEGIN:VALARM
        ACTION:NONE
        TRIGGER:-PT2H
        END:VALARM
        END:VEVENT
        BEGIN:VEVENT
        UID:plain@test
        DTSTAMP:20261201T000000Z
        DTSTART:20261218T170000Z
        DTEND:20261218T180000Z
        SUMMARY:Without alarms
        END:VEVENT
        END:VCALENDAR
        """;

    private static IReadOnlyList<EventOccurrence> AlarmOccurrences() =>
        IcsCalendar.Parse(AlarmIcs, SourceId).GetOccurrences(Now.Date, Now.Date.AddDays(1), Berlin);

    private sealed class FakeState : IReminderStateLookup
    {
        public Dictionary<string, ReminderEntry> Entries { get; } = [];

        public bool TryGet(string key, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out ReminderEntry? entry) =>
            Entries.TryGetValue(key, out entry);
    }

    [Fact]
    public void Display_and_audio_alarms_are_read_email_and_none_are_skipped()
    {
        var withAlarms = AlarmOccurrences().Single(o => o.Event.Uid == "alarms@test");

        var fireTimes = withAlarms.Event.Alarms.Select(a => a.FireTime(withAlarms)).Order().ToArray();
        Assert.Equal(
            [new DateTime(2026, 12, 18, 13, 0, 0), new DateTime(2026, 12, 18, 14, 30, 0), new DateTime(2026, 12, 18, 15, 55, 0)],
            fireTimes);
    }

    [Fact]
    public void Plan_uses_default_only_for_timed_events_without_own_alarms()
    {
        var allDay = Occ("Holiday", Now.Date, Now.Date.AddDays(1), allDay: true);
        var plan = ReminderPlanner.Plan([.. AlarmOccurrences(), allDay], defaultMinutes: 15);

        Assert.Equal(3, plan.Count(c => c.Occurrence.Event.Uid == "alarms@test"));
        var fallback = Assert.Single(plan, c => c.Occurrence.Event.Uid == "plain@test");
        Assert.Equal(new DateTime(2026, 12, 18, 17, 45, 0), fallback.FireAt);
        Assert.DoesNotContain(plan, c => c.Occurrence.IsAllDay);
    }

    [Fact]
    public void Plan_without_default_skips_events_without_alarms()
    {
        var plan = ReminderPlanner.Plan(AlarmOccurrences(), defaultMinutes: 0);

        Assert.DoesNotContain(plan, c => c.Occurrence.Event.Uid == "plain@test");
    }

    [Fact]
    public void Due_shows_a_reminder_from_its_time_until_the_event_is_over()
    {
        var occurrence = Occ("Meeting", Now.Date.AddHours(15), Now.Date.AddHours(16));
        var plan = ReminderPlanner.Plan([occurrence], 15);
        var state = new FakeState();

        Assert.Empty(ReminderPlanner.Due(plan, state, Now.Date.AddHours(14).AddMinutes(44)));
        Assert.Single(ReminderPlanner.Due(plan, state, Now.Date.AddHours(14).AddMinutes(45)));
        Assert.Single(ReminderPlanner.Due(plan, state, Now.Date.AddHours(15).AddMinutes(30))); // missed while asleep
        Assert.Empty(ReminderPlanner.Due(plan, state, Now.Date.AddHours(16)));
    }

    [Fact]
    public void Due_ignores_reminders_older_than_a_day()
    {
        var conference = Occ("Conference", Now.Date.AddDays(-2), Now.Date.AddDays(2));
        var plan = ReminderPlanner.Plan([conference], 15);

        Assert.Empty(ReminderPlanner.Due(plan, new FakeState(), Now));
    }

    [Fact]
    public void Done_reminders_stay_away_and_snoozed_ones_return()
    {
        var occurrence = Occ("Meeting", Now.Date.AddHours(15), Now.Date.AddHours(16));
        var candidate = Assert.Single(ReminderPlanner.Plan([occurrence], 15));
        var state = new FakeState();
        var at = Now.Date.AddHours(14).AddMinutes(50);

        state.Entries[candidate.Key] = new ReminderEntry { Status = ReminderStatus.Done };
        Assert.Empty(ReminderPlanner.Due([candidate], state, at));

        state.Entries[candidate.Key] = new ReminderEntry { Status = ReminderStatus.Snoozed, SnoozedUntil = at.AddMinutes(10) };
        Assert.Empty(ReminderPlanner.Due([candidate], state, at.AddMinutes(9)));
        Assert.Single(ReminderPlanner.Due([candidate], state, at.AddMinutes(10)));
    }

    [Fact]
    public void Key_is_an_anonymous_hash_that_changes_when_the_event_moves()
    {
        var alarm = EventAlarm.MinutesBefore(15);
        var original = Occ("Secret title", Now.Date.AddHours(15), Now.Date.AddHours(16));
        var moved = original with { Start = Now.Date.AddHours(16), End = Now.Date.AddHours(17) };

        var key = ReminderPlanner.KeyFor(original, alarm);

        Assert.Matches("^[0-9a-f]{32}$", key);
        Assert.Equal(key, ReminderPlanner.KeyFor(original, alarm));
        Assert.NotEqual(key, ReminderPlanner.KeyFor(moved, alarm));
        Assert.NotEqual(key, ReminderPlanner.KeyFor(original, EventAlarm.MinutesBefore(10)));
    }

    [Fact]
    public void Store_round_trips_and_prunes_expired_entries()
    {
        var dir = Path.Combine(Path.GetTempPath(), "ql-reminders-" + Guid.NewGuid().ToString("N"));
        try
        {
            var keep = new string('a', 32);
            var snoozed = new string('b', 32);
            var old = new string('c', 32);

            var store = new ReminderStateStore(dir);
            store.Load(Now);
            store.MarkDone(keep, Now.AddDays(1));
            store.Snooze(snoozed, Now.AddMinutes(10), Now.AddDays(1));
            store.MarkDone(old, Now.AddMinutes(1));
            store.Save();

            var json = File.ReadAllText(Path.Combine(dir, ReminderStateStore.FileName));
            Assert.DoesNotContain("Meeting", json, StringComparison.Ordinal);

            var reloaded = new ReminderStateStore(dir);
            reloaded.Load(Now.AddMinutes(5));
            Assert.Equal(2, reloaded.Count);
            Assert.True(reloaded.TryGet(snoozed, out var entry));
            Assert.Equal(ReminderStatus.Snoozed, entry.Status);
            Assert.Equal(Now.AddMinutes(10), entry.SnoozedUntil);
            Assert.False(reloaded.TryGet(old, out _));
        }
        finally
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, recursive: true);
            }
        }
    }

    [Fact]
    public void Store_starts_fresh_from_a_broken_file()
    {
        var dir = Path.Combine(Path.GetTempPath(), "ql-reminders-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllText(Path.Combine(dir, ReminderStateStore.FileName), "{ not json");
            var store = new ReminderStateStore(dir);

            store.Load(Now);

            Assert.Equal(0, store.Count);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Theory]
    [InlineData(15, 15)]
    [InlineData(0, 0)]
    [InlineData(-5, 0)]
    [InlineData(100_000, ReminderPlanner.MaxDefaultMinutes)]
    public void Default_reminder_minutes_are_clamped(int input, int expected)
    {
        var settings = new AppSettings { DefaultReminderMinutes = input };

        SettingsNormalizer.Normalize(settings);

        Assert.Equal(expected, settings.DefaultReminderMinutes);
    }
}
