using System.Globalization;
using Qrionic.CalendarWidget.Core.Links;

namespace Qrionic.CalendarWidget.Core.Tests;

public class WebsiteLinksTests
{
    [Theory]
    [InlineData("de", "https://qrioniclabs.com/", "https://qrioniclabs.com/calendar-widget/hilfe/")]
    [InlineData("en", "https://qrioniclabs.com/en/", "https://qrioniclabs.com/en/calendar-widget/help/")]
    [InlineData("fr", "https://qrioniclabs.com/fr/", "https://qrioniclabs.com/fr/calendar-widget/aide/")]
    [InlineData("es", "https://qrioniclabs.com/en/", "https://qrioniclabs.com/en/calendar-widget/help/")]
    public void Links_follow_the_ui_language(string language, string home, string help)
    {
        var culture = CultureInfo.GetCultureInfo(language);

        Assert.Equal(home, WebsiteLinks.Home(culture).AbsoluteUri);
        Assert.Equal(help, WebsiteLinks.Help(culture).AbsoluteUri);
    }
}
