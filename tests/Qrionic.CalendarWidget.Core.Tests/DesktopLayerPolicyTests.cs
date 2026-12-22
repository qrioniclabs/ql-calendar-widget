using Qrionic.CalendarWidget.Core.Desktop;

namespace Qrionic.CalendarWidget.Core.Tests;

public class DesktopLayerPolicyTests
{
    private static readonly DesktopOrder Normal = new(CoversWidget: false, IsLifted: false);
    private static readonly DesktopOrder Lifted = new(CoversWidget: false, IsLifted: true);
    private static readonly DesktopOrder Covered = new(CoversWidget: true, IsLifted: true);

    [Theory]
    [InlineData("Progman", ForegroundKind.Desktop)]
    [InlineData("WorkerW", ForegroundKind.Desktop)]
    [InlineData("Shell_TrayWnd", ForegroundKind.ShellTransient)]
    [InlineData("XamlExplorerHostIslandWindow", ForegroundKind.ShellTransient)]
    [InlineData("Notepad", ForegroundKind.Application)]
    [InlineData("", ForegroundKind.Application)]
    public void Classifies_window_classes(string className, ForegroundKind expected) =>
        Assert.Equal(expected, DesktopLayerPolicy.Classify(className));

    [Fact]
    public void Stays_at_the_bottom_while_apps_are_used()
    {
        var policy = new DesktopLayerPolicy();

        Assert.Null(policy.OnForegroundChanged(ForegroundKind.Application, Normal));
        Assert.Null(policy.OnForegroundChanged(ForegroundKind.ShellTransient, Normal));
        Assert.Null(policy.Recheck(ForegroundKind.Application, Normal));
        Assert.Equal(DesktopLayerPlacement.Bottom, policy.Placement);
    }

    [Fact]
    public void Show_desktop_raises_and_the_taskbar_does_not_undo_it()
    {
        var policy = new DesktopLayerPolicy();

        Assert.Equal(DesktopLayerPlacement.Raised, policy.OnForegroundChanged(ForegroundKind.Desktop, Covered));
        Assert.Null(policy.OnForegroundChanged(ForegroundKind.ShellTransient, Lifted));
        Assert.Null(policy.OnForegroundChanged(ForegroundKind.None, Lifted));
        Assert.Null(policy.Recheck(ForegroundKind.Desktop, Lifted));
        Assert.Equal(DesktopLayerPlacement.Raised, policy.Placement);
    }

    [Fact]
    public void App_that_is_active_for_a_moment_does_not_hide_the_widget_behind_the_desktop()
    {
        var policy = new DesktopLayerPolicy();
        policy.OnForegroundChanged(ForegroundKind.Desktop, Covered);

        Assert.Equal(DesktopLayerPlacement.AboveDesktop, policy.OnForegroundChanged(ForegroundKind.Application, Lifted));
        Assert.Equal(DesktopLayerPlacement.Raised, policy.Recheck(ForegroundKind.Desktop, Lifted));
    }

    [Theory]
    [InlineData(ForegroundKind.None, DesktopLayerPlacement.Raised)]
    [InlineData(ForegroundKind.Desktop, DesktopLayerPlacement.Raised)]
    [InlineData(ForegroundKind.ShellTransient, DesktopLayerPlacement.Raised)]
    [InlineData(ForegroundKind.Widget, DesktopLayerPlacement.Raised)]
    [InlineData(ForegroundKind.Application, DesktopLayerPlacement.AboveDesktop)]
    public void Covered_widget_always_comes_back(ForegroundKind foreground, DesktopLayerPlacement expected) =>
        Assert.Equal(expected, new DesktopLayerPolicy().Recheck(foreground, Covered));

    [Fact]
    public void Raised_widget_is_raised_again_when_the_desktop_ends_up_above_it()
    {
        var policy = new DesktopLayerPolicy();
        policy.OnForegroundChanged(ForegroundKind.Desktop, Normal);

        Assert.Equal(DesktopLayerPlacement.Raised, policy.Recheck(ForegroundKind.Desktop, Covered));
    }

    [Fact]
    public void Returns_to_the_bottom_once_the_desktop_is_down_again()
    {
        var policy = new DesktopLayerPolicy();
        policy.OnForegroundChanged(ForegroundKind.Desktop, Covered);
        policy.OnForegroundChanged(ForegroundKind.Application, Lifted);

        Assert.Null(policy.Recheck(ForegroundKind.Application, Lifted));
        Assert.Equal(DesktopLayerPlacement.Bottom, policy.Recheck(ForegroundKind.Application, Normal));
    }

    [Fact]
    public void Sent_back_widget_goes_under_the_apps_but_never_under_a_lifted_desktop()
    {
        var policy = new DesktopLayerPolicy();
        policy.ShowTemporarily();
        Assert.Equal(DesktopLayerPlacement.Bottom, policy.EndTemporary(Normal));

        policy.ShowTemporarily();
        Assert.Equal(DesktopLayerPlacement.AboveDesktop, policy.EndTemporary(Lifted));
    }

    [Theory]
    [InlineData(ForegroundKind.Application)]
    [InlineData(ForegroundKind.ShellTransient)]
    public void Temporarily_shown_widget_stays_until_another_window_is_activated(ForegroundKind next)
    {
        var policy = new DesktopLayerPolicy();
        policy.ShowTemporarily();

        Assert.Null(policy.Recheck(ForegroundKind.Application, Normal));
        Assert.Null(policy.OnForegroundChanged(ForegroundKind.None, Normal));
        Assert.Equal(DesktopLayerPlacement.Bottom, policy.OnForegroundChanged(next, Normal));
    }
}
