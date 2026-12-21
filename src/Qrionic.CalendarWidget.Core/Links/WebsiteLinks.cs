using System.Globalization;

namespace Qrionic.CalendarWidget.Core.Links;

/// <summary>Pages of the project's website in the language of the user interface.</summary>
public static class WebsiteLinks
{
    private const string Host = "https://qrioniclabs.com";

    public static Uri Home(CultureInfo culture) => Pick(culture, "/", "/en/", "/fr/");

    public static Uri Help(CultureInfo culture) =>
        Pick(culture, "/calendar-widget/hilfe/", "/en/calendar-widget/help/", "/fr/calendar-widget/aide/");

    private static Uri Pick(CultureInfo culture, string german, string english, string french)
    {
        ArgumentNullException.ThrowIfNull(culture);
        return new Uri(Host + culture.TwoLetterISOLanguageName switch
        {
            "de" => german,
            "fr" => french,
            _ => english,
        });
    }
}
