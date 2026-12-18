using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Qrionic.CalendarWidget.App.Interop;

/// <summary>One entry of the tray context menu.</summary>
internal sealed record TrayMenuItem(string Text, Action? Action, bool IsChecked = false, bool IsSeparator = false)
{
    public static TrayMenuItem Separator { get; } = new(string.Empty, null, IsSeparator: true);
}

/// <summary>
/// Notification-area icon built directly on <c>Shell_NotifyIcon</c>. Re-registers itself when
/// Explorer restarts (<c>TaskbarCreated</c>) and builds its menu on demand so it is always
/// localized and reflects the current state.
/// </summary>
internal sealed unsafe class TrayIcon : IDisposable
{
    private const string WindowClass = "QrionicLabs.QlCalendarWidget.Tray";
    private const uint CallbackMessage = Win32.WM_APP + 1;
    private const uint IconId = 1;

    private static TrayIcon? s_instance;

    private readonly nint _hwnd;
    private readonly uint _taskbarCreatedMessage;
    private readonly nint _icon;
    private string _tooltip;
    private bool _added;

    public TrayIcon(string iconPath, string tooltip)
    {
        _tooltip = tooltip;
        s_instance = this;
        _taskbarCreatedMessage = Win32.RegisterWindowMessage("TaskbarCreated");
        _icon = Win32.LoadImage(0, iconPath, Win32.IMAGE_ICON,
            Win32.GetSystemMetrics(Win32.SM_CXSMICON), Win32.GetSystemMetrics(Win32.SM_CYSMICON), Win32.LR_LOADFROMFILE);

        var instance = Win32.GetModuleHandle(null);
        fixed (char* className = WindowClass)
        {
            var wc = new Win32.WNDCLASSEXW
            {
                cbSize = (uint)sizeof(Win32.WNDCLASSEXW),
                lpfnWndProc = &WndProc,
                hInstance = instance,
                lpszClassName = className,
            };
            Win32.RegisterClassEx(wc); // Fails harmlessly if already registered.
        }

        // A hidden top-level popup (not message-only): required for SetForegroundWindow + menus.
        _hwnd = Win32.CreateWindowEx(Win32.WS_EX_TOOLWINDOW, WindowClass, "ql Calendar Widget tray", Win32.WS_POPUP,
            0, 0, 0, 0, 0, 0, instance, 0);
        AddIcon();
    }

    /// <summary>Left click / keyboard selection.</summary>
    public event EventHandler? Invoked;

    /// <summary>Builds the context menu each time it opens.</summary>
    public Func<IReadOnlyList<TrayMenuItem>>? MenuFactory { get; set; }

    public void SetTooltip(string tooltip)
    {
        _tooltip = tooltip;
        if (_added)
        {
            var data = CreateData();
            Win32.Shell_NotifyIcon(Win32.NIM_MODIFY, data);
        }
    }

    public void Dispose()
    {
        if (_added)
        {
            var data = CreateData();
            Win32.Shell_NotifyIcon(Win32.NIM_DELETE, data);
            _added = false;
        }

        if (_icon != 0)
        {
            Win32.DestroyIcon(_icon);
        }

        if (_hwnd != 0)
        {
            Win32.DestroyWindow(_hwnd);
        }

        if (ReferenceEquals(s_instance, this))
        {
            s_instance = null;
        }
    }

    private void AddIcon()
    {
        var data = CreateData();
        _added = Win32.Shell_NotifyIcon(Win32.NIM_ADD, data);
        data.uVersion = Win32.NOTIFYICON_VERSION_4;
        Win32.Shell_NotifyIcon(Win32.NIM_SETVERSION, data);
    }

    private Win32.NOTIFYICONDATAW CreateData()
    {
        var data = new Win32.NOTIFYICONDATAW
        {
            cbSize = (uint)sizeof(Win32.NOTIFYICONDATAW),
            hWnd = _hwnd,
            uID = IconId,
            uFlags = Win32.NIF_MESSAGE | Win32.NIF_ICON | Win32.NIF_TIP | Win32.NIF_SHOWTIP,
            uCallbackMessage = CallbackMessage,
            hIcon = _icon,
        };
        var tip = _tooltip.Length > 127 ? _tooltip[..127] : _tooltip;
        for (var i = 0; i < tip.Length; i++)
        {
            data.szTip[i] = tip[i];
        }

        return data;
    }

    private void ShowMenu(int x, int y)
    {
        var items = MenuFactory?.Invoke() ?? [];
        var menu = Win32.CreatePopupMenu();
        try
        {
            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (item.IsSeparator)
                {
                    Win32.AppendMenu(menu, Win32.MF_SEPARATOR, 0, null);
                    continue;
                }

                var flags = Win32.MF_STRING | (item.IsChecked ? Win32.MF_CHECKED : 0) | (item.Action is null ? Win32.MF_GRAYED : 0);
                Win32.AppendMenu(menu, flags, (nuint)(i + 1), item.Text);
            }

            // Required so the menu closes when the user clicks elsewhere.
            Win32.SetForegroundWindow(_hwnd);
            var command = Win32.TrackPopupMenuEx(menu, Win32.TPM_RETURNCMD | Win32.TPM_RIGHTBUTTON | Win32.TPM_NONOTIFY, x, y, _hwnd, 0);
            Win32.PostMessage(_hwnd, Win32.WM_NULL, 0, 0);

            if (command > 0 && command <= items.Count)
            {
                items[command - 1].Action?.Invoke();
            }
        }
        finally
        {
            Win32.DestroyMenu(menu);
        }
    }

    private nint HandleMessage(nint hWnd, uint msg, nint wParam, nint lParam)
    {
        if (msg == CallbackMessage)
        {
            var notification = (uint)Win32.LoWord(lParam);
            switch (notification)
            {
                case Win32.WM_CONTEXTMENU:
                case Win32.WM_RBUTTONUP:
                    ShowMenu(Win32.LoWord(wParam), Win32.HiWord(wParam));
                    break;
                case Win32.NIN_SELECT:
                case Win32.NIN_KEYSELECT:
                case Win32.WM_LBUTTONUP:
                    Invoked?.Invoke(this, EventArgs.Empty);
                    break;
            }

            return 0;
        }

        if (msg == _taskbarCreatedMessage && _taskbarCreatedMessage != 0)
        {
            // Explorer restarted: the icon is gone and must be added again.
            AddIcon();
            return 0;
        }

        return Win32.DefWindowProc(hWnd, msg, wParam, lParam);
    }

    [UnmanagedCallersOnly]
    private static nint WndProc(nint hWnd, uint msg, nint wParam, nint lParam)
    {
        try
        {
            var instance = s_instance;
            if (instance is not null && (instance._hwnd == hWnd || instance._hwnd == 0))
            {
                return instance.HandleMessage(hWnd, msg, wParam, lParam);
            }
        }
        catch
        {
            // Never let an exception cross the native boundary.
        }

        return Win32.DefWindowProc(hWnd, msg, wParam, lParam);
    }
}
