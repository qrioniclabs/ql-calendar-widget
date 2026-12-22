using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using Qrionic.CalendarWidget.Core.Desktop;

namespace Qrionic.CalendarWidget.App.Interop;

/// <summary>
/// Keeps a window on the desktop layer: always at the bottom of the z-order, so it sits on the
/// wallpaper underneath all application windows.
/// </summary>
/// <remarks>
/// <para>Mechanism (documented Win32 APIs only):</para>
/// <list type="number">
/// <item>A window subclass rewrites <c>WM_WINDOWPOSCHANGING</c> so every z-order change ends at
/// <c>HWND_BOTTOM</c> – clicks or activation never bring the widget in front of other apps.</item>
/// <item>A <c>EVENT_SYSTEM_FOREGROUND</c> hook notices "Show desktop" (Win+D, taskbar corner), which
/// lifts the shell's desktop window above all others. The window stack is read then and again
/// shortly afterwards, and <see cref="DesktopLayerPolicy"/> decides where the widget belongs, so it
/// never ends up behind the desktop.</item>
/// </list>
/// We deliberately do not re-parent into the shell's WorkerW window (as wallpaper tools do):
/// that is undocumented, changed in Windows 11 24H2, and breaks input and backdrops.
/// </remarks>
internal sealed unsafe class DesktopPinner : IDisposable
{
    private const nuint SubclassId = 0x514C; // "QL"
    private const int MaxWindows = 5000;

    // "Show desktop" is animated and moves windows after the focus event, so look again later.
    private static readonly int[] s_recheckDelays = [150, 350, 700];
    private static DesktopPinner? s_current;

    private readonly nint _hwnd;
    private GCHandle _self;
    private nint _hook;
    private readonly DesktopLayerPolicy _policy = new();
    private readonly DispatcherQueueTimer _recheckTimer;
    private int _recheckIndex;
    private bool _moving;
    private bool _disposed;

    public DesktopPinner(nint hwnd)
    {
        _hwnd = hwnd;
        _self = GCHandle.Alloc(this);
        s_current = this;
        _recheckTimer = DispatcherQueue.GetForCurrentThread().CreateTimer();
        _recheckTimer.IsRepeating = false;
        _recheckTimer.Tick += OnRecheck;

        Win32.SetWindowSubclass(hwnd, &SubclassProc, SubclassId, (nuint)(nint)GCHandle.ToIntPtr(_self));
        _hook = Win32.SetWinEventHook(Win32.EVENT_SYSTEM_FOREGROUND, Win32.EVENT_SYSTEM_FOREGROUND, 0, &WinEventProc,
            0, 0, Win32.WINEVENT_OUTOFCONTEXT | Win32.WINEVENT_SKIPOWNPROCESS);
        Place(DesktopLayerPlacement.Bottom, desktopPredecessor: 0);
        ScheduleRechecks();
    }

    /// <summary>Briefly shows the widget above other windows (tray "Show widget").</summary>
    public void RaiseTemporarily()
    {
        _policy.ShowTemporarily();
        Win32.ShowWindow(_hwnd, Win32.SW_SHOWNOACTIVATE);
        Win32.SetWindowPos(_hwnd, Win32.HWND_TOP, 0, 0, 0, 0, Win32.SWP_NOMOVE | Win32.SWP_NOSIZE);
        Win32.SetForegroundWindow(_hwnd);
    }

    /// <summary>Whether the widget is in front on request (tray, shortcut).</summary>
    public bool IsShownTemporarily => _policy.Placement == DesktopLayerPlacement.Temporary;

    /// <summary>Sends a temporarily shown widget back to the desktop layer.</summary>
    public void ReturnToDesktop()
    {
        if (IsShownTemporarily)
        {
            var order = ReadStack(out var predecessor);
            Place(_policy.EndTemporary(order), predecessor);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _recheckTimer.Stop();
        _recheckTimer.Tick -= OnRecheck;
        if (_hook != 0)
        {
            Win32.UnhookWinEvent(_hook);
            _hook = 0;
        }

        Win32.RemoveWindowSubclass(_hwnd, &SubclassProc, SubclassId);
        if (ReferenceEquals(s_current, this))
        {
            s_current = null;
        }

        if (_self.IsAllocated)
        {
            _self.Free();
        }
    }

    private void OnForegroundChanged(nint foreground)
    {
        if (foreground == _hwnd)
        {
            return;
        }

        var stack = ReadStack(out var predecessor);
        if (_policy.OnForegroundChanged(Classify(foreground), stack) is { } placement)
        {
            Place(placement, predecessor);
        }

        ScheduleRechecks();
    }

    private void ScheduleRechecks()
    {
        _recheckIndex = 0;
        StartRecheckTimer();
    }

    private void StartRecheckTimer()
    {
        _recheckTimer.Stop();
        _recheckTimer.Interval = TimeSpan.FromMilliseconds(s_recheckDelays[_recheckIndex]);
        _recheckTimer.Start();
    }

    private void OnRecheck(DispatcherQueueTimer sender, object args)
    {
        var stack = ReadStack(out var predecessor);
        if (_policy.Recheck(Classify(Win32.GetForegroundWindow()), stack) is { } placement)
        {
            Place(placement, predecessor);
        }

        if (++_recheckIndex < s_recheckDelays.Length)
        {
            StartRecheckTimer();
        }
    }

    private ForegroundKind Classify(nint window) =>
        window == 0 ? ForegroundKind.None
        : window == _hwnd ? ForegroundKind.Widget
        : DesktopLayerPolicy.Classify(Win32.GetClassName(window));

    /// <summary>Walks the window stack from the top and finds the desktop relative to the widget.</summary>
    /// <param name="predecessor">The window directly above the desktop, or 0 if there is none.</param>
    private DesktopOrder ReadStack(out nint predecessor)
    {
        predecessor = 0;
        nint desktop = 0;
        nint previous = 0;
        var coversWidget = false;
        var isLifted = false;

        // The stack can change while it is read; the limit rules out an endless walk.
        var window = Win32.GetTopWindow(0);
        for (var i = 0; window != 0 && i < MaxWindows; i++, window = Win32.GetWindow(window, Win32.GW_HWNDNEXT))
        {
            if (window == _hwnd)
            {
                coversWidget = desktop != 0;
                continue;
            }

            if (desktop == 0 && IsDesktopBehindWidget(window))
            {
                desktop = window;
                predecessor = previous;
            }
            else if (desktop != 0 && !isLifted)
            {
                isLifted = Win32.IsWindowVisible(window)
                    && DesktopLayerPolicy.Classify(Win32.GetClassName(window)) != ForegroundKind.Desktop;
            }

            previous = window;
        }

        return new DesktopOrder(coversWidget, isLifted);
    }

    /// <summary>Whether this is a visible desktop window in the area of the widget.</summary>
    private bool IsDesktopBehindWidget(nint window)
    {
        if (!Win32.IsWindowVisible(window)
            || DesktopLayerPolicy.Classify(Win32.GetClassName(window)) != ForegroundKind.Desktop
            || !Win32.GetWindowRect(window, out var desktop)
            || !Win32.GetWindowRect(_hwnd, out var widget))
        {
            return false;
        }

        return desktop.Left < widget.Right && widget.Left < desktop.Right
            && desktop.Top < widget.Bottom && widget.Top < desktop.Bottom;
    }

    private void Place(DesktopLayerPlacement placement, nint desktopPredecessor)
    {
        const uint Flags = Win32.SWP_NOMOVE | Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE;

        _moving = true;
        try
        {
            switch (placement)
            {
                case DesktopLayerPlacement.Raised:
                    Win32.SetWindowPos(_hwnd, Win32.HWND_TOPMOST, 0, 0, 0, 0, Flags);
                    if (Win32.IsIconic(_hwnd))
                    {
                        Win32.ShowWindow(_hwnd, Win32.SW_SHOWNOACTIVATE);
                    }

                    break;
                case DesktopLayerPlacement.AboveDesktop:
                    Win32.SetWindowPos(_hwnd, desktopPredecessor != 0 ? desktopPredecessor : Win32.HWND_TOP, 0, 0, 0, 0, Flags);
                    break;
                case DesktopLayerPlacement.Bottom:
                    // HWND_BOTTOM also takes away the topmost state.
                    Win32.SetWindowPos(_hwnd, Win32.HWND_BOTTOM, 0, 0, 0, 0, Flags);
                    break;
            }
        }
        finally
        {
            _moving = false;
        }
    }

    private void OnWindowPosChanging(Win32.WINDOWPOS* pos)
    {
        if (_moving)
        {
            return;
        }

        switch (_policy.Placement)
        {
            case DesktopLayerPlacement.Bottom:
                pos->hwndInsertAfter = Win32.HWND_BOTTOM;
                pos->flags &= ~Win32.SWP_NOZORDER;
                break;
            case DesktopLayerPlacement.AboveDesktop:
                // A click must not bring the widget in front of the app above it.
                pos->flags |= Win32.SWP_NOZORDER;
                break;
        }
    }

    [UnmanagedCallersOnly]
    private static nint SubclassProc(nint hWnd, uint msg, nint wParam, nint lParam, nuint id, nuint refData)
    {
        try
        {
            if (msg == Win32.WM_WINDOWPOSCHANGING && refData != 0
                && GCHandle.FromIntPtr((nint)refData).Target is DesktopPinner pinner)
            {
                pinner.OnWindowPosChanging((Win32.WINDOWPOS*)lParam);
            }
        }
        catch
        {
            // Never let an exception cross the native boundary.
        }

        return Win32.DefSubclassProc(hWnd, msg, wParam, lParam);
    }

    [UnmanagedCallersOnly]
    private static void WinEventProc(nint hook, uint eventType, nint hwnd, int idObject, int idChild, uint thread, uint time)
    {
        try
        {
            s_current?.OnForegroundChanged(hwnd);
        }
        catch
        {
            // Never let an exception cross the native boundary.
        }
    }
}
