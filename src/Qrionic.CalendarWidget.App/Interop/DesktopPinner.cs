using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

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
/// <item>A <c>EVENT_SYSTEM_FOREGROUND</c> hook detects "Show desktop" (Win+D, taskbar corner): when
/// the shell's desktop window becomes foreground, the widget is temporarily raised above it and
/// returns to the bottom as soon as another application is activated.</item>
/// </list>
/// We deliberately do not re-parent into the shell's WorkerW window (as wallpaper tools do):
/// that is undocumented, changed in Windows 11 24H2, and breaks input and backdrops.
/// </remarks>
internal sealed unsafe class DesktopPinner : IDisposable
{
    private const nuint SubclassId = 0x514C; // "QL"
    private static DesktopPinner? s_current;

    private readonly nint _hwnd;
    private GCHandle _self;
    private nint _hook;
    private bool _allowRaise;
    private bool _desktopShown;
    private bool _disposed;

    public DesktopPinner(nint hwnd)
    {
        _hwnd = hwnd;
        _self = GCHandle.Alloc(this);
        s_current = this;

        Win32.SetWindowSubclass(hwnd, &SubclassProc, SubclassId, (nuint)(nint)GCHandle.ToIntPtr(_self));
        _hook = Win32.SetWinEventHook(Win32.EVENT_SYSTEM_FOREGROUND, Win32.EVENT_SYSTEM_FOREGROUND, 0, &WinEventProc,
            0, 0, Win32.WINEVENT_OUTOFCONTEXT | Win32.WINEVENT_SKIPOWNPROCESS);
        SendToBottom();
    }

    /// <summary>Briefly shows the widget above other windows (tray "Show widget").</summary>
    public void RaiseTemporarily()
    {
        _allowRaise = true;
        Win32.ShowWindow(_hwnd, Win32.SW_SHOWNOACTIVATE);
        Win32.SetWindowPos(_hwnd, Win32.HWND_TOP, 0, 0, 0, 0, Win32.SWP_NOMOVE | Win32.SWP_NOSIZE);
        Win32.SetForegroundWindow(_hwnd);
    }

    public void SendToBottom()
    {
        _allowRaise = false;
        _desktopShown = false;
        Win32.SetWindowPos(_hwnd, Win32.HWND_NOTOPMOST, 0, 0, 0, 0, Win32.SWP_NOMOVE | Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE);
        Win32.SetWindowPos(_hwnd, Win32.HWND_BOTTOM, 0, 0, 0, 0, Win32.SWP_NOMOVE | Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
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
        if (foreground == 0 || foreground == _hwnd)
        {
            return;
        }

        var className = Win32.GetClassName(foreground);
        if (className is "WorkerW" or "Progman")
        {
            // "Show desktop": lift the widget above the desktop so it stays visible.
            _desktopShown = true;
            Win32.SetWindowPos(_hwnd, Win32.HWND_TOPMOST, 0, 0, 0, 0, Win32.SWP_NOMOVE | Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE);
            if (Win32.IsIconic(_hwnd))
            {
                Win32.ShowWindow(_hwnd, Win32.SW_SHOWNOACTIVATE);
            }
        }
        else if (_desktopShown || _allowRaise)
        {
            SendToBottom();
        }
    }

    private void OnWindowPosChanging(Win32.WINDOWPOS* pos)
    {
        if (_allowRaise || _desktopShown)
        {
            return;
        }

        pos->hwndInsertAfter = Win32.HWND_BOTTOM;
        pos->flags &= ~Win32.SWP_NOZORDER;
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
