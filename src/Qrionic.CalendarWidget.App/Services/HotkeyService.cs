using Microsoft.Extensions.Logging;
using Qrionic.CalendarWidget.App.Interop;
using Qrionic.CalendarWidget.Core.Input;

namespace Qrionic.CalendarWidget.App.Services;

internal enum HotkeyStatus
{
    /// <summary>No shortcut set.</summary>
    Off,

    /// <summary>Registered and working.</summary>
    Active,

    /// <summary>Another program (or Windows) already uses the combination.</summary>
    InUse,
}

/// <summary>Keeps the global shortcut from the settings registered and reports whether that worked.</summary>
internal sealed class HotkeyService : IDisposable
{
    private readonly HotkeyListener _listener;
    private readonly ILogger<HotkeyService> _logger;
    private string? _applied;
    private bool _suspended;

    public HotkeyService(HotkeyListener listener, ILogger<HotkeyService> logger)
    {
        _listener = listener;
        _logger = logger;
        _listener.Pressed += (_, _) => Pressed?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? Pressed;

    public event EventHandler? StatusChanged;

    public HotkeyStatus Status { get; private set; } = HotkeyStatus.Off;

    /// <summary>Registers the shortcut from the settings (stored text, empty for none).</summary>
    public void Apply(string setting)
    {
        if (string.Equals(setting, _applied, StringComparison.Ordinal))
        {
            return;
        }

        _applied = setting;
        if (!_suspended)
        {
            Register();
        }
    }

    /// <summary>Releases the shortcut while the user records a new one, so pressing it does not trigger the widget.</summary>
    public void Suspend()
    {
        _suspended = true;
        _listener.Unregister();
    }

    public void Resume()
    {
        _suspended = false;
        Register();
    }

    public void Dispose() => _listener.Dispose();

    private void Register()
    {
        HotkeyStatus status;
        if (!Hotkey.TryParse(_applied, out var hotkey))
        {
            _listener.Unregister();
            status = HotkeyStatus.Off;
        }
        else if (_listener.Register(hotkey))
        {
            status = HotkeyStatus.Active;
        }
        else
        {
            status = HotkeyStatus.InUse;
            _logger.LogWarning("Shortcut {Hotkey} is already used by another program.", hotkey);
        }

        if (status != Status)
        {
            Status = status;
            StatusChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
