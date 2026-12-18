using Microsoft.Extensions.Logging;
using Velopack;
using Velopack.Sources;

namespace Qrionic.CalendarWidget.App.Services;

internal enum UpdateState
{
    /// <summary>Not installed via the setup (e.g. a dev build or a copied folder): no updates.</summary>
    Unsupported,
    Idle,
    Checking,
    UpToDate,
    Downloading,
    ReadyToRestart,
    Failed,
}

/// <summary>
/// Updates via Velopack and GitHub Releases. Checks shortly after start and then daily (if the
/// user allows it), downloads in the background and installs on the next start, or right away
/// via <see cref="RestartToApply"/>. The only data sent is a plain request to the GitHub
/// releases API of the project.
/// </summary>
internal sealed class UpdateService : IDisposable
{
    private static readonly TimeSpan FirstCheckDelay = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan CheckInterval = TimeSpan.FromHours(12);

    private readonly ILogger _logger;
    private readonly Func<bool> _autoCheckEnabled;
    private readonly UpdateManager? _manager;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private Timer? _timer;
    private UpdateInfo? _pending;

    public UpdateService(ILogger<UpdateService> logger, Func<bool> autoCheckEnabled, bool enabled)
    {
        _logger = logger;
        _autoCheckEnabled = autoCheckEnabled;
        if (!enabled || AppInfo.RepositoryUrl is null)
        {
            return;
        }

        try
        {
            var prerelease = AppInfo.Version.Contains('-', StringComparison.Ordinal);
            var manager = new UpdateManager(new GithubSource(AppInfo.RepositoryUrl.AbsoluteUri, null, prerelease, null));
            if (manager.IsInstalled)
            {
                _manager = manager;
                State = manager.UpdatePendingRestart is not null ? UpdateState.ReadyToRestart : UpdateState.Idle;
                PendingVersion = manager.UpdatePendingRestart?.Version?.ToString();
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Update manager unavailable.");
        }
    }

    /// <summary>Raised on any thread when <see cref="State"/> changes.</summary>
    public event EventHandler? StateChanged;

    /// <summary>Raised when the app must exit so the update can be installed.</summary>
    public event EventHandler? ExitRequested;

    public UpdateState State { get; private set; } = UpdateState.Unsupported;

    public string? PendingVersion { get; private set; }

    public int Progress { get; private set; }

    public bool IsSupported => _manager is not null;

    public void Start()
    {
        if (_manager is not null)
        {
            _timer = new Timer(_ => _ = CheckAsync(userInitiated: false), null, FirstCheckDelay, CheckInterval);
        }
    }

    /// <summary>Checks for and downloads an update. Automatic checks respect the user's setting.</summary>
    public async Task CheckAsync(bool userInitiated)
    {
        if (_manager is null || State == UpdateState.ReadyToRestart || (!userInitiated && !_autoCheckEnabled()))
        {
            return;
        }

        if (!await _gate.WaitAsync(0).ConfigureAwait(false))
        {
            return; // A check is already running.
        }

        try
        {
            SetState(UpdateState.Checking);
            var info = await _manager.CheckForUpdatesAsync().ConfigureAwait(false);
            if (info is null)
            {
                SetState(UpdateState.UpToDate);
                return;
            }

            PendingVersion = info.TargetFullRelease.Version.ToString();
            Progress = 0;
            SetState(UpdateState.Downloading);
            await _manager.DownloadUpdatesAsync(info, p =>
            {
                Progress = p;
                StateChanged?.Invoke(this, EventArgs.Empty);
            }, CancellationToken.None).ConfigureAwait(false);

            _pending = info;
            _logger.LogInformation("Update {Version} downloaded; it is installed on the next start.", PendingVersion);
            SetState(UpdateState.ReadyToRestart);
        }
        catch (Exception ex)
        {
            // Offline, rate-limited, GitHub unavailable …: try again at the next interval.
            _logger.LogWarning(ex, "Update check failed.");
            SetState(UpdateState.Failed);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Installs the downloaded update: the app exits, Velopack updates and restarts it.</summary>
    public void RestartToApply()
    {
        var asset = _pending?.TargetFullRelease ?? _manager?.UpdatePendingRestart;
        if (_manager is null || asset is null)
        {
            return;
        }

        _manager.WaitExitThenApplyUpdates(asset, silent: true, restart: true, []);
        ExitRequested?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        _timer?.Dispose();
        _gate.Dispose();
    }

    private void SetState(UpdateState state)
    {
        State = state;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }
}
