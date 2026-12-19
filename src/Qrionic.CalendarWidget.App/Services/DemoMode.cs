using System.Globalization;
using System.Net;
using System.Text;

namespace Qrionic.CalendarWidget.App.Services;

/// <summary>
/// Development/demo mode (<c>--demo</c>): serves generated calendars relative to "today" from an
/// in-process HTTP handler, with settings and cache in a separate folder. Used for screenshots
/// and manual UI testing without a real calendar link. Never touches the user's real settings.
/// </summary>
internal static class DemoMode
{
    // Shaped like Google "secret address" feeds so demo mode also exercises the Google links and
    // the "+" buttons. Requests never leave the process (see DemoHandler).
    public const string PersonalUrl = "https://calendar.google.com/calendar/ical/demo%40example.com/private-demo/basic.ics";
    public const string WorkUrl = "https://calendar.google.com/calendar/ical/demo-work%40group.calendar.google.com/private-demo/basic.ics";

    public static string Directory { get; } = Path.Combine(AppInfo.LocalDirectory, "demo");

    /// <summary>Language of the sample titles (set from the UI language, for localized screenshots).</summary>
    public static string Language { get; set; } = "en";

    private static string T(string english, string german, string french) => Language switch { "de" => german, "fr" => french, _ => english };

    public static HttpClient CreateClient() => new(new DemoHandler());

    private sealed class DemoHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri?.AbsolutePath ?? string.Empty;
            string? body =
                path.Contains("demo-work", StringComparison.Ordinal) || path.EndsWith("/work.ics", StringComparison.Ordinal) ? Work()
                : path.Contains("demo%40", StringComparison.Ordinal) || path.EndsWith("/personal.ics", StringComparison.Ordinal) ? Personal()
                : null;

            var response = body is null
                ? new HttpResponseMessage(HttpStatusCode.NotFound)
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "text/calendar") };
            return Task.FromResult(response);
        }
    }

    private static string Personal()
    {
        var t = DateTime.Today;
        var b = new IcsBuilder("Personal");
        b.Timed("run", T("Morning run", "Morgenlauf", "Course matinale"), t.AddHours(7).AddMinutes(30), t.AddHours(8));
        b.Timed("lunch", T("Lunch with Anna", "Mittagessen mit Anna", "Déjeuner avec Anna"), t.AddHours(12).AddMinutes(30), t.AddHours(13).AddMinutes(30), location: "Café Central");
        b.AllDay("bday", T("Max's birthday", "Geburtstag Max", "Anniversaire de Max"), t.AddDays(1), 1);
        b.AllDay("trip", T("Weekend in Hamburg", "Wochenende in Hamburg", "Week-end à Hambourg"), t.AddDays(2), 3);
        b.Timed("concert", T("Concert", "Konzert", "Concert"), t.AddDays(3).AddHours(19), t.AddDays(3).AddHours(22), location: "Elbphilharmonie");
        b.Timed("dentist", T("Dentist", "Zahnarzt", "Dentiste"), t.AddDays(5).AddHours(10), t.AddDays(5).AddHours(11));
        b.Timed("party", T("Summer party", "Sommerfest", "Fête d’été"), t.AddDays(8).AddHours(18), t.AddDays(9).AddHours(2), location: T("Rooftop Bar", "Dachterrasse", "Bar sur le toit"));
        b.Timed("yoga", "Yoga", t.AddDays(4).AddHours(18), t.AddDays(4).AddHours(19).AddMinutes(15), rrule: "FREQ=WEEKLY;COUNT=4");
        return b.Build();
    }

    private static string Work()
    {
        var t = DateTime.Today;
        var now = DateTime.Now;
        var hour = new DateTime(now.Year, now.Month, now.Day, now.Hour, 0, 0);
        var b = new IcsBuilder("Work");
        b.Timed("standup", T("Daily stand-up", "Daily Stand-up", "Réunion quotidienne"), t.AddHours(9), t.AddHours(9).AddMinutes(15), rrule: "FREQ=WEEKLY;BYDAY=MO,TU,WE,TH,FR;COUNT=20");
        b.Timed("workshop", T("Product strategy workshop", "Workshop Produktstrategie", "Atelier stratégie produit"), hour.AddMinutes(-30), hour.AddMinutes(90), location: T("Room 4.01", "Raum 4.01", "Salle 4.01"),
            description: "<p>Agenda:</p><ul><li>Vision</li><li>Roadmap Q1</li></ul>", url: "https://example.com/workshop");
        b.Timed("one-on-one", T("1:1 with Lisa", "1:1 mit Lisa", "Entretien avec Lisa"), t.AddHours(16), t.AddHours(16).AddMinutes(30));
        b.Timed("review", T("Sprint review", "Sprint-Review", "Revue de sprint"), t.AddDays(1).AddHours(14), t.AddDays(1).AddHours(15).AddMinutes(30), color: "orange");
        b.Timed("customer", T("Customer call (tentative)", "Kundentermin (vorläufig)", "Appel client (provisoire)"), t.AddDays(2).AddHours(11), t.AddDays(2).AddHours(12), tentative: true);
        b.AllDay("release", "Release 2.0", t.AddDays(6), 1, color: "crimson");
        return b.Build();
    }

    private sealed class IcsBuilder(string name)
    {
        private readonly StringBuilder _sb = new StringBuilder()
            .Append("BEGIN:VCALENDAR\r\nVERSION:2.0\r\nPRODID:-//qrionic labs//demo//EN\r\n")
            .Append("X-WR-CALNAME:").Append(name).Append("\r\n");

        public void Timed(string uid, string title, DateTime start, DateTime end, string? location = null, string? description = null,
            string? url = null, string? rrule = null, string? color = null, bool tentative = false)
        {
            Begin(uid, title);
            _sb.Append("DTSTART:").Append(Floating(start)).Append("\r\n");
            _sb.Append("DTEND:").Append(Floating(end)).Append("\r\n");
            Optional(location, description, url, rrule, color, tentative);
            _sb.Append("END:VEVENT\r\n");
        }

        public void AllDay(string uid, string title, DateTime day, int days, string? color = null)
        {
            Begin(uid, title);
            _sb.Append("DTSTART;VALUE=DATE:").Append(day.ToString("yyyyMMdd", CultureInfo.InvariantCulture)).Append("\r\n");
            _sb.Append("DTEND;VALUE=DATE:").Append(day.AddDays(days).ToString("yyyyMMdd", CultureInfo.InvariantCulture)).Append("\r\n");
            Optional(null, null, null, null, color, false);
            _sb.Append("END:VEVENT\r\n");
        }

        public string Build() => _sb.ToString() + "END:VCALENDAR\r\n";

        private void Begin(string uid, string title) =>
            _sb.Append("BEGIN:VEVENT\r\nUID:").Append(uid).Append("@demo\r\nDTSTAMP:20260101T000000Z\r\nSUMMARY:").Append(title).Append("\r\n");

        private void Optional(string? location, string? description, string? url, string? rrule, string? color, bool tentative)
        {
            if (location is not null)
            {
                _sb.Append("LOCATION:").Append(location).Append("\r\n");
            }

            if (description is not null)
            {
                _sb.Append("DESCRIPTION:").Append(description).Append("\r\n");
            }

            if (url is not null)
            {
                _sb.Append("URL:").Append(url).Append("\r\n");
            }

            if (rrule is not null)
            {
                _sb.Append("RRULE:").Append(rrule).Append("\r\n");
            }

            if (color is not null)
            {
                _sb.Append("COLOR:").Append(color).Append("\r\n");
            }

            if (tentative)
            {
                _sb.Append("STATUS:TENTATIVE\r\n");
            }
        }

        private static string Floating(DateTime value) => value.ToString("yyyyMMdd'T'HHmmss", CultureInfo.InvariantCulture);
    }
}
