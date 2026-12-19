using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml;

namespace Qrionic.CalendarWidget.App.ViewModels;

/// <summary>
/// Scaled font sizes, column widths and density shared by all agenda items. Base values come from the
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

    /// <summary>Compact view: one line per event.</summary>
    [ObservableProperty]
    public partial bool Compact { get; set; }

    [ObservableProperty]
    public partial Thickness CardPadding { get; set; } = new(0, 5, 10, 5);

    [ObservableProperty]
    public partial int TitleMaxLines { get; set; } = 2;

    /// <summary>End time and place: hidden in the compact view.</summary>
    [ObservableProperty]
    public partial Visibility MetaVisibility { get; set; } = Visibility.Visible;

    /// <summary>The edit pencil sits bottom right, or centred on a one-line card.</summary>
    [ObservableProperty]
    public partial VerticalAlignment EditAlignment { get; set; } = VerticalAlignment.Bottom;

    [ObservableProperty]
    public partial Thickness EditMargin { get; set; } = new(0, 0, 3, 3);

    public void Apply(double scale, bool twelveHourClock, bool compact)
    {
        Compact = compact;
        CardPadding = Application.Current.Resources.TryGetValue(compact ? "Widget.CardPaddingCompact" : "Widget.CardPadding", out var padding) && padding is Thickness t
            ? t
            : new Thickness(0, compact ? 3 : 5, 10, compact ? 3 : 5);
        TitleMaxLines = compact ? 1 : 2;
        MetaVisibility = compact ? Visibility.Collapsed : Visibility.Visible;
        EditAlignment = compact ? VerticalAlignment.Center : VerticalAlignment.Bottom;
        EditMargin = compact ? new Thickness(0, 0, 3, 0) : new Thickness(0, 0, 3, 3);

        DayLabelSize = Token("Widget.Size.DayLabel", 11.5) * scale;
        TitleSize = Token("Widget.Size.Title", 12) * scale;
        MetaSize = Token("Widget.Size.Meta", 10.5) * scale;
        TimeColumnWidth = Token(twelveHourClock ? "Widget.Size.TimeColumn12h" : "Widget.Size.TimeColumn24h", twelveHourClock ? 56 : 36) * scale;
    }

    private static double Token(string key, double fallback) =>
        Application.Current.Resources.TryGetValue(key, out var value) && value is double d ? d : fallback;
}
