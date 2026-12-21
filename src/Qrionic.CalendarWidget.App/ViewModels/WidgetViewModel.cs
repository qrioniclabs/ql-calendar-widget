using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Dispatching;
using Qrionic.CalendarWidget.App.Services;
using Qrionic.CalendarWidget.Core.Agenda;
using Qrionic.CalendarWidget.Core.Collections;
using Qrionic.CalendarWidget.Core.Formatting;
using Qrionic.CalendarWidget.Core.Links;
using Qrionic.CalendarWidget.Core.Localization;
using Qrionic.CalendarWidget.Core.Model;
using Qrionic.CalendarWidget.Core.Settings;
using Qrionic.CalendarWidget.Core.Sync;

namespace Qrionic.CalendarWidget.App.ViewModels;

/// <summary>
/// State of the agenda widget. Re-renders when calendars sync, settings change, the language
/// changes and every 30 seconds (for "now", past/ongoing states and day roll-over). Expensive
/// recurrence expansion only runs when the data or the date window actually changed.
/// </summary>
public sealed partial class WidgetViewModel : ObservableObject, IDisposable
{
    private readonly CalendarSyncService _sync;
    private readonly SettingsService _settings;
    private readonly Localizer _loc;
    private readonly Func<DisplayFormatter> _formatter;
    private readonly DispatcherQueue _dispatcher;
    private readonly ILogger _logger;
    private readonly DispatcherQueueTimer _clock;
    private DateTime _lastTickUtc = DateTime.UtcNow;

    private SyncSnapshot? _expandedSnapshot;
    private (DateTime From, DateTime To) _expandedWindow;
    private IReadOnlyList<EventOccurrence> _occurrences = [];
    private string _expandedZone = string.Empty;
    private int _renderVersion;
    private bool _renderQueued;
    private readonly Dictionary<(Guid, int), string?> _calendarIds = [];

    internal WidgetViewModel(CalendarSyncService sync, SettingsService settings, Localizer loc, Func<DisplayFormatter> formatter, DispatcherQueue dispatcher, ILogger<WidgetViewModel> logger)
    {
        _sync = sync;
        _settings = settings;
        _loc = loc;
        _formatter = formatter;
        _dispatcher = dispatcher;
        _logger = logger;

        _clock = dispatcher.CreateTimer();
        _clock.Interval = TimeSpan.FromSeconds(30);
        _clock.IsRepeating = true;
        _clock.Tick += (_, _) => OnClockTick();
    }

    public event EventHandler? SettingsRequested;

    public event EventHandler? ExitRequested;

    public ObservableCollection<DayViewModel> Days { get; } = [];

    public TypographyViewModel Typography { get; } = new();

    /// <summary>Small line in the toolbar: "Updated 21:36" or "Updating…".</summary>
    [ObservableProperty]
    public partial string FooterText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string AiTooltip { get; set; } = string.Empty;

    /// <summary>The AI button is only there when the user switched the assistant on.</summary>
    [ObservableProperty]
    public partial bool IsAiEnabled { get; set; }

    [ObservableProperty]
    public partial string NewEventTooltip { get; set; } = string.Empty;

    /// <summary>True when at least one Google calendar is configured (new appointments open there).</summary>
    [ObservableProperty]
    public partial bool CanCreateEvents { get; set; }

    private string? _newEventAccount;

    [ObservableProperty]
    public partial string StatusText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool HasStatus { get; set; }

    [ObservableProperty]
    public partial bool IsSyncing { get; set; }

    [ObservableProperty]
    public partial bool IsLocked { get; set; }

    [ObservableProperty]
    public partial bool NeedsSetup { get; set; }

    [ObservableProperty]
    public partial bool IsLoading { get; set; }

    [ObservableProperty]
    public partial bool IsEmpty { get; set; }

    [ObservableProperty]
    public partial string EmptyText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string RefreshTooltip { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string SettingsTooltip { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ExitTooltip { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string LockTooltip { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string LockGlyph { get; set; } = "\uE785";

    [ObservableProperty]
    public partial string SetupTitle { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string SetupText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string SetupButtonText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string LoadingText { get; set; } = string.Empty;

    public void Start()
    {
        _sync.SnapshotChanged += OnSnapshotChanged;
        _settings.Changed += OnSettingsChanged;
        _loc.LanguageChanged += OnSettingsChanged;
        System.Net.NetworkInformation.NetworkChange.NetworkAvailabilityChanged += OnNetworkAvailabilityChanged;
        ApplyStaticTexts();
        _clock.Start();
        RequestRender();
    }

    public void Dispose()
    {
        _clock.Stop();
        _sync.SnapshotChanged -= OnSnapshotChanged;
        _settings.Changed -= OnSettingsChanged;
        _loc.LanguageChanged -= OnSettingsChanged;
        System.Net.NetworkInformation.NetworkChange.NetworkAvailabilityChanged -= OnNetworkAvailabilityChanged;
    }

    [RelayCommand]
    private void Refresh() => _sync.RequestRefresh();

    [RelayCommand]
    private void OpenSettings() => SettingsRequested?.Invoke(this, EventArgs.Empty);

    [RelayCommand]
    private void NewEvent() => NewEventOn(DateOnly.FromDateTime(DateTime.Now));

    /// <summary>Opens the provider's "new appointment" form for <paramref name="date"/>.</summary>
    public void NewEventOn(DateOnly date)
    {
        if (!CanCreateEvents)
        {
            return;
        }

        var (start, end) = GoogleCalendarLinks.DefaultSlot(date, DateTime.Now);
        AppInfo.TryOpenWebLink(GoogleCalendarLinks.BuildNewEventLink(start, end, TimeZoneInfo.Local, _newEventAccount));
    }

    [RelayCommand]
    private void Exit() => ExitRequested?.Invoke(this, EventArgs.Empty);

    [RelayCommand]
    private void ToggleLock() => _settings.Update(s => s.Locked = !s.Locked);

    /// <summary>Coalesces render requests from any thread into one UI-thread render.</summary>
    public void RequestRender()
    {
        _dispatcher.TryEnqueue(() =>
        {
            if (_renderQueued)
            {
                return;
            }

            _renderQueued = true;
            _dispatcher.TryEnqueue(DispatcherQueuePriority.Low, async () =>
            {
                _renderQueued = false;
                try
                {
                    await RenderAsync();
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Rendering the agenda failed.");
                }
            });
        });
    }

    private void OnSnapshotChanged(object? sender, EventArgs e) => RequestRender();

    /// <summary>
    /// After a visual theme change: re-reads the tokens and builds every row anew, so values that
    /// rows take from the theme when they are created (opacities, shapes) are refreshed too.
    /// </summary>
    internal void ReloadVisuals()
    {
        ApplyStaticTexts();
        Days.Clear();
        RequestRender();
    }

    private void OnSettingsChanged(object? sender, EventArgs e) => _dispatcher.TryEnqueue(() =>
    {
        ApplyStaticTexts();
        RequestRender();
    });

    private void OnClockTick()
    {
        // A tick that arrives much later than its 30 s interval means the PC was asleep
        // (or the clock jumped): the agenda may be stale, so sync right away.
        var now = DateTime.UtcNow;
        if (now - _lastTickUtc > TimeSpan.FromMinutes(3))
        {
            _sync.RequestRefresh();
        }

        _lastTickUtc = now;
        RequestRender();
    }

    private void OnNetworkAvailabilityChanged(object? sender, System.Net.NetworkInformation.NetworkAvailabilityEventArgs e)
    {
        if (e.IsAvailable)
        {
            _sync.RequestRefresh();
        }
    }

    private void ApplyStaticTexts()
    {
        var settings = _settings.Current;
        IsLocked = settings.Locked;
        LockGlyph = settings.Locked ? "\uE72E" : "\uE785";
        LockTooltip = _loc[settings.Locked ? "Toolbar_Unlock" : "Toolbar_Lock"];
        RefreshTooltip = _loc["Toolbar_Refresh"];
        SettingsTooltip = _loc["Toolbar_Settings"];
        ExitTooltip = _loc["Tray_Exit"];
        AiTooltip = _loc["Toolbar_Ai"];
        IsAiEnabled = PlannedFeatures.AiAssistantReady && settings.Ai.Enabled;
        NewEventTooltip = _loc["Toolbar_NewEvent"];
        SetupTitle = _loc["Agenda_Setup_Title"];
        SetupText = _loc["Agenda_Setup_Text"];
        SetupButtonText = _loc["Agenda_Setup_Button"];
        LoadingText = _loc["Agenda_Loading"];
        Typography.Apply(settings.FontScale, _formatter().Uses12HourClock, settings.CompactView, settings.ProgressStyle);
    }

    private async Task RenderAsync()
    {
        var version = ++_renderVersion;
        var settings = _settings.Current;
        var formatter = _formatter();
        var snapshot = _sync.Snapshot;
        var now = DateTime.Now;
        var options = new AgendaOptions { DaysAhead = settings.DaysAhead, IncludePastEventsToday = settings.ShowPastEventsToday };
        var window = AgendaBuilder.GetWindow(now, options);
        var zone = TimeZoneInfo.Local;

        if (!ReferenceEquals(snapshot, _expandedSnapshot) || window != _expandedWindow || zone.Id != _expandedZone)
        {
            var occurrences = await Task.Run(() => snapshot.GetOccurrences(window.From, window.To, zone));
            if (version != _renderVersion)
            {
                return; // A newer render superseded this one.
            }

            _occurrences = occurrences;
            _expandedSnapshot = snapshot;
            _expandedWindow = window;
            _expandedZone = zone.Id;
        }

        var calendarIds = snapshot.Sources.Where(s => s.Source.Enabled).Select(s => GetGoogleCalendarId(s.Source)).ToList();
        CanCreateEvents = calendarIds.Any(id => id is not null);
        _newEventAccount = GoogleCalendarLinks.PickAccount(calendarIds);

        var days = AgendaBuilder.Build(_occurrences, now, options);
        var today = DateOnly.FromDateTime(now);
        var next = new List<DayViewModel>(days.Count);
        for (var i = 0; i < days.Count; i++)
        {
            next.Add(CreateDay(days[i], today, i == 0, snapshot, formatter, now));
        }

        ApplyDays(next);

        IsSyncing = snapshot.IsSyncing;
        FooterText = BuildFooterText(snapshot, formatter, now);
        NeedsSetup = !snapshot.HasConfiguredSources;
        var hasData = snapshot.Sources.Any(s => s.Calendar is not null);
        IsLoading = !NeedsSetup && !hasData && snapshot.Sources.Any(s => s.Source.Enabled && s.Status == SourceSyncStatus.Pending);
        IsEmpty = !NeedsSetup && !IsLoading && next.Count == 0;
        EmptyText = _loc.Format("Agenda_Empty", settings.DaysAhead);
        UpdateStatus(snapshot, formatter, now);
    }

    private DayViewModel CreateDay(AgendaDay day, DateOnly today, bool isFirst, SyncSnapshot snapshot, DisplayFormatter formatter, DateTime now)
    {
        var items = new List<AgendaItemViewModel>(day.AllDay.Count + day.Timed.Count + 1);
        foreach (var entry in day.AllDay)
        {
            items.Add(CreateItem(entry, snapshot, formatter));
        }

        for (var i = 0; i < day.Timed.Count; i++)
        {
            if (day.NowMarkerIndex == i)
            {
                items.Add(new NowMarkerViewModel(Typography, formatter.FormatTime(now)));
            }

            items.Add(CreateItem(day.Timed[i], snapshot, formatter));
        }

        if (day.NowMarkerIndex == day.Timed.Count && day.Timed.Count > 0)
        {
            items.Add(new NowMarkerViewModel(Typography, formatter.FormatTime(now)));
        }

        return new DayViewModel(day, today, isFirst, formatter, items, Typography, CanCreateEvents ? _loc["Day_Add"] : null);
    }

    private EventItemViewModel CreateItem(AgendaEntry entry, SyncSnapshot snapshot, DisplayFormatter formatter)
    {
        var source = snapshot.Find(entry.Occurrence.Event.SourceId)?.Source;
        var calendarId = source is null ? null : GetGoogleCalendarId(source);
        var webLink = calendarId is null ? null : GoogleCalendarLinks.BuildEventLink(calendarId, entry.Occurrence);
        return new EventItemViewModel(entry, source?.Name ?? string.Empty, source?.Color ?? "#64748B", webLink, formatter, _loc, Typography);
    }

    /// <summary>Calendar id of a Google feed (cached per source and address; the address itself is not kept).</summary>
    private string? GetGoogleCalendarId(SourceDefinition source)
    {
        var cacheKey = (source.Id, source.Url?.GetHashCode() ?? 0);
        if (!_calendarIds.TryGetValue(cacheKey, out var id))
        {
            id = GoogleCalendarLinks.TryGetCalendarId(source.Url);
            _calendarIds[cacheKey] = id;
        }

        return id;
    }

    /// <summary>
    /// Updates the list in place: unchanged days and rows stay, live values (now line, progress)
    /// are updated on the existing objects. Keeps scroll position and avoids flicker.
    /// </summary>
    private void ApplyDays(List<DayViewModel> next) =>
        ListMerge.Apply(Days, next, static d => d.Key, static (current, fresh) => current.TryMerge(fresh));

    private string BuildFooterText(SyncSnapshot snapshot, DisplayFormatter formatter, DateTime now)
    {
        if (snapshot.IsSyncing)
        {
            return _loc["Status_Syncing"];
        }

        var last = snapshot.Sources.Where(s => s.Source.Enabled && s.LastSuccessUtc is not null).Select(s => s.LastSuccessUtc!.Value).DefaultIfEmpty().Max();
        return last == default ? string.Empty : _loc.Format("Status_Updated", formatter.Timestamp(last.ToLocalTime().DateTime, now));
    }

    private void UpdateStatus(SyncSnapshot snapshot, DisplayFormatter formatter, DateTime now)
    {
        var failing = snapshot.Sources.Where(s => s.Source.Enabled && s.Status == SourceSyncStatus.Error).ToList();
        if (failing.Count == 0)
        {
            HasStatus = false;
            StatusText = string.Empty;
            return;
        }

        var first = failing[0];
        var networkish = first.Error is SyncErrorKind.Network or SyncErrorKind.Timeout;
        if (networkish && first.LastSuccessUtc is { } last)
        {
            StatusText = _loc.Format("Status_Offline", formatter.Timestamp(last.ToLocalTime().DateTime, now));
        }
        else
        {
            var name = string.IsNullOrWhiteSpace(first.Source.Name) ? _loc["Source_DefaultName"] : first.Source.Name;
            StatusText = _loc.Format("Status_SourceError", name, _loc["SyncError_" + first.Error]);
        }

        HasStatus = true;
    }
}
