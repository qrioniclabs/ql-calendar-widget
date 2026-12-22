namespace Qrionic.CalendarWidget.Core.Desktop;

/// <summary>What kind of window has the keyboard focus, as far as the desktop layer cares.</summary>
public enum ForegroundKind
{
    /// <summary>No window, which happens briefly while Windows switches.</summary>
    None,

    /// <summary>The shell's desktop window ("Show desktop" or a click on the wallpaper).</summary>
    Desktop,

    /// <summary>Taskbar, task switcher and similar shell windows that are only passed through.</summary>
    ShellTransient,

    /// <summary>The widget itself.</summary>
    Widget,

    /// <summary>Any other window.</summary>
    Application,
}

/// <summary>Where the widget is kept in the window stack.</summary>
public enum DesktopLayerPlacement
{
    /// <summary>At the bottom, under all application windows.</summary>
    Bottom,

    /// <summary>Above everything, because the desktop is being shown.</summary>
    Raised,

    /// <summary>Directly above a desktop that Windows has lifted over other windows.</summary>
    AboveDesktop,

    /// <summary>In front on request (tray "Show widget"), until another window is activated.</summary>
    Temporary,
}

/// <summary>The part of the window stack that matters for the widget.</summary>
/// <param name="CoversWidget">The desktop window lies above the widget, so the widget is invisible.</param>
/// <param name="IsLifted">The desktop window lies above other windows ("Show desktop" is active).</param>
public readonly record struct DesktopOrder(bool CoversWidget, bool IsLifted);

/// <summary>
/// Decides where the widget belongs. "Show desktop" lifts the desktop above all windows and reports
/// focus changes in no reliable order, so the decision uses the actual stack, not only the events.
/// </summary>
public sealed class DesktopLayerPolicy
{
    public DesktopLayerPlacement Placement { get; private set; } = DesktopLayerPlacement.Bottom;

    public static ForegroundKind Classify(string className) => className switch
    {
        "Progman" or "WorkerW" => ForegroundKind.Desktop,
        "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "ForegroundStaging" or "MultitaskingViewFrame"
            or "XamlExplorerHostIslandWindow" or "XamlExplorerHostIslandWindow_WASDK"
            or "TopLevelWindowForOverflowXamlIsland" or "NotifyIconOverflowWindow" => ForegroundKind.ShellTransient,
        _ => ForegroundKind.Application,
    };

    /// <summary>The widget was brought to the front on request.</summary>
    public void ShowTemporarily() => Placement = DesktopLayerPlacement.Temporary;

    /// <summary>The user sends the widget back (shortcut again, Esc). Returns the placement to apply.</summary>
    public DesktopLayerPlacement EndTemporary(DesktopOrder order) => Apply(Resting(order));

    /// <summary>Another window became active. Returns the placement to apply, or null to leave the widget alone.</summary>
    public DesktopLayerPlacement? OnForegroundChanged(ForegroundKind foreground, DesktopOrder stack)
    {
        if (Placement == DesktopLayerPlacement.Temporary
            && foreground is ForegroundKind.Application or ForegroundKind.ShellTransient)
        {
            return Apply(Resting(stack));
        }

        return foreground == ForegroundKind.Desktop
            ? Apply(DesktopLayerPlacement.Raised)
            : Recheck(foreground, stack);
    }

    /// <summary>Checks the stack again once Windows has settled. Returns null when nothing has to change.</summary>
    public DesktopLayerPlacement? Recheck(ForegroundKind foreground, DesktopOrder stack)
    {
        if (Placement == DesktopLayerPlacement.Temporary && !stack.CoversWidget)
        {
            return null;
        }

        var target = foreground switch
        {
            ForegroundKind.Desktop => DesktopLayerPlacement.Raised,
            ForegroundKind.Application => Resting(stack),
            _ when stack.CoversWidget => DesktopLayerPlacement.Raised,
            _ when Placement == DesktopLayerPlacement.AboveDesktop => Resting(stack),
            _ => Placement,
        };

        return target != Placement || stack.CoversWidget ? Apply(target) : null;
    }

    /// <summary>The place under application windows, but never under the desktop.</summary>
    private static DesktopLayerPlacement Resting(DesktopOrder stack) =>
        stack.IsLifted || stack.CoversWidget ? DesktopLayerPlacement.AboveDesktop : DesktopLayerPlacement.Bottom;

    private DesktopLayerPlacement Apply(DesktopLayerPlacement placement)
    {
        Placement = placement;
        return placement;
    }
}
