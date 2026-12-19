namespace Qrionic.CalendarWidget.Core.Theming;

/// <summary>What a theme token holds.</summary>
public enum ThemeTokenKind
{
    /// <summary><c>#RGB</c>, <c>#RRGGBB</c> or <c>#AARRGGBB</c> (alpha first, like XAML).</summary>
    Color,

    /// <summary>A number between <see cref="ThemeToken.Min"/> and <see cref="ThemeToken.Max"/>.</summary>
    Number,

    /// <summary>One number (all sides) or four numbers <c>left,top,right,bottom</c>.</summary>
    Thickness,

    /// <summary>One number (all corners) or four numbers <c>topLeft,topRight,bottomRight,bottomLeft</c>.</summary>
    CornerRadius,

    /// <summary>A comma-separated list of installed font family names.</summary>
    FontFamily,
}

/// <summary>A themable value: its name in theme files, the XAML resource key and its limits.</summary>
/// <param name="Name">Name used in theme files (e.g. <c>TextPrimary</c>).</param>
/// <param name="ResourceKey">Key of the resource in <c>Themes/Default.xaml</c>.</param>
/// <param name="Kind">Value type.</param>
/// <param name="PerMode">True when the value differs between light and dark (colours, opacities).</param>
/// <param name="Min">Smallest allowed number (numbers, thickness, corner radius).</param>
/// <param name="Max">Largest allowed number.</param>
public sealed record ThemeToken(string Name, string ResourceKey, ThemeTokenKind Kind, bool PerMode, double Min = 0, double Max = 0);

/// <summary>
/// The whitelist of everything a theme may change. Theme files can set these and nothing else:
/// no XAML, no styles, no images, no paths. Keep in step with <c>Themes/Default.xaml</c> and
/// <c>docs/THEMING.md</c>.
/// </summary>
public static class ThemeTokens
{
    public static IReadOnlyList<ThemeToken> All { get; } =
    [
        // Per light/dark mode: colours.
        Color("GlassTint", "Widget.AcrylicTintColor"),
        Color("GlassFallback", "Widget.AcrylicFallbackColor"),
        Color("SolidBackground", "Widget.SolidBackgroundBrush"),
        Color("TextPrimary", "Widget.TextPrimaryBrush"),
        Color("TextSecondary", "Widget.TextSecondaryBrush"),
        Color("TextTertiary", "Widget.TextTertiaryBrush"),
        Color("CardBackground", "Widget.CardBackgroundBrush"),
        Color("CardBorder", "Widget.CardBorderBrush"),
        Color("CardHover", "Widget.CardHoverBrush"),
        Color("Divider", "Widget.DividerBrush"),
        Color("ToolbarBackground", "Widget.ToolbarBackgroundBrush"),
        Color("Today", "Widget.TodayBrush"),
        Color("TodayForeground", "Widget.TodayForegroundBrush"),
        Color("Sunday", "Widget.SundayBrush"),
        Color("Now", "Widget.NowBrush"),
        Color("NowPill", "Widget.NowPillBrush"),
        Color("Warning", "Widget.WarningBrush"),

        // Per mode: opacities.
        Opacity("NowLineOpacity", "Widget.NowLineOpacity"),
        Opacity("EventTintOpacity", "Widget.EventTintOpacity"),
        Opacity("ProgressTrackOpacity", "Widget.ProgressTrackOpacity"),
        Opacity("ProgressFillOpacity", "Widget.ProgressFillOpacity"),

        // Shared by both modes: typography, shape, density.
        new("Font", "Widget.TextFontFamily", ThemeTokenKind.FontFamily, PerMode: false),
        Number("DayLabelSize", "Widget.Size.DayLabel", 8, 24),
        Number("TitleSize", "Widget.Size.Title", 8, 24),
        Number("MetaSize", "Widget.Size.Meta", 7, 20),
        Number("TimeColumn24h", "Widget.Size.TimeColumn24h", 20, 120),
        Number("TimeColumn12h", "Widget.Size.TimeColumn12h", 30, 160),
        new("CardCornerRadius", "Widget.CardCornerRadius", ThemeTokenKind.CornerRadius, PerMode: false, 0, 16),
        new("PillCornerRadius", "Widget.PillCornerRadius", ThemeTokenKind.CornerRadius, PerMode: false, 0, 16),
        Number("StripeWidth", "Widget.StripeWidth", 1, 8),
        new("CardPadding", "Widget.CardPadding", ThemeTokenKind.Thickness, PerMode: false, 0, 24),
        new("CardPaddingCompact", "Widget.CardPaddingCompact", ThemeTokenKind.Thickness, PerMode: false, 0, 24),
    ];

    private static readonly Dictionary<string, ThemeToken> ByName = All.ToDictionary(t => t.Name, StringComparer.OrdinalIgnoreCase);

    public static ThemeToken? Find(string name) => ByName.GetValueOrDefault(name);

    private static ThemeToken Color(string name, string key) => new(name, key, ThemeTokenKind.Color, PerMode: true);

    private static ThemeToken Opacity(string name, string key) => new(name, key, ThemeTokenKind.Number, PerMode: true, 0, 1);

    private static ThemeToken Number(string name, string key, double min, double max) => new(name, key, ThemeTokenKind.Number, PerMode: false, min, max);
}
