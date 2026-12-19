using Microsoft.Extensions.Logging;
using Microsoft.UI.Dispatching;
using Qrionic.CalendarWidget.Core.Security;
using Qrionic.CalendarWidget.Core.Settings;
using Qrionic.CalendarWidget.Core.Sync;

namespace Qrionic.CalendarWidget.App.Services;

/// <summary>
/// Owns the live <see cref="AppSettings"/>. All mutations go through <see cref="Update"/> on the
/// UI thread; saving is debounced so sliders and window moves do not hammer the disk.
/// </summary>
internal sealed class SettingsService : IDisposable
{
    private readonly SettingsStore _store;
    private readonly ISecretProtector _protector;
    private readonly ILogger _logger;
    private readonly DispatcherQueueTimer _saveTimer;
    private bool _dirty;

    public SettingsService(SettingsStore store, ISecretProtector protector, DispatcherQueue dispatcher, ILogger<SettingsService> logger)
    {
        _store = store;
        _protector = protector;
        _logger = logger;

        var result = store.Load();
        Current = result.Settings;
        WasReset = result.WasReset;
        IsFirstRun = !File.Exists(store.FilePath);
        foreach (var fix in result.Fixes)
        {
            _logger.LogInformation("Settings repaired: {Fix}", fix);
        }

        _saveTimer = dispatcher.CreateTimer();
        _saveTimer.Interval = TimeSpan.FromMilliseconds(500);
        _saveTimer.IsRepeating = false;
        _saveTimer.Tick += (_, _) => Flush();
    }

    /// <summary>Raised on the UI thread after a user-visible setting changed.</summary>
    public event EventHandler? Changed;

    public AppSettings Current { get; }

    public bool WasReset { get; }

    public bool IsFirstRun { get; }

    public string SettingsDirectory => _store.Directory;

    public void Update(Action<AppSettings> mutate)
    {
        mutate(Current);
        SettingsNormalizer.Normalize(Current);
        ScheduleSave();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Window geometry changes are saved but do not notify listeners.</summary>
    public void UpdatePlacement(WindowPlacement placement)
    {
        Current.Window = placement;
        ScheduleSave();
    }

    public void Flush()
    {
        _saveTimer.Stop();
        if (!_dirty)
        {
            return;
        }

        try
        {
            _store.Save(Current);
            _dirty = false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogError(ex, "Saving settings failed.");
        }
    }

    /// <summary>Stores a calendar URL encrypted. The clear-text URL is never written to disk.</summary>
    public string ProtectUrl(Uri url) => _protector.Protect(url.AbsoluteUri);

    /// <summary>Stores the AI key encrypted, or removes it (null). The clear-text key is never written to disk.</summary>
    public void SetAiKey(string? key)
    {
        var protectedKey = string.IsNullOrEmpty(key) ? null : _protector.Protect(key);
        Update(s => s.Ai.ProtectedApiKey = protectedKey);
    }

    /// <summary>Decrypts a stored URL; <c>null</c> if it is missing or unreadable on this machine.</summary>
    public Uri? TryGetUrl(CalendarSourceSettings source, out bool unreadable)
    {
        unreadable = false;
        if (string.IsNullOrEmpty(source.ProtectedUrl))
        {
            return null;
        }

        try
        {
            var text = _protector.Unprotect(source.ProtectedUrl);
            var validation = IcsUrlValidator.Validate(text);
            if (validation.IsValid)
            {
                return validation.Url;
            }

            unreadable = true;
            return null;
        }
        catch (SecretUnavailableException)
        {
            unreadable = true;
            return null;
        }
    }

    /// <summary>Runtime definitions for the sync engine (with decrypted URLs, memory only).</summary>
    public IReadOnlyList<SourceDefinition> BuildSourceDefinitions() =>
        Current.Sources.Select(s =>
        {
            var url = TryGetUrl(s, out var unreadable);
            return new SourceDefinition(s.Id, s.Name, s.Color, s.Enabled, url, unreadable);
        }).ToList();

    public void Dispose()
    {
        Flush();
    }

    private void ScheduleSave()
    {
        _dirty = true;
        _saveTimer.Stop();
        _saveTimer.Start();
    }
}
