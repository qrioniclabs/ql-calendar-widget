using Qrionic.CalendarWidget.Core.Ics;
using Qrionic.CalendarWidget.Core.Model;

namespace Qrionic.CalendarWidget.Core.Tests;

internal static class TestSupport
{
    public static readonly Guid SourceId = Guid.Parse("11111111-2222-3333-4444-555555555555");

    /// <summary>Friday, 18 Dec 2026, 13:42 – the fixed "now" of all agenda tests.</summary>
    public static readonly DateTime Now = new(2026, 12, 18, 13, 42, 0);

    public static TimeZoneInfo Berlin => TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");

    public static string ReadTestFile(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "TestData", name));

    public static IcsCalendar LoadSample() => IcsCalendar.Parse(ReadTestFile("sample.ics"), SourceId);

    public static IReadOnlyList<EventOccurrence> SampleWindow() =>
        LoadSample().GetOccurrences(Now.Date, Now.Date.AddDays(14), Berlin);

    public static EventOccurrence Occ(string title, DateTime start, DateTime end, bool allDay = false, string uid = "") => new()
    {
        Event = new CalendarEventInfo { SourceId = SourceId, Uid = uid.Length > 0 ? uid : title, Title = title },
        IsAllDay = allDay,
        Start = start,
        End = end,
    };
}
