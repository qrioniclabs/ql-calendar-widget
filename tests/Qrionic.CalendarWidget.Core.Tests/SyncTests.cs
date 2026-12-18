using System.Net;
using System.Text;
using Qrionic.CalendarWidget.Core.Sync;
using static Qrionic.CalendarWidget.Core.Tests.TestSupport;

namespace Qrionic.CalendarWidget.Core.Tests;

/// <summary>Programmable HTTP handler: each request is answered by the next queued responder.</summary>
internal sealed class FakeHandler : HttpMessageHandler
{
    private readonly Queue<Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>>> _responses = new();

    public List<HttpRequestMessage> Requests { get; } = [];

    public FakeHandler Respond(HttpStatusCode status, string? body = null, string? etag = null)
    {
        _responses.Enqueue((_, _) =>
        {
            var response = new HttpResponseMessage(status);
            if (body is not null)
            {
                response.Content = new StringContent(body, Encoding.UTF8, "text/calendar");
            }

            if (etag is not null)
            {
                response.Headers.ETag = new System.Net.Http.Headers.EntityTagHeaderValue(etag);
            }

            return Task.FromResult(response);
        });
        return this;
    }

    public FakeHandler Hang()
    {
        _responses.Enqueue(async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            throw new InvalidOperationException("unreachable");
        });
        return this;
    }

    public FakeHandler Throw()
    {
        _responses.Enqueue((_, _) => throw new HttpRequestException("boom"));
        return this;
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add(request);
        return _responses.Count == 0
            ? throw new InvalidOperationException("No response queued")
            : _responses.Dequeue()(request, cancellationToken);
    }
}

internal sealed class MemoryCache : ICalendarCache
{
    public Dictionary<Guid, (Uri Url, CacheEntry Entry)> Entries { get; } = [];

    public CacheEntry? TryLoad(Guid sourceId, Uri url) =>
        Entries.TryGetValue(sourceId, out var e) && e.Url == url ? e.Entry : null;

    public void Save(Guid sourceId, Uri url, string content, CacheMetadata metadata) =>
        Entries[sourceId] = (url, new CacheEntry(content, metadata));

    public void Delete(Guid sourceId) => Entries.Remove(sourceId);
}

public class IcsFetcherTests
{
    private static readonly Uri Url = new("https://example.com/cal.ics");
    private static readonly FetchOptions FastOptions = new() { InitialRetryDelay = TimeSpan.Zero, Timeout = TimeSpan.FromMilliseconds(300) };

    private static (IcsFetcher Fetcher, FakeHandler Handler) Create(FetchOptions? options = null)
    {
        var handler = new FakeHandler();
        return (new IcsFetcher(new HttpClient(handler), options ?? FastOptions), handler);
    }

    [Fact]
    public async Task Ok_response_returns_content_and_etag()
    {
        var (fetcher, handler) = Create();
        handler.Respond(HttpStatusCode.OK, ReadTestFile("sample.ics"), "\"v1\"");

        var result = await fetcher.FetchAsync(Url, null, null, TestContext.Current.CancellationToken);

        Assert.Equal(FetchStatus.Ok, result.Status);
        Assert.Equal("\"v1\"", result.ETag);
        Assert.StartsWith("BEGIN:VCALENDAR", result.Content, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Conditional_request_yields_not_modified()
    {
        var (fetcher, handler) = Create();
        handler.Respond(HttpStatusCode.NotModified);

        var result = await fetcher.FetchAsync(Url, "\"v1\"", DateTimeOffset.UtcNow, TestContext.Current.CancellationToken);

        Assert.Equal(FetchStatus.NotModified, result.Status);
        Assert.Equal("\"v1\"", handler.Requests[0].Headers.IfNoneMatch.Single().ToString());
        Assert.NotNull(handler.Requests[0].Headers.IfModifiedSince);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, SyncErrorKind.NotFound)]
    [InlineData(HttpStatusCode.Gone, SyncErrorKind.NotFound)]
    [InlineData(HttpStatusCode.Forbidden, SyncErrorKind.AccessDenied)]
    [InlineData(HttpStatusCode.Unauthorized, SyncErrorKind.AccessDenied)]
    [InlineData(HttpStatusCode.BadRequest, SyncErrorKind.HttpError)]
    public async Task Permanent_errors_are_classified_and_not_retried(HttpStatusCode status, SyncErrorKind expected)
    {
        var (fetcher, handler) = Create();
        handler.Respond(status);

        var result = await fetcher.FetchAsync(Url, null, null, TestContext.Current.CancellationToken);

        Assert.Equal(FetchStatus.Failed, result.Status);
        Assert.Equal(expected, result.Error);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task Transient_errors_are_retried()
    {
        var (fetcher, handler) = Create();
        handler.Respond(HttpStatusCode.ServiceUnavailable).Throw().Respond(HttpStatusCode.OK, ReadTestFile("sample.ics"));

        var result = await fetcher.FetchAsync(Url, null, null, TestContext.Current.CancellationToken);

        Assert.Equal(FetchStatus.Ok, result.Status);
        Assert.Equal(3, handler.Requests.Count);
    }

    [Fact]
    public async Task Gives_up_after_max_attempts()
    {
        var (fetcher, handler) = Create();
        handler.Throw().Throw().Throw();

        var result = await fetcher.FetchAsync(Url, null, null, TestContext.Current.CancellationToken);

        Assert.Equal(SyncErrorKind.Network, result.Error);
        Assert.Equal(3, handler.Requests.Count);
    }

    [Fact]
    public async Task Html_page_is_rejected_as_invalid_content()
    {
        var (fetcher, handler) = Create();
        handler.Respond(HttpStatusCode.OK, "<!DOCTYPE html><html>Sign in</html>");

        var result = await fetcher.FetchAsync(Url, null, null, TestContext.Current.CancellationToken);

        Assert.Equal(SyncErrorKind.InvalidContent, result.Error);
    }

    [Fact]
    public async Task Oversized_document_is_rejected()
    {
        var (fetcher, handler) = Create(FastOptions with { MaxBytes = 100 });
        handler.Respond(HttpStatusCode.OK, ReadTestFile("sample.ics"));

        var result = await fetcher.FetchAsync(Url, null, null, TestContext.Current.CancellationToken);

        Assert.Equal(SyncErrorKind.TooLarge, result.Error);
    }

    [Fact]
    public async Task Hanging_server_times_out()
    {
        var (fetcher, handler) = Create(FastOptions with { MaxAttempts = 1 });
        handler.Hang();

        var result = await fetcher.FetchAsync(Url, null, null, TestContext.Current.CancellationToken);

        Assert.Equal(SyncErrorKind.Timeout, result.Error);
    }

    [Fact]
    public async Task Plain_http_is_never_requested()
    {
        var (fetcher, handler) = Create();

        var result = await fetcher.FetchAsync(new Uri("http://example.com/cal.ics"), null, null, TestContext.Current.CancellationToken);

        Assert.Equal(FetchStatus.Failed, result.Status);
        Assert.Empty(handler.Requests);
    }
}

public class CalendarSyncServiceTests
{
    private static readonly Uri Url = new("https://example.com/cal.ics");
    private static readonly FetchOptions FastOptions = new() { InitialRetryDelay = TimeSpan.Zero, MaxAttempts = 1 };

    private static (CalendarSyncService Service, FakeHandler Handler, MemoryCache Cache) Create()
    {
        var handler = new FakeHandler();
        var cache = new MemoryCache();
        var service = new CalendarSyncService(new IcsFetcher(new HttpClient(handler), FastOptions), cache);
        return (service, handler, cache);
    }

    private static SourceDefinition Def(Uri? url = null, bool enabled = true) =>
        new(SourceId, "Test", "#3B82F6", enabled, url ?? Url);

    [Fact]
    public async Task Successful_sync_publishes_calendar_and_writes_cache()
    {
        var (service, handler, cache) = Create();
        handler.Respond(HttpStatusCode.OK, ReadTestFile("sample.ics"), "\"v1\"");
        service.Configure([Def()], TimeSpan.FromMinutes(10));

        await service.SyncAllAsync(TestContext.Current.CancellationToken);

        var state = Assert.Single(service.Snapshot.Sources);
        Assert.Equal(SourceSyncStatus.Ok, state.Status);
        Assert.NotNull(state.Calendar);
        Assert.NotNull(state.LastSuccessUtc);
        Assert.True(cache.Entries.ContainsKey(SourceId));
        Assert.NotEmpty(service.Snapshot.GetOccurrences(Now.Date, Now.Date.AddDays(14), Berlin));
    }

    [Fact]
    public async Task Failed_refresh_keeps_last_good_data()
    {
        var (service, handler, _) = Create();
        handler.Respond(HttpStatusCode.OK, ReadTestFile("sample.ics")).Throw();
        service.Configure([Def()], TimeSpan.FromMinutes(10));

        await service.SyncAllAsync(TestContext.Current.CancellationToken);
        await service.SyncAllAsync(TestContext.Current.CancellationToken);

        var state = Assert.Single(service.Snapshot.Sources);
        Assert.Equal(SourceSyncStatus.Error, state.Status);
        Assert.Equal(SyncErrorKind.Network, state.Error);
        Assert.NotNull(state.Calendar);
        Assert.True(service.Snapshot.HasErrors);
    }

    [Fact]
    public async Task Second_sync_uses_etag_and_handles_not_modified()
    {
        var (service, handler, _) = Create();
        handler.Respond(HttpStatusCode.OK, ReadTestFile("sample.ics"), "\"v1\"").Respond(HttpStatusCode.NotModified);
        service.Configure([Def()], TimeSpan.FromMinutes(10));

        await service.SyncAllAsync(TestContext.Current.CancellationToken);
        await service.SyncAllAsync(TestContext.Current.CancellationToken);

        Assert.Equal("\"v1\"", handler.Requests[1].Headers.IfNoneMatch.Single().ToString());
        Assert.Equal(SourceSyncStatus.Ok, service.Snapshot.Sources[0].Status);
        Assert.NotNull(service.Snapshot.Sources[0].Calendar);
    }

    [Fact]
    public async Task Cached_calendar_is_loaded_before_network()
    {
        var (service, _, cache) = Create();
        cache.Save(SourceId, Url, ReadTestFile("sample.ics"), new CacheMetadata { FetchedAtUtc = DateTimeOffset.UtcNow.AddHours(-3) });
        service.Configure([Def()], TimeSpan.FromMinutes(10));

        await service.LoadFromCacheAsync(TestContext.Current.CancellationToken);

        var state = Assert.Single(service.Snapshot.Sources);
        Assert.NotNull(state.Calendar);
        Assert.Equal(SourceSyncStatus.Pending, state.Status);
    }

    [Fact]
    public async Task Changing_the_url_drops_old_data_and_cache()
    {
        var (service, handler, cache) = Create();
        handler.Respond(HttpStatusCode.OK, ReadTestFile("sample.ics"));
        service.Configure([Def()], TimeSpan.FromMinutes(10));
        await service.SyncAllAsync(TestContext.Current.CancellationToken);

        service.Configure([Def(new Uri("https://example.com/other.ics"))], TimeSpan.FromMinutes(10));

        Assert.Null(service.Snapshot.Sources[0].Calendar);
        Assert.False(cache.Entries.ContainsKey(SourceId));
    }

    [Fact]
    public async Task Removing_a_source_deletes_its_cache()
    {
        var (service, handler, cache) = Create();
        handler.Respond(HttpStatusCode.OK, ReadTestFile("sample.ics"));
        service.Configure([Def()], TimeSpan.FromMinutes(10));
        await service.SyncAllAsync(TestContext.Current.CancellationToken);

        service.Configure([], TimeSpan.FromMinutes(10));

        Assert.Empty(service.Snapshot.Sources);
        Assert.Empty(cache.Entries);
    }

    [Fact]
    public async Task Disabled_sources_are_neither_synced_nor_shown()
    {
        var (service, handler, _) = Create();
        service.Configure([Def(enabled: false)], TimeSpan.FromMinutes(10));

        await service.SyncAllAsync(TestContext.Current.CancellationToken);

        Assert.Empty(handler.Requests);
        Assert.Empty(service.Snapshot.GetOccurrences(Now.Date, Now.Date.AddDays(14), Berlin));
    }

    [Fact]
    public async Task Unreadable_url_is_reported_without_network_access()
    {
        var (service, handler, _) = Create();
        service.Configure([new SourceDefinition(SourceId, "Test", "#3B82F6", true, null, UrlUnreadable: true)], TimeSpan.FromMinutes(10));

        await service.SyncAllAsync(TestContext.Current.CancellationToken);

        Assert.Empty(handler.Requests);
        Assert.Equal(SyncErrorKind.UrlUnreadable, service.Snapshot.Sources[0].Error);
    }

    [Fact]
    public async Task Connection_test_reports_name_and_count()
    {
        var (service, handler, _) = Create();
        handler.Respond(HttpStatusCode.OK, ReadTestFile("sample.ics")).Respond(HttpStatusCode.NotFound);

        var ok = await service.TestConnectionAsync(Url, TestContext.Current.CancellationToken);
        var fail = await service.TestConnectionAsync(Url, TestContext.Current.CancellationToken);

        Assert.True(ok.Success);
        Assert.Equal("Testkalender", ok.CalendarName);
        Assert.False(fail.Success);
        Assert.Equal(SyncErrorKind.NotFound, fail.Error);
    }

    [Fact]
    public async Task Background_loop_syncs_on_start_and_stops_cleanly()
    {
        var (service, handler, _) = Create();
        handler.Respond(HttpStatusCode.OK, ReadTestFile("sample.ics"));
        var synced = new TaskCompletionSource();
        service.SnapshotChanged += (_, _) =>
        {
            if (service.Snapshot.Sources.FirstOrDefault()?.Status == SourceSyncStatus.Ok)
            {
                synced.TrySetResult();
            }
        };
        service.Configure([Def()], TimeSpan.FromMinutes(10));

        service.Start();
        await synced.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        await service.DisposeAsync();

        Assert.Single(handler.Requests);
    }
}

public sealed class CalendarCacheTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "qlcw-tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public void Cache_is_encrypted_and_bound_to_the_url()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var cache = new CalendarCache(_dir, new Security.DpapiSecretProtector());
        var url = new Uri("https://example.com/a.ics");
        cache.Save(SourceId, url, "BEGIN:VCALENDAR\r\nSUMMARY:Secret meeting\r\nEND:VCALENDAR", new CacheMetadata { ETag = "\"x\"" });

        var raw = File.ReadAllBytes(Directory.GetFiles(_dir, "*.ics.bin").Single());
        Assert.DoesNotContain("Secret meeting", Encoding.UTF8.GetString(raw), StringComparison.Ordinal);

        Assert.Equal("\"x\"", cache.TryLoad(SourceId, url)!.Metadata.ETag);
        Assert.Null(cache.TryLoad(SourceId, new Uri("https://example.com/b.ics")));

        cache.Delete(SourceId);
        Assert.Null(cache.TryLoad(SourceId, url));
    }
}
