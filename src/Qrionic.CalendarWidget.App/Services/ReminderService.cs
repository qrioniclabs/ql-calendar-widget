using System.Globalization;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Dispatching;
using Microsoft.Windows.AppLifecycle;
using Microsoft.Windows.AppNotifications;
using Microsoft.Windows.AppNotifications.Builder;
using Qrionic.CalendarWidget.Core.Formatting;
using Qrionic.CalendarWidget.Core.Localization;
using Qrionic.CalendarWidget.Core.Reminders;
using Qrionic.CalendarWidget.Core.Sync;

namespace Qrionic.CalendarWidget.App.Services;

/// <summary>
/// Shows calendar reminders as Windows notifications (reminder scenario: stays on screen until
/// the user acts, plays the reminder sound, respects Do not disturb). "Snooze" brings a reminder
/// back after the chosen minutes, "Dismiss" ends it. Which reminders are done or snoozed is
/// kept in <c>reminders.json</c> (hashed keys only), so a restart does not repeat them.
/// </summary>
internal sealed class ReminderService : IDisposable
{
    private const string Group = "reminders";
    private const string TestKey = "test";
    private const int MaxPerTick = 5;
    private static readonly int[] SnoozeChoices = [5, 10, 15];
    private static readonly TimeSpan TickInterval = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan ReplanInterval = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan PlanAhead = TimeSpan.FromDays(61);

    private readonly CalendarSyncService _sync;
    private readonly SettingsService _settings;
    private readonly Localizer _loc;
    private readonly Func<DisplayFormatter> _formatter;
    private readonly DispatcherQueue _dispatcher;
    private readonly ReminderStateStore _store;
    private readonly ILogger _logger;
    private DispatcherQueueTimer? _timer;
    private IReadOnlyList<ReminderCandidate> _plan = [];
    private DateTime _plannedAt = DateTime.MinValue;
    private DateTime? _testSnoozedUntil;
    private bool _registered;

    public ReminderService(CalendarSyncService sync, SettingsService settings, Localizer loc, Func<DisplayFormatter> formatter,
        DispatcherQueue dispatcher, string stateDirectory, ILogger<ReminderService> logger)
    {
        _sync = sync;
        _settings = settings;
        _loc = loc;
        _formatter = formatter;
        _dispatcher = dispatcher;
        _logger = logger;
        _store = new ReminderStateStore(stateDirectory);
    }

    /// <summary>The user clicked a reminder itself (not a button).</summary>
    public event EventHandler? OpenRequested;

    /// <summary>Whether Windows lets this app show notifications right now.</summary>
    public bool NotificationsAllowed
    {
        get
        {
            try
            {
                return _registered && AppNotificationManager.Default.Setting == AppNotificationSetting.Enabled;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Reading the notification setting failed.");
                return false;
            }
        }
    }

    /// <summary>
    /// Registers with Windows, loads the state and starts the clock. Also handles a click on a
    /// reminder that started the app.
    /// </summary>
    public void Start()
    {
        try
        {
            var manager = AppNotificationManager.Default;
            manager.NotificationInvoked += OnNotificationInvoked;
            var icon = Path.Combine(AppInfo.AppDirectory, "Assets", "logo-256.png");
            manager.Register(AppInfo.ProductName, new Uri(icon));
            _registered = true;
        }
        catch (Exception ex)
        {
            // Without notifications the widget still works; reminders are just not shown.
            _logger.LogError(ex, "Registering for notifications failed.");
        }

        try
        {
            _store.Load(WallClockNow());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Loading reminder state failed.");
        }

        if (_registered)
        {
            HandleLaunchActivation();
        }

        _sync.SnapshotChanged += OnSnapshotChanged;
        _timer = _dispatcher.CreateTimer();
        _timer.Interval = TickInterval;
        _timer.Tick += (_, _) => Tick();
        _timer.Start();
        Replan();
        Tick();
    }

    /// <summary>Settings changed (on/off, default minutes): plan again.</summary>
    public void Refresh()
    {
        Replan();
        Tick();
    }

    /// <summary>Shows a sample reminder so the user can see and hear what to expect.</summary>
    public void ShowTest()
    {
        var now = WallClockNow();
        var start = now.AddMinutes(15);
        Show(TestKey, _loc["Reminder_TestTitle"], WhenText(start, start.AddMinutes(30), allDay: false, now), _loc["Reminder_TestText"]);
    }

    public void Dispose()
    {
        _sync.SnapshotChanged -= OnSnapshotChanged;
        _timer?.Stop();
        SaveState();
        if (_registered)
        {
            try
            {
                AppNotificationManager.Default.NotificationInvoked -= OnNotificationInvoked;
                AppNotificationManager.Default.Unregister();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Unregistering notifications failed.");
            }
        }
    }

    /// <summary>Removes the app's notification registration (on uninstall).</summary>
    public static void UnregisterAll()
    {
        try
        {
            AppNotificationManager.Default.UnregisterAll();
        }
        catch (Exception)
        {
            // Uninstall must not fail because of this.
        }
    }

    private void OnSnapshotChanged(object? sender, EventArgs e) => _dispatcher.TryEnqueue(() =>
    {
        Replan();
        Tick();
    });

    private void Replan()
    {
        var now = WallClockNow();
        _plannedAt = now;
        _store.Prune(now);
        var s = _settings.Current;
        if (!s.RemindersEnabled)
        {
            _plan = [];
            return;
        }

        try
        {
            // Look back a day for reminders missed while the PC was asleep or off; look ahead
            // far enough for reminders set weeks before an event.
            var occurrences = _sync.Snapshot.GetOccurrences(now - ReminderPlanner.MaxLateness, now + PlanAhead, TimeZoneInfo.Local);
            _plan = ReminderPlanner.Plan(occurrences, s.DefaultReminderMinutes);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Planning reminders failed.");
            _plan = [];
        }
    }

    private void Tick()
    {
        var now = WallClockNow();
        if (now - _plannedAt > ReplanInterval || now < _plannedAt)
        {
            Replan();
        }

        if (_testSnoozedUntil is { } testAt && now >= testAt)
        {
            _testSnoozedUntil = null;
            ShowTest();
        }

        if (_registered && _plan.Count > 0)
        {
            // A long sleep can leave many reminders due at once: show the latest few.
            var due = ReminderPlanner.Due(_plan, _store, now);
            foreach (var candidate in due.Skip(Math.Max(0, due.Count - MaxPerTick)))
            {
                ShowReminder(candidate, now);
            }

            foreach (var candidate in due)
            {
                _store.MarkDone(candidate.Key, candidate.Deadline + ReminderStateStore.Retention);
            }
        }

        SaveState();
    }

    private void ShowReminder(ReminderCandidate candidate, DateTime now)
    {
        var occurrence = candidate.Occurrence;
        var info = occurrence.Event;
        var title = TextSanitizer.ToPlainText(info.Title, 200);
        var calendar = _sync.Snapshot.Find(info.SourceId)?.Source.Name;
        var details = string.Join(" · ", new[] { TextSanitizer.ToPlainText(info.Location, 120), TextSanitizer.ToPlainText(calendar, 100) }
            .Where(t => !string.IsNullOrWhiteSpace(t)));

        Show(candidate.Key,
            string.IsNullOrWhiteSpace(title) ? _loc["Agenda_NoTitle"] : title,
            WhenText(occurrence.Start, occurrence.End, occurrence.IsAllDay, now),
            details);
    }

    private void Show(string key, string title, string when, string? details)
    {
        try
        {
            var snooze = new AppNotificationComboBox("snooze");
            foreach (var minutes in SnoozeChoices)
            {
                snooze.AddItem(minutes.ToString(CultureInfo.InvariantCulture), _loc.Format("Reminder_SnoozeMinutes", minutes));
            }

            snooze.SetSelectedItem("10");

            var builder = new AppNotificationBuilder()
                .SetScenario(AppNotificationScenario.Reminder)
                .AddArgument("action", "open")
                .AddArgument("key", key)
                .AddText(title)
                .AddText(when)
                .AddComboBox(snooze)
                .AddButton(new AppNotificationButton(_loc["Reminder_Snooze"])
                    .AddArgument("action", "snooze")
                    .AddArgument("key", key)
                    .SetInputId("snooze"))
                .AddButton(new AppNotificationButton(_loc["Reminder_Dismiss"])
                    .AddArgument("action", "dismiss")
                    .AddArgument("key", key))
                .SetAudioEvent(AppNotificationSoundEvent.Reminder)
                .SetTag(key)
                .SetGroup(Group);
            if (!string.IsNullOrWhiteSpace(details))
            {
                builder.SetAttributionText(details);
            }

            AppNotificationManager.Default.Show(builder.BuildNotification());
        }
        catch (Exception ex)
        {
            // Message not logged: it could contain event text.
            _logger.LogError(ex, "Showing a reminder failed.");
        }
    }

    /// <summary>"Today, 10:00 – 11:30", "Tomorrow · All day", "Monday, 10:00 – 11:30".</summary>
    private string WhenText(DateTime start, DateTime end, bool allDay, DateTime now)
    {
        var f = _formatter();
        var today = DateOnly.FromDateTime(now);
        var date = DateOnly.FromDateTime(start);
        var day = date >= today && date < today.AddDays(7)
            ? f.DayTitle(date, today)
            : $"{f.WeekdayLong(date)}, {f.DaySubtitle(date, today)}";
        return allDay ? $"{day} · {_loc["Agenda_AllDay"]}" : $"{day}, {f.FormatTimeRange(start, end)}";
    }

    private void HandleLaunchActivation()
    {
        try
        {
            if (AppInstance.GetCurrent().GetActivatedEventArgs() is { Kind: ExtendedActivationKind.AppNotification, Data: AppNotificationActivatedEventArgs args })
            {
                Handle(args.Arguments, args.UserInput);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Reading the launch activation failed.");
        }
    }

    private void OnNotificationInvoked(AppNotificationManager sender, AppNotificationActivatedEventArgs args)
    {
        // Raised on a background thread; copy what we need before switching.
        var arguments = new Dictionary<string, string>(args.Arguments);
        var input = new Dictionary<string, string>(args.UserInput);
        _dispatcher.TryEnqueue(() => Handle(arguments, input));
    }

    private void Handle(IDictionary<string, string> arguments, IDictionary<string, string> input)
    {
        arguments.TryGetValue("action", out var action);
        arguments.TryGetValue("key", out var key);
        var now = WallClockNow();

        switch (action)
        {
            case "snooze" when key is not null:
                var minutes = input.TryGetValue("snooze", out var raw) && int.TryParse(raw, CultureInfo.InvariantCulture, out var m) && SnoozeChoices.Contains(m) ? m : 10;
                var until = now.AddMinutes(minutes);
                if (key == TestKey)
                {
                    _testSnoozedUntil = until;
                    break;
                }

                var candidate = _plan.FirstOrDefault(c => c.Key == key);
                _store.Snooze(key, until, (candidate?.Deadline ?? until) + ReminderStateStore.Retention);
                SaveState();
                break;
            case "dismiss":
                // Already marked done when it was shown; Windows closes the notification.
                break;
            default:
                OpenRequested?.Invoke(this, EventArgs.Empty);
                break;
        }
    }

    /// <summary>Current wall-clock time, kind Unspecified like all agenda times, to the second.</summary>
    private static DateTime WallClockNow()
    {
        var now = DateTime.Now;
        return new DateTime(now.Year, now.Month, now.Day, now.Hour, now.Minute, now.Second, DateTimeKind.Unspecified);
    }

    private void SaveState()
    {
        try
        {
            _store.Save();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Saving reminder state failed.");
        }
    }
}
