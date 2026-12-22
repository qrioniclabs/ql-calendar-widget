using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Media;
using Qrionic.CalendarWidget.App.Services;
using Qrionic.CalendarWidget.Core.Formatting;
using Qrionic.CalendarWidget.Core.Input;
using Qrionic.CalendarWidget.Core.Links;
using Qrionic.CalendarWidget.Core.Localization;
using Qrionic.CalendarWidget.Core.Security;
using Qrionic.CalendarWidget.Core.Settings;
using Qrionic.CalendarWidget.Core.Sync;
using Qrionic.CalendarWidget.Core.Theming;

namespace Qrionic.CalendarWidget.App.ViewModels;

/// <summary>A selectable option in a ComboBox.</summary>
public sealed record OptionItem(string Value, string Display)
{
    public override string ToString() => Display;
}

/// <summary>One calendar row in the settings.</summary>
public sealed partial class SourceItemViewModel : ObservableObject
{
    private readonly SettingsViewModel _owner;
    private bool _suppress;

    internal SourceItemViewModel(SettingsViewModel owner, CalendarSourceSettings source)
    {
        _owner = owner;
        Id = source.Id;
        Update(source, null, string.Empty);
    }

    public Guid Id { get; }

    [ObservableProperty]
    public partial string Name { get; set; } = string.Empty;

    [ObservableProperty]
    public partial SolidColorBrush ColorBrush { get; set; } = new(Microsoft.UI.Colors.SteelBlue);

    [ObservableProperty]
    public partial string Address { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string StatusText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsError { get; set; }

    [ObservableProperty]
    public partial bool IsEnabled { get; set; }

    internal void Update(CalendarSourceSettings source, Uri? url, string status, bool isError = false)
    {
        _suppress = true;
        Name = source.Name;
        ColorBrush = new SolidColorBrush(EventItemViewModel.ToColor(source.Color));
        Address = Redaction.ForDisplay(url);
        IsEnabled = source.Enabled;
        StatusText = status;
        IsError = isError;
        _suppress = false;
    }

    partial void OnIsEnabledChanged(bool value)
    {
        if (!_suppress)
        {
            _owner.SetSourceEnabled(Id, value);
        }
    }
}

/// <summary>
/// Backing state of the settings window. Every property writes straight through to
/// <see cref="SettingsService"/>, so changes apply live (no "OK/Apply" needed).
/// </summary>
public sealed partial class SettingsViewModel : ObservableObject, IDisposable
{
    private static readonly string[] FormatCultures = ["de-DE", "de-AT", "de-CH", "en-US", "en-GB", "fr-FR", "es-ES", "it-IT", "nl-NL"];

    private readonly SettingsService _settings;
    private readonly CalendarSyncService _sync;
    private readonly UpdateService _updates;
    private readonly HotkeyService _hotkeys;
    private readonly ReminderService _reminders;
    private readonly Localizer _loc;
    private readonly Func<DisplayFormatter> _formatter;
    private readonly DispatcherQueue _dispatcher;
    private readonly string _themesDirectory;
    private bool _loading;

    internal SettingsViewModel(SettingsService settings, CalendarSyncService sync, UpdateService updates, ReminderService reminders,
        HotkeyService hotkeys, ThemeLibrary themes, string themesDirectory, Localizer loc, Func<DisplayFormatter> formatter, DispatcherQueue dispatcher)
    {
        _hotkeys = hotkeys;
        _themesDirectory = themesDirectory;
        _reminders = reminders;
        _settings = settings;
        _sync = sync;
        _loc = loc;
        _formatter = formatter;
        _dispatcher = dispatcher;
        _updates = updates;

        LanguageOptions =
        [
            new(LanguageSetting.System, loc["Common_System"]),
            new("en", "English"),
            new("de", "Deutsch"),
            new("fr", "Français"),
        ];

        var systemCulture = CultureInfo.CurrentCulture;
        FormatOptions = [new(LanguageSetting.System, $"{loc["Common_System"]} ({systemCulture.NativeName})")];
        foreach (var name in FormatCultures)
        {
            FormatOptions.Add(new(name, CultureInfo.GetCultureInfo(name).NativeName));
        }

        ClockOptions =
        [
            new(nameof(ClockFormat.System), loc["Clock_System"]),
            new(nameof(ClockFormat.H24), loc["Clock_H24"]),
            new(nameof(ClockFormat.H12), loc["Clock_H12"]),
        ];

        ThemeOptions =
        [
            new(nameof(ThemeMode.System), loc["Theme_System"]),
            new(nameof(ThemeMode.Light), loc["Theme_Light"]),
            new(nameof(ThemeMode.Dark), loc["Theme_Dark"]),
        ];

        StyleOptions = [new(ThemeLibrary.DefaultId, loc["Style_Default"])];
        StyleOptions.AddRange(themes.Themes.Select(t => new OptionItem(t.Id, t.Name)));

        ProgressOptions =
        [
            new(nameof(ProgressStyle.Stripe), loc["Progress_Stripe"]),
            new(nameof(ProgressStyle.Fill), loc["Progress_Fill"]),
            new(nameof(ProgressStyle.Off), loc["Progress_Off"]),
        ];

        LoadFromSettings();
        _sync.SnapshotChanged += OnSnapshotChanged;
        _updates.StateChanged += OnUpdateStateChanged;
        _hotkeys.StatusChanged += OnHotkeyStatusChanged;
        UpdateUpdateTexts();
        RefreshHotkey();
    }

    public ObservableCollection<SourceItemViewModel> Sources { get; } = [];

    public List<OptionItem> LanguageOptions { get; }

    public List<OptionItem> FormatOptions { get; }

    public List<OptionItem> ClockOptions { get; }

    public List<OptionItem> ThemeOptions { get; }

    /// <summary>Visual themes: standard, built-in, then the user's theme files.</summary>
    public List<OptionItem> StyleOptions { get; }

    public List<OptionItem> ProgressOptions { get; }

    [ObservableProperty]
    public partial object? SelectedStyle { get; set; }

    [ObservableProperty]
    public partial object? SelectedProgress { get; set; }

    partial void OnSelectedStyleChanged(object? value)
    {
        if (value is OptionItem option)
        {
            Apply(s => s.VisualTheme = option.Value);
        }
    }

    partial void OnSelectedProgressChanged(object? value)
    {
        if (value is OptionItem option && Enum.TryParse<ProgressStyle>(option.Value, out var style))
        {
            Apply(s => s.ProgressStyle = style);
        }
    }

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void OpenThemesFolder()
    {
        try
        {
            ThemeLibrary.PrepareFolder(_themesDirectory);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Explorer still opens what exists.
        }

        AppInfo.OpenInExplorer(_themesDirectory);
    }

    public string VersionText => _loc.Format("About_Version", AppInfo.Version);


    /// <summary>"Vibecoded with Claude Opus 5.5 and 123.4 million tokens." Open about AI authorship.</summary>
    public string MadeWithText
    {
        get
        {
            var models = TokenStats.Models.Count == 0 ? "Claude" : string.Join(", ", TokenStats.Models);
            return TokenStats.TotalTokens is { } tokens
                ? _loc.Format("About_Vibecoded", models, (tokens / 1_000_000d).ToString("0.0", _loc.Culture))
                : _loc.Format("About_VibecodedNoTokens", models);
        }
    }

    [ObservableProperty]
    public partial bool HasNoSources { get; set; }

    [ObservableProperty]
    public partial object? SelectedLanguage { get; set; }

    [ObservableProperty]
    public partial object? SelectedFormat { get; set; }

    [ObservableProperty]
    public partial object? SelectedClock { get; set; }

    [ObservableProperty]
    public partial object? SelectedTheme { get; set; }

    [ObservableProperty]
    public partial double GlassPercent { get; set; }

    [ObservableProperty]
    public partial double FontPercent { get; set; }

    [ObservableProperty]
    public partial double DaysAhead { get; set; }

    [ObservableProperty]
    public partial double RefreshMinutes { get; set; }

    [ObservableProperty]
    public partial bool ShowPastEvents { get; set; }

    [ObservableProperty]
    public partial bool Autostart { get; set; }

    [ObservableProperty]
    public partial string FormatPreview { get; set; } = string.Empty;

    internal SettingsService Settings => _settings;

    internal CalendarSyncService Sync => _sync;

    public void Dispose()
    {
        _sync.SnapshotChanged -= OnSnapshotChanged;
        _updates.StateChanged -= OnUpdateStateChanged;
        _hotkeys.StatusChanged -= OnHotkeyStatusChanged;
        StopHotkeyRecording();
    }

    // --- Global shortcut ---

    [ObservableProperty]
    public partial string HotkeyText { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasHotkeyMessage))]
    public partial string HotkeyMessage { get; set; } = string.Empty;

    public bool HasHotkeyMessage => HotkeyMessage.Length > 0;

    [ObservableProperty]
    public partial bool IsRecordingHotkey { get; set; }

    private HotkeyNames HotkeyNames => new(_loc["Key_Ctrl"], _loc["Key_Alt"], _loc["Key_Shift"], _loc["Key_Win"]);

    /// <summary>Waits for the user to press a combination; the current shortcut is released meanwhile.</summary>
    internal void StartHotkeyRecording()
    {
        if (IsRecordingHotkey)
        {
            return;
        }

        _hotkeys.Suspend();
        IsRecordingHotkey = true;
        HotkeyText = _loc["Hotkey_Recording"];
        HotkeyMessage = string.Empty;
    }

    internal void StopHotkeyRecording()
    {
        if (!IsRecordingHotkey)
        {
            return;
        }

        IsRecordingHotkey = false;
        _hotkeys.Resume();
        RefreshHotkey();
    }

    /// <summary>A combination was pressed while recording.</summary>
    internal void RecordHotkey(Hotkey hotkey)
    {
        if (!hotkey.IsValid)
        {
            HotkeyMessage = _loc["Hotkey_NeedsModifier"];
            return;
        }

        _settings.Update(s => s.Hotkey = hotkey.ToString());
        StopHotkeyRecording();
    }

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void ClearHotkey() => SetHotkey(string.Empty);

    private void SetHotkey(string text)
    {
        StopHotkeyRecording();
        _settings.Update(s => s.Hotkey = text);
        RefreshHotkey();
    }

    private void OnHotkeyStatusChanged(object? sender, EventArgs e) => _dispatcher.TryEnqueue(RefreshHotkey);

    private void RefreshHotkey()
    {
        if (IsRecordingHotkey)
        {
            return;
        }

        HotkeyText = Hotkey.TryParse(_settings.Current.Hotkey, out var hotkey) ? hotkey.Format(HotkeyNames) : _loc["Hotkey_None"];
        HotkeyMessage = _hotkeys.Status == HotkeyStatus.InUse ? _loc["Hotkey_InUse"] : string.Empty;
    }

    // --- AI assistant (access only; nothing is sent yet) ---

    /// <summary>False while the assistant is only planned: the page is shown, but greyed out.</summary>
    public bool IsAiReady { get; } = PlannedFeatures.AiAssistantReady;

    public bool IsAiPlanned => !IsAiReady;

    public double AiPageOpacity => IsAiReady ? 1 : 0.6;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AreAiFieldsEnabled))]
    public partial bool AiEnabled { get; set; }

    public bool AreAiFieldsEnabled => IsAiReady && AiEnabled;

    [ObservableProperty]
    public partial string AiEndpoint { get; set; } = string.Empty;

    /// <summary>Why the entered address was not saved; empty when it is fine.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAiEndpointError))]
    public partial string AiEndpointError { get; set; } = string.Empty;

    public bool HasAiEndpointError => AiEndpointError.Length > 0;

    [ObservableProperty]
    public partial string AiModel { get; set; } = string.Empty;

    /// <summary>A key is stored. The key itself never comes back into the UI.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AiKeyPlaceholder))]
    public partial bool HasAiKey { get; set; }

    public string AiKeyPlaceholder => HasAiKey ? _loc["Ai_KeySaved"] : string.Empty;

    partial void OnAiEnabledChanged(bool value) => Apply(s => s.Ai.Enabled = value);

    partial void OnAiEndpointChanged(string value)
    {
        var text = value.Trim();
        var result = AiEndpointValidator.Validate(text);
        AiEndpointError = text.Length == 0 || result.IsValid ? string.Empty : _loc["UrlError_" + result.Error];
        if (!HasAiEndpointError)
        {
            Apply(s => s.Ai.Endpoint = text);
        }
    }

    partial void OnAiModelChanged(string value) => Apply(s => s.Ai.Model = value);

    internal void SaveAiKey(string key)
    {
        var trimmed = key.Trim();
        if (trimmed.Length > 0)
        {
            _settings.SetAiKey(trimmed);
            HasAiKey = true;
        }
    }

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void RemoveAiKey()
    {
        _settings.SetAiKey(null);
        HasAiKey = false;
    }

    // --- Updates ---

    private readonly Uri? _repository = AppInfo.RepositoryUrl;

    public bool HasRepository => _repository is not null;

    private readonly Uri? _payPal = AppInfo.PayPalUrl;
    private readonly Uri? _koFi = AppInfo.KoFiUrl;

    public bool HasPayPal => _payPal is not null;

    public bool HasKoFi => _koFi is not null;

    /// <summary>The "Support" card appears once at least one link is set.</summary>
    public bool HasSupportLinks => HasPayPal || HasKoFi;

    public bool UpdatesSupported => _updates.IsSupported;

    [ObservableProperty]
    public partial string UpdateStatusText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool CanCheckForUpdates { get; set; }

    [ObservableProperty]
    public partial bool IsUpdateReady { get; set; }

    [ObservableProperty]
    public partial bool AutoCheckUpdates { get; set; }

    partial void OnAutoCheckUpdatesChanged(bool value) => Apply(s => s.CheckForUpdates = value);

    [ObservableProperty]
    public partial bool ShowTrayIcon { get; set; }

    partial void OnShowTrayIconChanged(bool value) => Apply(s => s.ShowTrayIcon = value);

    [ObservableProperty]
    public partial bool RemindersEnabled { get; set; }

    partial void OnRemindersEnabledChanged(bool value) => Apply(s => s.RemindersEnabled = value);

    /// <summary>Minutes before; empty (NaN) or 0 means no default reminder.</summary>
    [ObservableProperty]
    public partial double DefaultReminderMinutes { get; set; }

    partial void OnDefaultReminderMinutesChanged(double value) =>
        Apply(s => s.DefaultReminderMinutes = double.IsFinite(value) ? (int)Math.Clamp(Math.Round(value), 0, Core.Reminders.ReminderPlanner.MaxDefaultMinutes) : 0);

    /// <summary>Windows blocks notifications of this app (Focus/Do not disturb does not count).</summary>
    [ObservableProperty]
    public partial bool NotificationsBlocked { get; set; }

    /// <summary>Reads the Windows notification setting again (it can change while settings are open).</summary>
    public void RefreshNotificationState() => NotificationsBlocked = !_reminders.NotificationsAllowed;

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void ShowTestReminder()
    {
        RefreshNotificationState();
        _reminders.ShowTest();
    }

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private static void OpenNotificationSettings() => AppInfo.OpenNotificationSettings();

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private Task CheckForUpdatesAsync() => _updates.CheckAsync(userInitiated: true);

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void RestartToUpdate() => _updates.RestartToApply();

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void OpenRepository() => AppInfo.TryOpenWebLink(_repository);

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void OpenWebsite() => AppInfo.TryOpenWebLink(WebsiteLinks.Home(_loc.Culture));

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void OpenHelp() => AppInfo.TryOpenWebLink(WebsiteLinks.Help(_loc.Culture));

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void OpenPayPal() => AppInfo.TryOpenWebLink(_payPal);

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void OpenKoFi() => AppInfo.TryOpenWebLink(_koFi);

    private void OnUpdateStateChanged(object? sender, EventArgs e) => _dispatcher.TryEnqueue(UpdateUpdateTexts);

    private void UpdateUpdateTexts()
    {
        var state = _updates.State;
        var version = _updates.PendingVersion ?? string.Empty;
        UpdateStatusText = state switch
        {
            UpdateState.Unsupported => _loc["Updates_NotInstalled"],
            UpdateState.Checking => _loc["Updates_Checking"],
            UpdateState.UpToDate => _loc["Updates_UpToDate"],
            UpdateState.Downloading => _loc.Format("Updates_Downloading", version, _updates.Progress),
            UpdateState.ReadyToRestart => _loc.Format("Updates_Ready", version),
            UpdateState.Failed => _loc["Updates_Failed"],
            _ => string.Empty,
        };
        CanCheckForUpdates = state is UpdateState.Idle or UpdateState.UpToDate or UpdateState.Failed;
        IsUpdateReady = state == UpdateState.ReadyToRestart;
    }

    /// <summary>Adds or edits a calendar. <paramref name="newUrl"/> <c>null</c> keeps the existing address.</summary>
    internal void SaveSource(Guid? id, string name, string color, Uri? newUrl)
    {
        _settings.Update(s =>
        {
            var source = id is { } existingId ? s.Sources.FirstOrDefault(x => x.Id == existingId) : null;
            if (source is null)
            {
                source = new CalendarSourceSettings();
                s.Sources.Add(source);
            }

            source.Name = name;
            source.Color = color;
            if (newUrl is not null)
            {
                source.ProtectedUrl = _settings.ProtectUrl(newUrl);
            }
        });
        RebuildSources();
    }

    internal void RemoveSource(Guid id)
    {
        _settings.Update(s => s.Sources.RemoveAll(x => x.Id == id));
        RebuildSources();
    }

    internal void SetSourceEnabled(Guid id, bool enabled) =>
        _settings.Update(s =>
        {
            if (s.Sources.FirstOrDefault(x => x.Id == id) is { } source)
            {
                source.Enabled = enabled;
            }
        });

    internal string NextFreeColor()
    {
        var used = _settings.Current.Sources.Select(s => s.Color).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return Palette.Default.FirstOrDefault(c => !used.Contains(c)) ?? Palette.Default[0];
    }

    private void LoadFromSettings()
    {
        _loading = true;
        var s = _settings.Current;
        SelectedLanguage = LanguageOptions.FirstOrDefault(o => o.Value == s.Language) ?? LanguageOptions[0];
        var format = FormatOptions.FirstOrDefault(o => o.Value == s.FormatCulture);
        SelectedFormat = format;
        if (format is null)
        {
            // A culture set by hand in settings.json that is not in our short list.
            var custom = new OptionItem(s.FormatCulture, CultureInfo.GetCultureInfo(s.FormatCulture).NativeName);
            FormatOptions.Add(custom);
            SelectedFormat = custom;
        }

        SelectedClock = ClockOptions.First(o => o.Value == s.ClockFormat.ToString());
        SelectedTheme = ThemeOptions.First(o => o.Value == s.Theme.ToString());

        // A missing theme file shows as the standard theme (which is what the widget falls back to).
        SelectedStyle = StyleOptions.FirstOrDefault(o => string.Equals(o.Value, s.VisualTheme, StringComparison.OrdinalIgnoreCase)) ?? StyleOptions[0];
        SelectedProgress = ProgressOptions.First(o => o.Value == s.ProgressStyle.ToString());
        GlassPercent = Math.Round(s.GlassOpacity * 100);
        FontPercent = Math.Round(s.FontScale * 100);
        DaysAhead = s.DaysAhead;
        RefreshMinutes = s.RefreshMinutes;
        ShowPastEvents = s.ShowPastEventsToday;
        CompactView = s.CompactView;
        Autostart = Services.Autostart.IsEnabled();
        AutoCheckUpdates = s.CheckForUpdates;
        ShowTrayIcon = s.ShowTrayIcon;
        RemindersEnabled = s.RemindersEnabled;
        DefaultReminderMinutes = s.DefaultReminderMinutes;
        AiEnabled = IsAiReady && s.Ai.Enabled;
        AiEndpoint = s.Ai.Endpoint;
        AiModel = s.Ai.Model;
        HasAiKey = !string.IsNullOrEmpty(s.Ai.ProtectedApiKey);
        RefreshNotificationState();
        _loading = false;
        UpdatePreview();
        RebuildSources();
    }

    private void RebuildSources()
    {
        Sources.Clear();
        foreach (var source in _settings.Current.Sources)
        {
            Sources.Add(new SourceItemViewModel(this, source));
        }

        HasNoSources = Sources.Count == 0;
        UpdateSourceStatus();
    }

    private void OnSnapshotChanged(object? sender, EventArgs e) => _dispatcher.TryEnqueue(UpdateSourceStatus);

    private void UpdateSourceStatus()
    {
        var snapshot = _sync.Snapshot;
        var formatter = _formatter();
        foreach (var item in Sources)
        {
            var source = _settings.Current.Sources.FirstOrDefault(s => s.Id == item.Id);
            if (source is null)
            {
                continue;
            }

            var url = _settings.TryGetUrl(source, out _);
            var state = snapshot.Find(item.Id);
            string status;
            var isError = false;
            if (state is null || (state.Status == SourceSyncStatus.Pending && state.LastSuccessUtc is null))
            {
                status = _loc["Calendars_StatusPending"];
            }
            else if (state.Status == SourceSyncStatus.Error)
            {
                status = _loc["SyncError_" + state.Error];
                isError = true;
            }
            else
            {
                status = _loc.Format("Calendars_StatusOk", formatter.Timestamp(state.LastSuccessUtc!.Value.ToLocalTime().DateTime, DateTime.Now));
            }

            item.Update(source, url, status, isError);
        }
    }

    private void UpdatePreview()
    {
        var f = _formatter();
        var sample = DateTime.Now;
        FormatPreview = _loc.Format("General_Preview", $"{f.MediumDate(DateOnly.FromDateTime(sample))} · {f.FormatTime(sample)}");
    }

    private void Apply(Action<AppSettings> mutate)
    {
        if (_loading)
        {
            return;
        }

        _settings.Update(mutate);
        UpdatePreview();
    }

    partial void OnSelectedLanguageChanged(object? value)
    {
        if (value is OptionItem option)
        {
            Apply(s => s.Language = option.Value);
        }
    }

    partial void OnSelectedFormatChanged(object? value)
    {
        if (value is OptionItem option)
        {
            Apply(s => s.FormatCulture = option.Value);
        }
    }

    partial void OnSelectedClockChanged(object? value)
    {
        if (value is OptionItem option && Enum.TryParse<ClockFormat>(option.Value, out var clock))
        {
            Apply(s => s.ClockFormat = clock);
        }
    }

    partial void OnSelectedThemeChanged(object? value)
    {
        if (value is OptionItem option && Enum.TryParse<ThemeMode>(option.Value, out var theme))
        {
            Apply(s => s.Theme = theme);
        }
    }

    partial void OnGlassPercentChanged(double value) => Apply(s => s.GlassOpacity = value / 100d);

    partial void OnFontPercentChanged(double value) => Apply(s => s.FontScale = value / 100d);

    partial void OnDaysAheadChanged(double value)
    {
        if (double.IsFinite(value))
        {
            Apply(s => s.DaysAhead = (int)Math.Round(value));
        }
    }

    partial void OnRefreshMinutesChanged(double value)
    {
        if (double.IsFinite(value))
        {
            Apply(s => s.RefreshMinutes = (int)Math.Round(value));
        }
    }

    partial void OnShowPastEventsChanged(bool value) => Apply(s => s.ShowPastEventsToday = value);

    [ObservableProperty]
    public partial bool CompactView { get; set; }

    partial void OnCompactViewChanged(bool value) => Apply(s => s.CompactView = value);

    partial void OnAutostartChanged(bool value)
    {
        if (!_loading)
        {
            Services.Autostart.SetEnabled(value);
        }
    }
}
