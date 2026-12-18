using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml;

namespace Qrionic.CalendarWidget.App.ViewModels;

/// <summary>
/// Scaled font sizes and column widths shared by all agenda items. Base values come from the
/// theme tokens (<c>Widget.Size.*</c>), multiplied by the user's text size. Windows' own
/// accessibility text scaling is applied on top by WinUI.
/// </summary>
public sealed partial class TypographyViewModel : ObservableObject
{
    [ObservableProperty]
    public partial double DayLabelSize { get; set; } = 11.5;

    [ObservableProperty]
    public partial double TitleSize { get; set; } = 12;

    [ObservableProperty]
    public partial double MetaSize { get; set; } = 10.5;

    [ObservableProperty]
    public partial double TimeColumnWidth { get; set; } = 36;

    public void Apply(double scale, bool twelveHourClock)
    {
        DayLabelSize = Token("Widget.Size.DayLabel", 11.5) * scale;
        TitleSize = Token("Widget.Size.Title", 12) * scale;
        MetaSize = Token("Widget.Size.Meta", 10.5) * scale;
        TimeColumnWidth = Token(twelveHourClock ? "Widget.Size.TimeColumn12h" : "Widget.Size.TimeColumn24h", twelveHourClock ? 56 : 36) * scale;
    }

    private static double Token(string key, double fallback) =>
        Application.Current.Resources.TryGetValue(key, out var value) && value is double d ? d : fallback;
}
