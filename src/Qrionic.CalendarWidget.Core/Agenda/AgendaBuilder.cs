using Qrionic.CalendarWidget.Core.Model;

namespace Qrionic.CalendarWidget.Core.Agenda;

/// <summary>
/// Turns a flat list of occurrences into days for the agenda view. Pure and deterministic:
/// all inputs (including "now") are passed in, which makes it fully unit-testable.
/// </summary>
public static class AgendaBuilder
{
    /// <summary>First instant (inclusive) and last instant (exclusive) covered by the agenda.</summary>
    public static (DateTime From, DateTime To) GetWindow(DateTime now, AgendaOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var days = Math.Clamp(options.DaysAhead, 1, 365);
        var from = now.Date;
        return (from, from.AddDays(days));
    }

    public static IReadOnlyList<AgendaDay> Build(IEnumerable<EventOccurrence> occurrences, DateTime now, AgendaOptions options)
    {
        ArgumentNullException.ThrowIfNull(occurrences);
        ArgumentNullException.ThrowIfNull(options);

        var (from, to) = GetWindow(now, options);
        var today = DateOnly.FromDateTime(now);
        var buckets = new SortedDictionary<DateOnly, (List<AgendaEntry> AllDay, List<AgendaEntry> Timed)>();

        foreach (var occ in occurrences)
        {
            if (occ.End <= from || occ.Start >= to)
            {
                // Zero-length events exactly at the window start still belong to today.
                if (!(occ.Start == occ.End && occ.Start >= from && occ.Start < to))
                {
                    continue;
                }
            }

            var firstDay = DateOnly.FromDateTime(occ.Start);
            var lastDay = LastDayTouched(occ);
            var dayCount = lastDay.DayNumber - firstDay.DayNumber + 1;

            var isPast = occ.End <= now;
            var isOngoing = !occ.IsAllDay && occ.Start <= now && now < occ.End;
            var progress = isOngoing ? Math.Clamp((now - occ.Start) / (occ.End - occ.Start), 0d, 1d) : 0d;

            if (isPast && !options.IncludePastEventsToday)
            {
                continue;
            }

            var startDay = DateOnly.FromDateTime(from) > firstDay ? DateOnly.FromDateTime(from) : firstDay;
            var endDay = DateOnly.FromDateTime(to.AddDays(-1)) < lastDay ? DateOnly.FromDateTime(to.AddDays(-1)) : lastDay;

            for (var day = startDay; day <= endDay; day = day.AddDays(1))
            {
                var part = dayCount == 1 ? EntryPart.SingleDay
                    : day == firstDay ? EntryPart.First
                    : day == lastDay ? EntryPart.Last
                    : EntryPart.Middle;

                var entry = new AgendaEntry
                {
                    Occurrence = occ,
                    Part = part,
                    DayIndex = day.DayNumber - firstDay.DayNumber + 1,
                    DayCount = dayCount,
                    IsPast = isPast,
                    IsOngoing = isOngoing,
                    Progress = progress,
                };

                if (!buckets.TryGetValue(day, out var bucket))
                {
                    bucket = ([], []);
                    buckets[day] = bucket;
                }

                (entry.ShowsAsAllDay ? bucket.AllDay : bucket.Timed).Add(entry);
            }
        }

        var result = new List<AgendaDay>(buckets.Count);
        foreach (var (date, bucket) in buckets)
        {
            var dayStart = date.ToDateTime(TimeOnly.MinValue);
            bucket.AllDay.Sort((a, b) => CompareAllDay(a, b));
            bucket.Timed.Sort((a, b) => CompareTimed(a, b, dayStart));

            int? marker = null;
            if (date == today && bucket.Timed.Count > 0)
            {
                marker = bucket.Timed.Count(e => EffectiveStart(e, dayStart) <= now);
            }

            result.Add(new AgendaDay
            {
                Date = date,
                IsToday = date == today,
                AllDay = bucket.AllDay,
                Timed = bucket.Timed,
                NowMarkerIndex = marker,
            });
        }

        return result;
    }

    private static DateOnly LastDayTouched(EventOccurrence occ)
    {
        if (occ.End <= occ.Start)
        {
            return DateOnly.FromDateTime(occ.Start);
        }

        // End is exclusive: an event ending at midnight does not touch the next day.
        return DateOnly.FromDateTime(occ.End.AddTicks(-1));
    }

    private static DateTime EffectiveStart(AgendaEntry e, DateTime dayStart) =>
        e.Occurrence.Start < dayStart ? dayStart : e.Occurrence.Start;

    private static int CompareTimed(AgendaEntry a, AgendaEntry b, DateTime dayStart)
    {
        var c = EffectiveStart(a, dayStart).CompareTo(EffectiveStart(b, dayStart));
        if (c != 0)
        {
            return c;
        }

        c = a.Occurrence.End.CompareTo(b.Occurrence.End);
        return c != 0 ? c : string.Compare(a.Occurrence.Event.Title, b.Occurrence.Event.Title, StringComparison.CurrentCultureIgnoreCase);
    }

    private static int CompareAllDay(AgendaEntry a, AgendaEntry b)
    {
        // Longer-running entries first (they read like "context" for the day), then by title.
        var c = b.DayCount.CompareTo(a.DayCount);
        if (c != 0)
        {
            return c;
        }

        c = a.Occurrence.Start.CompareTo(b.Occurrence.Start);
        return c != 0 ? c : string.Compare(a.Occurrence.Event.Title, b.Occurrence.Event.Title, StringComparison.CurrentCultureIgnoreCase);
    }
}
