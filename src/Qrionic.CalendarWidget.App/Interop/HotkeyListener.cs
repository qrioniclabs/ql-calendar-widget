using System.Runtime.InteropServices;
using Qrionic.CalendarWidget.Core.Input;

namespace Qrionic.CalendarWidget.App.Interop;

/// <summary>
/// One global hotkey (<c>RegisterHotKey</c>), delivered to a window through a subclass. Windows
/// refuses a combination that another program or the system already uses.
/// </summary>
internal sealed unsafe class HotkeyListener : IDisposable
{
    private const nuint SubclassId = 0x514B; // "QK"
    private const int HotkeyId = 1;

    private readonly nint _hwnd;
    private GCHandle _self;
    private bool _registered;
    private bool _disposed;

    public HotkeyListener(nint hwnd)
    {
        _hwnd = hwnd;
        _self = GCHandle.Alloc(this);
        Win32.SetWindowSubclass(hwnd, &SubclassProc, SubclassId, (nuint)(nint)GCHandle.ToIntPtr(_self));
    }

    public event EventHandler? Pressed;

    /// <summary>Registers the hotkey in place of the previous one. False if it is already in use.</summary>
    public bool Register(Hotkey hotkey)
    {
        Unregister();
        _registered = Win32.RegisterHotKey(_hwnd, HotkeyId, (uint)hotkey.Modifiers | Win32.MOD_NOREPEAT, (uint)hotkey.Key);
        return _registered;
    }

    public void Unregister()
    {
        if (_registered)
        {
            Win32.UnregisterHotKey(_hwnd, HotkeyId);
            _registered = false;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Unregister();
        Win32.RemoveWindowSubclass(_hwnd, &SubclassProc, SubclassId);
        if (_self.IsAllocated)
        {
            _self.Free();
        }
    }

    [UnmanagedCallersOnly]
    private static nint SubclassProc(nint hWnd, uint msg, nint wParam, nint lParam, nuint id, nuint refData)
    {
        try
        {
            if (msg == Win32.WM_HOTKEY && wParam == HotkeyId && refData != 0
                && GCHandle.FromIntPtr((nint)refData).Target is HotkeyListener listener)
            {
                listener.Pressed?.Invoke(listener, EventArgs.Empty);
                return 0;
            }
        }
        catch
        {
            // Never let an exception cross the native boundary.
        }

        return Win32.DefSubclassProc(hWnd, msg, wParam, lParam);
    }
}
