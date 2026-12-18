using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Qrionic.CalendarWidget.Core.Ics;
using Qrionic.CalendarWidget.Core.Model;
using Qrionic.CalendarWidget.Core.Security;

namespace Qrionic.CalendarWidget.Core.Sync;

/// <summary>Runtime view of a configured calendar (decrypted URL, never persisted).</summary>
public sealed record SourceDefinition(Guid Id, string Name, string Color, bool Enabled, Uri? Url, bool UrlUnreadable = false);

public enum SourceSyncStatus
{
    /// <summary>Not synced yet in this session (may already show cached data).</summary>
    Pending,
    Ok,
    Error,
}

public sealed record SourceState
{
    public required SourceDefinition Source { get; init; }

    public SourceSyncStatus Status { get; init; } = SourceSyncStatus.Pending;

    public IcsCalendar? Calendar { get; init; }

    public CacheMetadata? Metadata { get; init; }

    /// <summary>Time of the last successful download (or of the cached copy).</summary>
    public DateTimeOffset? LastSuccessUtc { get; init; }

    public SyncErrorKind Error { get; init; }
}

/// <summary>Immutable snapshot of all calendars; safe to read from any thread.</summary>
public sealed record SyncSnapshot(IReadOnlyList<SourceState> Sources, bool IsSyncing)
{
    public static SyncSnapshot Empty { get; } = new([], false);

    public bool HasErrors => Sources.Any(s => s.Source.Enabled && s.Status == SourceSyncStatus.Error);

    public bool HasConfiguredSources => Sources.Count > 0;

    /// <summary>Oldest "last success" among enabled calendars – drives the "offline since" hint.</summary>
    public DateTimeOffset? OldestSuccessUtc =>
        Sources.Where(s => s.Source.Enabled && s.LastSuccessUtc is not null).Select(s => s.LastSuccessUtc).Min();

    public SourceState? Find(Guid id) => Sources.FirstOrDefault(s => s.Source.Id == id);

    /// <summary>Expands all enabled calendars into one sorted occurrence list.</summary>
    public IReadOnlyList<EventOccurrence> GetOccurrences(DateTime fromLocal, DateTime toLocal, TimeZoneInfo timeZone)
    {
        var all = new List<EventOccurrence>();
        foreach (var source in Sources)
        {
            if (source.Source.Enabled && source.Calendar is { } calendar)
            {
                all.AddRange(calendar.GetOccurrences(fromLocal, toLocal, timeZone));
            }
        }

        all.Sort(static (a, b) => a.Start.CompareTo(b.Start));
        return all;
    }
}

/// <summary>Outcome of the "Test connection" button.</summary>
public sealed record ConnectionTestResult(bool Success, SyncErrorKind Error, string? CalendarName, int EventCount);

/// <summary>
/// Keeps all configured calendars up to date: loads cached copies at start-up, refreshes
/// periodically and on demand, never runs two syncs concurrently and keeps the last good data
/// when a refresh fails.
/// </summary>
public sealed class CalendarSyncService : IAsyncDisposable
{
    private readonly IcsFetcher _fetcher;
    private readonly ICalendarCache _cache;
    private readonly TimeProvider _time;
    private readonly ILogger _logger;
    private readonly SemaphoreSlim _syncGate = new(1, 1);
    private readonly SemaphoreSlim _wake = new(0, int.MaxValue);
    private readonly Lock _stateLock = new();

    private Dictionary<Guid, SourceState> _states = [];
    private List<Guid> _order = [];
    private TimeSpan _interval = TimeSpan.FromMinutes(10);
    private bool _isSyncing;
    private SyncSnapshot _snapshot = SyncSnapshot.Empty;
    private CancellationTokenSource? _cts;
    private Task? _loop;

    public CalendarSyncService(IcsFetcher fetcher, ICalendarCache cache, TimeProvider? time = null, ILogger<CalendarSyncService>? logger = null)
    {
        _fetcher = fetcher;
        _cache = cache;
        _time = time ?? TimeProvider.System;
        _logger = (ILogger?)logger ?? NullLogger.Instance;
    }

    /// <summary>
    /// Raised on a background thread whenever <see cref="Snapshot"/> changes. Notifications may
    /// arrive out of order or coalesced: handlers must always read the latest <see cref="Snapshot"/>.
    /// </summary>
    public event EventHandler? SnapshotChanged;

    public SyncSnapshot Snapshot => Volatile.Read(ref _snapshot);

    /// <summary>Applies the configured calendars and refresh interval. Cheap; call on every settings change.</summary>
    public void Configure(IEnumerable<SourceDefinition> definitions, TimeSpan interval)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        var changed = false;
        lock (_stateLock)
        {
            var next = new Dictionary<Guid, SourceState>();
            var order = new List<Guid>();
            foreach (var def in definitions)
            {
                if (next.ContainsKey(def.Id))
                {
                    continue;
                }

                order.Add(def.Id);
                if (_states.TryGetValue(def.Id, out var existing) && existing.Source.Url == def.Url
                    && existing.Source.UrlUnreadable == def.UrlUnreadable)
                {
                    changed |= existing.Source.Enabled != def.Enabled && def.Enabled;
                    next[def.Id] = existing with { Source = def };
                }
                else
                {
                    if (existing is not null)
                    {
                        _cache.Delete(def.Id); // URL changed: never keep data of the old link.
                    }

                    changed = true;
                    next[def.Id] = new SourceState { Source = def };
                }
            }

            foreach (var removed in _states.Keys.Except(next.Keys))
            {
                _cache.Delete(removed);
            }

            var newInterval = interval < TimeSpan.FromMinutes(1) ? TimeSpan.FromMinutes(1) : interval;
            changed |= newInterval != _interval;
            _interval = newInterval;
            _states = next;
            _order = order;
            PublishLocked();
        }

        if (changed)
        {
            RequestRefresh();
        }
    }

    /// <summary>Starts the background loop (cache load, then periodic refresh).</summary>
    public void Start()
    {
        if (_loop is not null)
        {
            return;
        }

        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        _loop = Task.Run(() => RunAsync(token), token);
    }

    /// <summary>Asks the background loop to refresh as soon as possible.</summary>
    public void RequestRefresh() => _wake.Release();

    /// <summary>Downloads and parses a URL without touching configured state.</summary>
    public async Task<ConnectionTestResult> TestConnectionAsync(Uri url, CancellationToken cancellationToken)
    {
        var result = await _fetcher.FetchAsync(url, null, null, cancellationToken).ConfigureAwait(false);
        if (result.Status != FetchStatus.Ok || result.Content is null)
        {
            return new ConnectionTestResult(false, result.Error, null, 0);
        }

        try
        {
            var content = result.Content;
            var calendar = await Task.Run(() => IcsCalendar.Parse(content, Guid.Empty), cancellationToken).ConfigureAwait(false);
            return new ConnectionTestResult(true, SyncErrorKind.None, calendar.CalendarName, calendar.EventCount);
        }
        catch (IcsParseException)
        {
            return new ConnectionTestResult(false, SyncErrorKind.ParseError, null, 0);
        }
    }

    /// <summary>Loads cached copies of all calendars that have no data yet.</summary>
    public async Task LoadFromCacheAsync(CancellationToken cancellationToken)
    {
        foreach (var state in CurrentStates())
        {
            if (state.Calendar is not null || state.Source.Url is not { } url)
            {
                continue;
            }

            var entry = _cache.TryLoad(state.Source.Id, url);
            if (entry is null)
            {
                continue;
            }

            try
            {
                var calendar = await Task.Run(() => IcsCalendar.Parse(entry.Content, state.Source.Id), cancellationToken).ConfigureAwait(false);
                UpdateState(state.Source, s => s.Calendar is null
                    ? s with { Calendar = calendar, Metadata = entry.Metadata, LastSuccessUtc = entry.Metadata.FetchedAtUtc }
                    : s);
            }
            catch (IcsParseException)
            {
                _cache.Delete(state.Source.Id);
            }
        }
    }

    /// <summary>Synchronizes all enabled calendars once. Concurrent calls are serialized.</summary>
    public async Task SyncAllAsync(CancellationToken cancellationToken)
    {
        await _syncGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            SetSyncing(true);
            var tasks = CurrentStates()
                .Where(s => s.Source.Enabled)
                .Select(s => SyncOneAsync(s, cancellationToken));
            await Task.WhenAll(tasks).ConfigureAwait(false);
        }
        finally
        {
            SetSyncing(false);
            _syncGate.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_cts is not null)
        {
            await _cts.CancelAsync().ConfigureAwait(false);
            if (_loop is not null)
            {
                try
                {
                    await _loop.ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    // Expected on shutdown.
                }
            }

            _cts.Dispose();
        }

        _syncGate.Dispose();
        _wake.Dispose();
    }

    private async Task RunAsync(CancellationToken ct)
    {
        try
        {
            await LoadFromCacheAsync(ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Loading cached calendars failed.");
        }

        // Refresh requests made before the loop started are covered by the first round.
        while (_wake.CurrentCount > 0 && _wake.Wait(0, CancellationToken.None))
        {
        }

        while (!ct.IsCancellationRequested)
        {
            try
            {
                await SyncAllAsync(ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                // Never let the loop die.
                _logger.LogError(ex, "Unexpected error during sync.");
            }

            await WaitForNextRoundAsync(ct).ConfigureAwait(false);
        }
    }

    private async Task WaitForNextRoundAsync(CancellationToken ct)
    {
        using var waitCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        TimeSpan interval;
        lock (_stateLock)
        {
            interval = _interval;
        }

        var delay = Task.Delay(interval, _time, waitCts.Token);
        var wake = _wake.WaitAsync(waitCts.Token);
        try
        {
            await Task.WhenAny(delay, wake).ConfigureAwait(false);
        }
        finally
        {
            await waitCts.CancelAsync().ConfigureAwait(false);
        }

        // Collapse a burst of refresh requests into one round.
        while (_wake.CurrentCount > 0 && _wake.Wait(0, CancellationToken.None))
        {
        }

        ct.ThrowIfCancellationRequested();
    }

    private async Task SyncOneAsync(SourceState state, CancellationToken ct)
    {
        var def = state.Source;
        if (def.UrlUnreadable)
        {
            UpdateState(def, s => s with { Status = SourceSyncStatus.Error, Error = SyncErrorKind.UrlUnreadable });
            return;
        }

        if (def.Url is not { } url)
        {
            UpdateState(def, s => s with { Status = SourceSyncStatus.Error, Error = SyncErrorKind.UrlMissing });
            return;
        }

        // Conditional requests only make sense if we actually hold the data they refer to.
        var meta = state.Calendar is not null ? state.Metadata : null;
        var result = await _fetcher.FetchAsync(url, meta?.ETag, meta?.LastModified, ct).ConfigureAwait(false);
        var now = _time.GetUtcNow();

        switch (result.Status)
        {
            case FetchStatus.NotModified:
                UpdateState(def, s => s with { Status = SourceSyncStatus.Ok, Error = SyncErrorKind.None, LastSuccessUtc = now });
                return;

            case FetchStatus.Failed:
                _logger.LogWarning("Sync of calendar {Id} failed: {Error}.", def.Id, result.Error);
                UpdateState(def, s => s with { Status = SourceSyncStatus.Error, Error = result.Error });
                return;
        }

        IcsCalendar calendar;
        try
        {
            var content = result.Content!;
            calendar = await Task.Run(() => IcsCalendar.Parse(content, def.Id), ct).ConfigureAwait(false);
        }
        catch (IcsParseException ex)
        {
            _logger.LogWarning(ex, "Calendar {Id} could not be parsed.", def.Id);
            UpdateState(def, s => s with { Status = SourceSyncStatus.Error, Error = SyncErrorKind.ParseError });
            return;
        }

        var newMeta = new CacheMetadata { ETag = result.ETag, LastModified = result.LastModified, FetchedAtUtc = now };
        _cache.Save(def.Id, url, result.Content!, newMeta);
        UpdateState(def, s => s with
        {
            Status = SourceSyncStatus.Ok,
            Error = SyncErrorKind.None,
            Calendar = calendar,
            Metadata = newMeta,
            LastSuccessUtc = now,
        });
        _logger.LogInformation("Calendar {Id} synced: {Count} components.", def.Id, calendar.EventCount);
    }

    private List<SourceState> CurrentStates()
    {
        lock (_stateLock)
        {
            return _order.Select(id => _states[id]).ToList();
        }
    }

    /// <summary>Applies an update only if the source still has the same identity and URL.</summary>
    private void UpdateState(SourceDefinition def, Func<SourceState, SourceState> update)
    {
        lock (_stateLock)
        {
            if (!_states.TryGetValue(def.Id, out var current) || current.Source.Url != def.Url)
            {
                return; // Reconfigured meanwhile: drop stale result.
            }

            _states[def.Id] = update(current);
            PublishLocked();
        }
    }

    private void SetSyncing(bool value)
    {
        lock (_stateLock)
        {
            _isSyncing = value;
            PublishLocked();
        }
    }

    private void PublishLocked()
    {
        var snapshot = new SyncSnapshot(_order.Select(id => _states[id]).ToList(), _isSyncing);
        Volatile.Write(ref _snapshot, snapshot);

        // Raise outside the lock; handlers marshal to their own thread and read the latest snapshot.
        var handler = SnapshotChanged;
        if (handler is not null)
        {
            ThreadPool.UnsafeQueueUserWorkItem(_ => handler(this, EventArgs.Empty), null);
        }
    }
}
