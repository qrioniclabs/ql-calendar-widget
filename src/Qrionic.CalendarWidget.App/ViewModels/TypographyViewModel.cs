using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Qrionic.CalendarWidget.Core.Settings;

namespace Qrionic.CalendarWidget.App.ViewModels;

/// <summary>
/// Font, scaled font sizes, column widths, shapes and density shared by all agenda items. Values come
/// from the theme tokens (<c>Widget.*</c>); sizes are multiplied by the user's text size. Windows' own
/// accessibility text scaling is applied on top by WinUI. Bound with x:Bind, so a new visual theme
/// takes effect as soon as <see cref="Apply"/> runs again.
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

    [ObservableProperty]
    public partial FontFamily TextFontFamily { get; set; } = new("Segoe UI Variable Text, Segoe UI");

    [ObservableProperty]
    public partial CornerRadius CardCornerRadius { get; set; } = new(6);

    /// <summary>Corner radius of the "now" time pill.</summary>
    [ObservableProperty]
    public partial CornerRadius PillCornerRadius { get; set; } = new(8);

    [ObservableProperty]
    public partial double StripeWidth { get; set; } = 3;

    /// <summary>Rounded stripe ends, unless the theme has square cards.</summary>
    [ObservableProperty]
    public partial double StripeRadius { get; set; } = 1.5;

    /// <summary>How running events show their progress (read when rows are built).</summary>
    public ProgressStyle ProgressStyle { get; private set; }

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

    public void Apply(double scale, bool twelveHourClock, bool compact, ProgressStyle progressStyle)
    {
        ProgressStyle = progressStyle;
        Compact = compact;
        CardPadding = Resource(compact ? "Widget.CardPaddingCompact" : "Widget.CardPadding") is Thickness t
            ? t
            : new Thickness(0, compact ? 3 : 5, 10, compact ? 3 : 5);
        TitleMaxLines = compact ? 1 : 2;
        MetaVisibility = compact ? Visibility.Collapsed : Visibility.Visible;
        EditAlignment = compact ? VerticalAlignment.Center : VerticalAlignment.Bottom;
        EditMargin = compact ? new Thickness(0, 0, 3, 0) : new Thickness(0, 0, 3, 3);

        DayLabelSize = Token("Widget.Size.DayLabel", 11.5) * scale;
        TitleSize = Token("Widget.Size.Title", 12) * scale;
        MetaSize = Token("Widget.Size.Meta", 10.5) * scale;
        if (Resource("Widget.TextFontFamily") is string font && font != TextFontFamily.Source)
        {
            TextFontFamily = new FontFamily(font);
        }

        CardCornerRadius = Resource("Widget.CardCornerRadius") is CornerRadius card ? card : new CornerRadius(6);
        PillCornerRadius = Resource("Widget.PillCornerRadius") is CornerRadius pill ? pill : new CornerRadius(8);
        StripeWidth = Token("Widget.StripeWidth", 3);
        StripeRadius = CardCornerRadius.TopLeft > 0 ? StripeWidth / 2 : 0;
        TimeColumnWidth = Token(twelveHourClock ? "Widget.Size.TimeColumn12h" : "Widget.Size.TimeColumn24h", twelveHourClock ? 56 : 36) * scale;
    }

    private static double Token(string key, double fallback) => Resource(key) is double d ? d : fallback;

    private static object? Resource(string key) => Theming.ThemeApplier.Lookup(key);
}
