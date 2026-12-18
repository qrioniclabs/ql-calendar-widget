using Microsoft.UI.Composition;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace Qrionic.CalendarWidget.App.Theming;

/// <summary>
/// Desktop acrylic that stays "active" even when the window is not focused. The stock
/// <c>DesktopAcrylicBackdrop</c> falls back to a flat colour for inactive windows, which is
/// what a desktop widget is 99 % of the time.
/// </summary>
internal sealed partial class GlassBackdrop : SystemBackdrop
{
    private DesktopAcrylicController? _controller;
    private SystemBackdropConfiguration? _configuration;
    private GlassParameters _parameters = GlassParameters.Default;

    public static bool IsSupported => DesktopAcrylicController.IsSupported();

    public void Apply(GlassParameters parameters)
    {
        _parameters = parameters;
        if (_controller is null || _configuration is null)
        {
            return;
        }

        _configuration.Theme = parameters.IsDark ? SystemBackdropTheme.Dark : SystemBackdropTheme.Light;
        _controller.TintColor = parameters.TintColor;
        _controller.TintOpacity = parameters.TintOpacity;
        _controller.LuminosityOpacity = parameters.LuminosityOpacity;
        _controller.FallbackColor = parameters.FallbackColor;
    }

    protected override void OnTargetConnected(ICompositionSupportsSystemBackdrop connectedTarget, XamlRoot xamlRoot)
    {
        base.OnTargetConnected(connectedTarget, xamlRoot);
        if (!IsSupported || _controller is not null)
        {
            return;
        }

        _configuration = new SystemBackdropConfiguration { IsInputActive = true };
        _controller = new DesktopAcrylicController();
        Apply(_parameters);
        _controller.AddSystemBackdropTarget(connectedTarget);
        _controller.SetSystemBackdropConfiguration(_configuration);
    }

    protected override void OnTargetDisconnected(ICompositionSupportsSystemBackdrop disconnectedTarget)
    {
        base.OnTargetDisconnected(disconnectedTarget);
        if (_controller is not null)
        {
            _controller.RemoveSystemBackdropTarget(disconnectedTarget);
            _controller.Dispose();
            _controller = null;
        }
    }
}

/// <summary>Visual parameters of the glass, derived from theme tokens and the user's tint setting.</summary>
internal readonly record struct GlassParameters(bool IsDark, Color TintColor, float TintOpacity, float LuminosityOpacity, Color FallbackColor)
{
    public static GlassParameters Default { get; } = new(true, Color.FromArgb(255, 32, 32, 36), 0.5f, 0.8f, Color.FromArgb(255, 32, 32, 36));

    /// <summary>Maps the user's 0..1 "glass tint" to acrylic parameters.</summary>
    public static GlassParameters Create(bool isDark, Color tint, Color fallback, double strength)
    {
        var s = (float)Math.Clamp(strength, 0, 1);
        // Luminosity controls how much the wallpaper brightness bleeds through; keep a floor so
        // text stays readable on busy wallpapers.
        return new GlassParameters(isDark, tint, 0.15f + 0.75f * s, 0.55f + 0.40f * s, fallback);
    }
}
