using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml;

namespace Qrionic.CalendarWidget.App.ViewModels;

/// <summary>
/// Scaled font sizes and column widths shared by all agenda items. Base values come from the
/// theme tokens (<c>Widget.Size.*</c>), multiplied by the user's text size.
/// </summary>
public sealed partial class TypographyViewModel : ObservableObject
{
    [ObservableProperty]
    public partial double HeaderSize { get; set; } = 15;

    [ObservableProperty]
    public partial double DayNumberSize { get; set; } = 22;

    [ObservableProperty]
    public partial double DayCaptionSize { get; set; } = 10;

    [ObservableProperty]
    public partial double DayLabelSize { get; set; } = 12.5;

    [ObservableProperty]
    public partial double TitleSize { get; set; } = 13.5;

    [ObservableProperty]
    public partial double MetaSize { get; set; } = 11.5;

    [ObservableProperty]
    public partial double DateColumnWidth { get; set; } = 44;

    [ObservableProperty]
    public partial double TimeColumnWidth { get; set; } = 40;

    public void Apply(double scale, bool twelveHourClock)
    {
        HeaderSize = Token("Widget.Size.Header", 15) * scale;
        DayNumberSize = Token("Widget.Size.DayNumber", 22) * scale;
        DayCaptionSize = Token("Widget.Size.DayCaption", 10) * scale;
        DayLabelSize = Token("Widget.Size.DayLabel", 12.5) * scale;
        TitleSize = Token("Widget.Size.Title", 13.5) * scale;
        MetaSize = Token("Widget.Size.Meta", 11.5) * scale;
        DateColumnWidth = Token("Widget.Size.DateColumn", 44) * scale;
        TimeColumnWidth = Token(twelveHourClock ? "Widget.Size.TimeColumn12h" : "Widget.Size.TimeColumn24h", twelveHourClock ? 62 : 40) * scale;
    }

    private static double Token(string key, double fallback) =>
        Application.Current.Resources.TryGetValue(key, out var value) && value is double d ? d : fallback;
}
