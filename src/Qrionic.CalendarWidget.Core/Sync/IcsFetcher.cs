using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Qrionic.CalendarWidget.Core.Ics;
using Qrionic.CalendarWidget.Core.Security;

namespace Qrionic.CalendarWidget.Core.Sync;

/// <summary>Classified sync failures. Values double as localization keys (<c>SyncError_*</c>).</summary>
public enum SyncErrorKind
{
    None,
    Network,
    Timeout,
    NotFound,
    AccessDenied,
    ServerError,
    HttpError,
    TooLarge,
    InvalidContent,
    ParseError,
    UrlMissing,
    UrlUnreadable,
}

public enum FetchStatus
{
    Ok,
    NotModified,
    Failed,
}

public sealed record FetchResult
{
    public required FetchStatus Status { get; init; }

    public string? Content { get; init; }

    public string? ETag { get; init; }

    public DateTimeOffset? LastModified { get; init; }

    public SyncErrorKind Error { get; init; }

    public int? HttpStatus { get; init; }

    public static FetchResult Fail(SyncErrorKind error, int? httpStatus = null) =>
        new() { Status = FetchStatus.Failed, Error = error, HttpStatus = httpStatus };
}

/// <summary>Limits and retry behaviour of <see cref="IcsFetcher"/>.</summary>
public sealed record FetchOptions
{
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>Maximum accepted document size. Google feeds with long history can be several MB.</summary>
    public long MaxBytes { get; init; } = 25 * 1024 * 1024;

    public int MaxAttempts { get; init; } = 3;

    public TimeSpan InitialRetryDelay { get; init; } = TimeSpan.FromSeconds(2);
}

/// <summary>
/// Downloads ICS documents over HTTPS with conditional requests (ETag / Last-Modified),
/// a size limit, a timeout and retries with exponential backoff for transient errors.
/// </summary>
public sealed class IcsFetcher
{
    private readonly HttpClient _http;
    private readonly FetchOptions _options;
    private readonly TimeProvider _time;
    private readonly ILogger _logger;

    public IcsFetcher(HttpClient http, FetchOptions? options = null, TimeProvider? time = null, ILogger<IcsFetcher>? logger = null)
    {
        _http = http;
        _options = options ?? new FetchOptions();
        _time = time ?? TimeProvider.System;
        _logger = (ILogger?)logger ?? NullLogger.Instance;
    }

    /// <summary>Creates the HTTP handler configuration recommended for production use.</summary>
    public static HttpClient CreateDefaultClient(string userAgent)
    {
        var handler = new SocketsHttpHandler
        {
            AutomaticDecompression = DecompressionMethods.All,
            PooledConnectionLifetime = TimeSpan.FromMinutes(15),
            AllowAutoRedirect = true, // HTTPS→HTTP downgrades are refused by .NET by default.
            MaxAutomaticRedirections = 5,
            ConnectTimeout = TimeSpan.FromSeconds(15),
            UseCookies = false, // Stateless: no tracking cookies are kept between requests.
        };
        var client = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(userAgent);
        client.DefaultRequestHeaders.Accept.ParseAdd("text/calendar, */*;q=0.5");
        return client;
    }

    public async Task<FetchResult> FetchAsync(Uri url, string? etag, DateTimeOffset? lastModified, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(url);
        if (url.Scheme != Uri.UriSchemeHttps)
        {
            return FetchResult.Fail(SyncErrorKind.InvalidContent);
        }

        var delay = _options.InitialRetryDelay;
        FetchResult last = FetchResult.Fail(SyncErrorKind.Network);
        for (var attempt = 1; attempt <= Math.Max(1, _options.MaxAttempts); attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            last = await FetchOnceAsync(url, etag, lastModified, cancellationToken).ConfigureAwait(false);
            if (last.Status != FetchStatus.Failed || !IsTransient(last) || attempt == _options.MaxAttempts)
            {
                break;
            }

            _logger.LogInformation("Fetching {Url} failed ({Error}), retry {Attempt} in {Delay}.",
                Redaction.ForLog(url), last.Error, attempt, delay);
            await Task.Delay(delay, _time, cancellationToken).ConfigureAwait(false);
            delay *= 4;
        }

        return last;
    }

    private static bool IsTransient(FetchResult r) =>
        r.Error is SyncErrorKind.Network or SyncErrorKind.Timeout or SyncErrorKind.ServerError
        || r.HttpStatus == 429;

    private async Task<FetchResult> FetchOnceAsync(Uri url, string? etag, DateTimeOffset? lastModified, CancellationToken cancellationToken)
    {
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(_options.Timeout);

        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (!string.IsNullOrEmpty(etag) && EntityTagHeaderValue.TryParse(etag, out var tag))
        {
            request.Headers.IfNoneMatch.Add(tag);
        }

        if (lastModified is { } lm)
        {
            request.Headers.IfModifiedSince = lm;
        }

        try
        {
            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeoutCts.Token).ConfigureAwait(false);

            if (response.StatusCode == HttpStatusCode.NotModified)
            {
                return new FetchResult { Status = FetchStatus.NotModified, ETag = etag, LastModified = lastModified };
            }

            if (!response.IsSuccessStatusCode)
            {
                var code = (int)response.StatusCode;
                _logger.LogWarning("Fetching {Url} returned HTTP {Status}.", Redaction.ForLog(url), code);
                return FetchResult.Fail(code switch
                {
                    404 or 410 => SyncErrorKind.NotFound,
                    401 or 403 => SyncErrorKind.AccessDenied,
                    >= 500 => SyncErrorKind.ServerError,
                    _ => SyncErrorKind.HttpError,
                }, code);
            }

            if (response.Content.Headers.ContentLength is { } length && length > _options.MaxBytes)
            {
                return FetchResult.Fail(SyncErrorKind.TooLarge);
            }

            var content = await ReadLimitedAsync(response.Content, _options.MaxBytes, timeoutCts.Token).ConfigureAwait(false);
            if (content is null)
            {
                return FetchResult.Fail(SyncErrorKind.TooLarge);
            }

            if (!IcsCalendar.LooksLikeICalendar(content))
            {
                // Typical for wrong links: an HTML sign-in or error page with HTTP 200.
                return FetchResult.Fail(SyncErrorKind.InvalidContent);
            }

            return new FetchResult
            {
                Status = FetchStatus.Ok,
                Content = content,
                ETag = response.Headers.ETag?.ToString(),
                LastModified = response.Content.Headers.LastModified,
            };
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return FetchResult.Fail(SyncErrorKind.Timeout);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogInformation("Network error fetching {Url}: {Message}", Redaction.ForLog(url), ex.HttpRequestError);
            return FetchResult.Fail(SyncErrorKind.Network);
        }
        catch (IOException)
        {
            return FetchResult.Fail(SyncErrorKind.Network);
        }
    }

    private static async Task<string?> ReadLimitedAsync(HttpContent content, long maxBytes, CancellationToken ct)
    {
        await using var stream = await content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await stream.ReadAsync(chunk, ct).ConfigureAwait(false)) > 0)
        {
            if (buffer.Length + read > maxBytes)
            {
                return null;
            }

            buffer.Write(chunk, 0, read);
        }

        // RFC 5545 mandates UTF-8.
        return Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
    }
}
