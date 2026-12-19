using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Qrionic.CalendarWidget.Core.Settings;
using Windows.UI.ViewManagement;

namespace Qrionic.CalendarWidget.App.Theming;

/// <summary>
/// Resolves the effective light/dark theme. WinUI 3 desktop apps refresh ThemeResource brushes
/// when Windows switches between light and dark, but do not reliably raise
/// <c>ActualThemeChanged</c> for elements left on <see cref="ElementTheme.Default"/>; code that
/// depends on the theme (the acrylic backdrop) then stays on the old one. Windows therefore always
/// get an explicit theme from here, and are told when the system theme changes.
/// </summary>
internal static class AppTheme
{
    // Kept alive for the lifetime of the app: the event is lost when UISettings is collected.
    private static readonly UISettings Ui = new();
    private static DispatcherQueue? _dispatcher;

    /// <summary>Raised on the UI thread when Windows' colours (light/dark, accent) change.</summary>
    public static event EventHandler? SystemThemeChanged;

    public static bool SystemIsDark
    {
        get
        {
            var background = Ui.GetColorValue(UIColorType.Background);
            return background.R + background.G + background.B < 384;
        }
    }

    public static void Initialize(DispatcherQueue dispatcher)
    {
        _dispatcher = dispatcher;
        Ui.ColorValuesChanged += (_, _) => _dispatcher?.TryEnqueue(() => SystemThemeChanged?.Invoke(null, EventArgs.Empty));
    }

    public static ElementTheme Resolve(ThemeMode mode) => mode switch
    {
        ThemeMode.Light => ElementTheme.Light,
        ThemeMode.Dark => ElementTheme.Dark,
        _ => SystemIsDark ? ElementTheme.Dark : ElementTheme.Light,
    };
}
