using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Qrionic.CalendarWidget.Core.Model;

namespace Qrionic.CalendarWidget.Core.Reminders;

/// <summary>One moment at which a reminder for an occurrence goes off.</summary>
/// <param name="Key">Stable, anonymous identity (a hash: no titles, no ids in clear text).</param>
/// <param name="Occurrence">The occurrence the reminder belongs to.</param>
/// <param name="FireAt">When the reminder goes off (wall clock).</param>
public sealed record ReminderCandidate(string Key, EventOccurrence Occurrence, DateTime FireAt)
{
    /// <summary>After this moment the reminder is pointless: the event is over.</summary>
    public DateTime Deadline
    {
        get
        {
            // Zero-length events and alarms after the end still get a short window.
            var minimum = FireAt + TimeSpan.FromMinutes(5);
            return Occurrence.End > minimum ? Occurrence.End : minimum;
        }
    }
}

/// <summary>
/// Works out which reminders exist and which are due. Pure logic: times are wall clock
/// (display time zone), the state of dismissed and snoozed reminders comes from the caller.
/// </summary>
public static class ReminderPlanner
{
    /// <summary>Upper limit for the default reminder: one week.</summary>
    public const int MaxDefaultMinutes = 7 * 24 * 60;

    /// <summary>
    /// A reminder missed while the PC was off or asleep still shows up afterwards, as long as
    /// the event is not over and the reminder is no older than this.
    /// </summary>
    public static readonly TimeSpan MaxLateness = TimeSpan.FromHours(24);

    /// <summary>
    /// All reminder moments of <paramref name="occurrences"/>. Events without a reminder of
    /// their own get <paramref name="defaultMinutes"/> (0 = none); all-day events never do,
    /// because "15 minutes before midnight" helps nobody.
    /// </summary>
    public static IReadOnlyList<ReminderCandidate> Plan(IEnumerable<EventOccurrence> occurrences, int defaultMinutes)
    {
        ArgumentNullException.ThrowIfNull(occurrences);
        var fallback = defaultMinutes > 0 ? EventAlarm.MinutesBefore(Math.Min(defaultMinutes, MaxDefaultMinutes)) : null;

        var result = new List<ReminderCandidate>();
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var occurrence in occurrences)
        {
            IReadOnlyList<EventAlarm> alarms = occurrence.Event.Alarms;
            if (alarms.Count == 0)
            {
                if (fallback is null || occurrence.IsAllDay)
                {
                    continue;
                }

                alarms = [fallback];
            }

            foreach (var alarm in alarms)
            {
                var key = KeyFor(occurrence, alarm);
                if (keys.Add(key))
                {
                    result.Add(new ReminderCandidate(key, occurrence, alarm.FireTime(occurrence)));
                }
            }
        }

        result.Sort(static (a, b) => a.FireAt.CompareTo(b.FireAt));
        return result;
    }

    /// <summary>Reminders to show at <paramref name="now"/>, oldest first.</summary>
    public static IReadOnlyList<ReminderCandidate> Due(IEnumerable<ReminderCandidate> plan, IReminderStateLookup state, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(state);

        var due = new List<ReminderCandidate>();
        foreach (var candidate in plan)
        {
            if (now >= candidate.Deadline)
            {
                continue;
            }

            if (state.TryGet(candidate.Key, out var entry))
            {
                if (entry.Status == ReminderStatus.Snoozed && entry.SnoozedUntil is { } until && now >= until)
                {
                    due.Add(candidate);
                }

                continue;
            }

            if (candidate.FireAt <= now && now - candidate.FireAt <= MaxLateness)
            {
                due.Add(candidate);
            }
        }

        return due;
    }

    /// <summary>
    /// Identity of one reminder of one occurrence. Moving the event (or changing its reminder)
    /// gives a new key, so the moved event reminds again.
    /// </summary>
    public static string KeyFor(EventOccurrence occurrence, EventAlarm alarm)
    {
        ArgumentNullException.ThrowIfNull(occurrence);
        ArgumentNullException.ThrowIfNull(alarm);
        var text = string.Create(CultureInfo.InvariantCulture,
            $"{occurrence.Event.SourceId:N}|{occurrence.Event.Uid}|{occurrence.Start:yyyyMMddTHHmm}|{alarm.Id}");
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(text));
        return Convert.ToHexStringLower(hash.AsSpan(0, 16));
    }
}
