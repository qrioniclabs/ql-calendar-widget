using System.Globalization;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Qrionic.CalendarWidget.App.Interop;
using Qrionic.CalendarWidget.App.Services;
using Qrionic.CalendarWidget.App.Theming;
using Qrionic.CalendarWidget.App.ViewModels;
using Qrionic.CalendarWidget.App.Views;
using Qrionic.CalendarWidget.Core.Formatting;
using Qrionic.CalendarWidget.Core.Localization;
using Qrionic.CalendarWidget.Core.Logging;
using Qrionic.CalendarWidget.Core.Security;
using Qrionic.CalendarWidget.Core.Settings;
using Qrionic.CalendarWidget.Core.Sync;
using Qrionic.CalendarWidget.Core.Theming;

namespace Qrionic.CalendarWidget.App;

/// <summary>
/// Composition root. Wires services by hand (the object graph is small and explicit wiring keeps
/// start-up fast and transparent), owns the widget window, the tray icon and the settings window.
/// </summary>
public partial class App : Application
{
    private readonly SingleInstance _instance;
    private readonly bool _startedByAutostart;
    private readonly bool _demo;
    private readonly bool _raiseOnStart;
    private readonly CultureInfo _systemCulture = CultureInfo.CurrentCulture;

    private ILoggerFactory _loggerFactory = null!;
    private ILogger _logger = null!;
    private SettingsService _settings = null!;
    private CalendarSyncService _sync = null!;
    private HttpClient _http = null!;
    private DisplayFormatter _formatter = null!;
    private WidgetViewModel _widgetViewModel = null!;
    private WidgetWindow _widget = null!;
    private TrayIcon? _tray;
    private HotkeyService _hotkeys = null!;
    private UpdateService _updates = null!;
    private ReminderService _reminders = null!;
    private SettingsWindow? _settingsWindow;
    private ThemeApplier _themeApplier = null!;
    private ThemeLibrary _themeLibrary = null!;
    private string _themesDirectory = string.Empty;
    private string _appliedVisualTheme = string.Empty;
    private DispatcherQueue _dispatcher = null!;
    private string _lastLanguage = string.Empty;
    private bool _exiting;
    private bool _confirmingExit;

    internal App(SingleInstance instance, string[] args)
    {
        _instance = instance;
        _startedByAutostart = args.Contains("--autostart", StringComparer.OrdinalIgnoreCase);
        _demo = args.Contains("--demo", StringComparer.OrdinalIgnoreCase);
        _raiseOnStart = args.Contains("--raise", StringComparer.OrdinalIgnoreCase);
        InitializeComponent();
        UnhandledException += OnUnhandledException;
    }

    public static new App Current => (App)Application.Current;

    public Localizer Localizer { get; private set; } = null!;

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _dispatcher = DispatcherQueue.GetForCurrentThread();
        AppTheme.Initialize(_dispatcher);
        DispatcherShutdownMode = DispatcherShutdownMode.OnExplicitShutdown;

        var fileLogger = new FileLoggerProvider(AppInfo.LogDirectory);
        _loggerFactory = LoggerFactory.Create(b => b.AddProvider(fileLogger).AddDebug().SetMinimumLevel(LogLevel.Information));
        _logger = _loggerFactory.CreateLogger<App>();
        _logger.LogInformation("{Product} {Version} starting (autostart: {Autostart}).", AppInfo.ProductName, AppInfo.Version, _startedByAutostart);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => _logger.LogCritical(e.ExceptionObject as Exception, "Fatal unhandled exception.");
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            _logger.LogError(e.Exception, "Unobserved task exception.");
            e.SetObserved();
        };

        var protector = new DpapiSecretProtector();
        var settingsDirectory = _demo ? DemoMode.Directory : AppInfo.RoamingDirectory;
        var cacheDirectory = _demo ? Path.Combine(DemoMode.Directory, "cache") : AppInfo.CacheDirectory;
        _settings = new SettingsService(new SettingsStore(settingsDirectory, _loggerFactory.CreateLogger<SettingsStore>()),
            protector, _dispatcher, _loggerFactory.CreateLogger<SettingsService>());
        if (_demo && _settings.Current.Sources.Count == 0)
        {
            _settings.Update(s =>
            {
                s.Sources.Add(new CalendarSourceSettings { Name = "Personal", Color = "#10B981", ProtectedUrl = _settings.ProtectUrl(new Uri(DemoMode.PersonalUrl)) });
                s.Sources.Add(new CalendarSourceSettings { Name = "Work", Color = "#3B82F6", ProtectedUrl = _settings.ProtectUrl(new Uri(DemoMode.WorkUrl)) });
            });
        }

        Localizer = new Localizer(_settings.Current.Language, CultureInfo.CurrentUICulture);
        DemoMode.Language = Localizer.Culture.TwoLetterISOLanguageName;
        _lastLanguage = Localizer.Culture.Name;
        _formatter = CreateFormatter();

        _http = _demo ? DemoMode.CreateClient() : IcsFetcher.CreateDefaultClient(AppInfo.UserAgent);
        _sync = new CalendarSyncService(
            new IcsFetcher(_http, logger: _loggerFactory.CreateLogger<IcsFetcher>()),
            new CalendarCache(cacheDirectory, protector, _loggerFactory.CreateLogger<CalendarCache>()),
            logger: _loggerFactory.CreateLogger<CalendarSyncService>());

        // Updates only for the installed app, never in demo mode.
        _updates = new UpdateService(_loggerFactory.CreateLogger<UpdateService>(), () => _settings.Current.CheckForUpdates, enabled: !_demo);
        _updates.ExitRequested += (_, _) => _dispatcher.TryEnqueue(Exit);

        // The visual theme goes into the resources before any view reads them.
        _themesDirectory = Path.Combine(settingsDirectory, "themes");
        _themeApplier = new ThemeApplier(Resources);
        _themeLibrary = ThemeLibrary.Load(_themesDirectory, _loggerFactory.CreateLogger<ThemeLibrary>());
        ApplyVisualTheme();

        _widgetViewModel = new WidgetViewModel(_sync, _settings, Localizer, () => _formatter, _dispatcher, _loggerFactory.CreateLogger<WidgetViewModel>());
        _widgetViewModel.SettingsRequested += (_, _) => OpenSettings();
        _widgetViewModel.ExitRequested += (_, _) => RequestExit();
        _widget = new WidgetWindow(_widgetViewModel, _settings, Localizer);
        _widget.ApplySettings();
        _widget.Activate();

        _reminders = new ReminderService(_sync, _settings, Localizer, () => _formatter, _dispatcher,
            _demo ? DemoMode.Directory : AppInfo.LocalDirectory, _loggerFactory.CreateLogger<ReminderService>());
        _reminders.OpenRequested += (_, _) => _widget.ShowTemporarily();

        _hotkeys = new HotkeyService(new HotkeyListener(_widget.Handle), _loggerFactory.CreateLogger<HotkeyService>());
        _hotkeys.Pressed += (_, _) => _widget.ToggleFromShortcut();
        _hotkeys.Apply(_settings.Current.Hotkey);

        UpdateTray();
        _settings.Changed += OnSettingsChanged;
        _instance.ListenForActivation(() => _dispatcher.TryEnqueue(() => OpenSettings()));

        _sync.Configure(_settings.BuildSourceDefinitions(), TimeSpan.FromMinutes(_settings.Current.RefreshMinutes));
        _widgetViewModel.Start();
        _sync.Start();
        _updates.Start();
        _reminders.Start();

        if (!_demo)
        {
            // Never let a demo/dev run redirect the user's autostart entry to itself.
            TryRepairAutostart();
        }

        if (_settings.WasReset)
        {
            _logger.LogWarning("Settings were reset or restored from backup.");
        }

        if (_settings.Current.Sources.Count == 0 && !_startedByAutostart)
        {
            OpenSettings("calendars");
        }

        if (_raiseOnStart)
        {
            _widget.KeepToolbarVisible = true;
            _widget.ShowTemporarily();
        }
    }

    internal void OpenSettings(string? page = null)
    {
        if (_settingsWindow is not null)
        {
            if (page is not null)
            {
                _settingsWindow.ShowPage(page);
            }

            _settingsWindow.BringToFront();
            return;
        }

        // New or edited theme files show up whenever the settings window opens.
        _themeLibrary = ThemeLibrary.Load(_themesDirectory, _loggerFactory.CreateLogger<ThemeLibrary>());
        if (_settings.Current.VisualTheme.StartsWith(ThemeLibrary.UserPrefix, StringComparison.OrdinalIgnoreCase))
        {
            ApplyVisualTheme();
            _widgetViewModel.ReloadVisuals();
            _widget.ApplySettings();
        }

        var viewModel = new SettingsViewModel(_settings, _sync, _updates, _reminders, _hotkeys, _themeLibrary, _themesDirectory, Localizer, () => _formatter, _dispatcher);
        _settingsWindow = new SettingsWindow(viewModel, _settings, Localizer, page);
        _settingsWindow.ShowWidgetRequested += (_, _) => _widget.ShowTemporarily();
        _settingsWindow.Closed += (s, _) =>
        {
            if (ReferenceEquals(_settingsWindow, s))
            {
                _settingsWindow = null;
            }
        };
        _settingsWindow.Activate();
        _settingsWindow.BringToFront();
    }

    private DisplayFormatter CreateFormatter() =>
        new(DisplayFormatter.ResolveFormatCulture(_settings.Current.FormatCulture, _systemCulture), _settings.Current.ClockFormat, Localizer);

    private void OnSettingsChanged(object? sender, EventArgs e)
    {
        var s = _settings.Current;
        Localizer.SetLanguage(s.Language);
        _formatter = CreateFormatter();
        if (!string.Equals(s.VisualTheme, _appliedVisualTheme, StringComparison.Ordinal))
        {
            ApplyVisualTheme();
            _widgetViewModel.ReloadVisuals();
        }

        _widget.ApplySettings();
        _settingsWindow?.ApplySettings();
        _sync.Configure(_settings.BuildSourceDefinitions(), TimeSpan.FromMinutes(s.RefreshMinutes));
        _reminders.Refresh();
        _hotkeys.Apply(s.Hotkey);
        UpdateTray();

        if (Localizer.Culture.Name != _lastLanguage)
        {
            _lastLanguage = Localizer.Culture.Name;
            ReopenSettingsForLanguage();
        }
    }

    private void ApplyVisualTheme()
    {
        var id = _settings.Current.VisualTheme;
        var theme = _themeLibrary.Find(id);
        if (theme is null && id != ThemeLibrary.DefaultId)
        {
            _logger.LogWarning("Visual theme {Id} not found; using the standard theme.", id);
        }

        _themeApplier.Apply(theme);
        _appliedVisualTheme = id;
    }

    /// <summary>Static texts are resolved when a view is built, so the settings window is rebuilt.</summary>
    private void ReopenSettingsForLanguage()
    {
        if (_settingsWindow is not { } old)
        {
            return;
        }

        var page = old.CurrentPage;
        _dispatcher.TryEnqueue(() =>
        {
            _settingsWindow = null;
            OpenSettings(page);
            old.Close();
        });
    }

    /// <summary>Shows or removes the tray icon according to the settings.</summary>
    private void UpdateTray()
    {
        if (!_settings.Current.ShowTrayIcon)
        {
            _tray?.Dispose();
            _tray = null;
            return;
        }

        if (_tray is not null)
        {
            return;
        }

        try
        {
            _tray = new TrayIcon(AppInfo.IconPath, AppInfo.ProductName)
            {
                MenuFactory = BuildTrayMenu,
            };
            _tray.Invoked += (_, _) => _widget.ShowTemporarily();
        }
        catch (Exception ex)
        {
            // The widget stays usable via its toolbar even without a tray icon.
            _logger.LogError(ex, "Creating the tray icon failed.");
        }
    }

    private IReadOnlyList<TrayMenuItem> BuildTrayMenu()
    {
        var locked = _settings.Current.Locked;
        var autostart = Autostart.IsEnabled();
        List<TrayMenuItem> update = _updates.State == UpdateState.ReadyToRestart
            ? [new(Localizer.Format("Tray_RestartToUpdate", _updates.PendingVersion ?? string.Empty), _updates.RestartToApply), TrayMenuItem.Separator]
            : [];
        return
        [
            .. update,
            new(Localizer["Tray_ShowWidget"], () => _widget.ShowTemporarily()),
            new(Localizer["Tray_Refresh"], () => _sync.RequestRefresh()),
            new(Localizer["Tray_Settings"], () => OpenSettings()),
            TrayMenuItem.Separator,
            new(Localizer["Tray_Lock"], () => _settings.Update(s => s.Locked = !locked), IsChecked: locked),
            new(Localizer["Tray_Autostart"], () => SafeSetAutostart(!autostart), IsChecked: autostart),
            TrayMenuItem.Separator,
            new(Localizer["Tray_Exit"], RequestExit),
        ];
    }

    private void SafeSetAutostart(bool enabled)
    {
        try
        {
            Autostart.SetEnabled(enabled);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            _logger.LogWarning(ex, "Changing autostart failed.");
        }
    }

    private void TryRepairAutostart()
    {
        try
        {
            Autostart.RepairIfMoved();
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            _logger.LogWarning(ex, "Checking autostart entry failed.");
        }
    }

    /// <summary>Quit chosen by the user (toolbar, widget menu, tray): ask briefly first.</summary>
    private async void RequestExit()
    {
        if (_confirmingExit || _exiting)
        {
            return;
        }

        _confirmingExit = true;
        try
        {
            if (await _widget.ConfirmExitAsync())
            {
                Exit();
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Exit confirmation failed.");
        }
        finally
        {
            _confirmingExit = false;
        }
    }

    /// <summary>Quits without asking (also used by the updater to restart).</summary>
    private new void Exit()
    {
        if (_exiting)
        {
            return;
        }

        _exiting = true;
        _logger.LogInformation("Exiting.");
        try
        {
            _widgetViewModel.Dispose();
            _settingsWindow?.Close();
            _widget.CloseForExit();
            _settings.Dispose();
            _hotkeys.Dispose();
            _tray?.Dispose();
            _updates.Dispose();
            _reminders.Dispose();

            // Stop the sync loop; never block the UI thread for long on shutdown.
            Task.Run(async () => await _sync.DisposeAsync()).Wait(TimeSpan.FromSeconds(3));
            _http.Dispose();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during shutdown.");
        }
        finally
        {
            _loggerFactory.Dispose();
            base.Exit();
        }
    }

    private void OnUnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        // A desktop widget should survive a glitch in one view rather than disappear.
        // Message deliberately not logged: it may contain URLs or event text.
        _logger?.LogError(e.Exception, "Unhandled UI exception.");
        e.Handled = true;
    }
}
