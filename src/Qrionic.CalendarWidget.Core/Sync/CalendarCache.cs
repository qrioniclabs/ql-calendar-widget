using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Qrionic.CalendarWidget.Core.Security;

namespace Qrionic.CalendarWidget.Core.Sync;

/// <summary>Metadata stored next to a cached calendar (contains no secrets).</summary>
public sealed record CacheMetadata
{
    public string? ETag { get; init; }

    public DateTimeOffset? LastModified { get; init; }

    public DateTimeOffset FetchedAtUtc { get; init; }

    /// <summary>Short hash of the source URL; a cache entry is only valid for the same URL.</summary>
    public string UrlHash { get; init; } = string.Empty;
}

public sealed record CacheEntry(string Content, CacheMetadata Metadata);

public interface ICalendarCache
{
    CacheEntry? TryLoad(Guid sourceId, Uri url);

    void Save(Guid sourceId, Uri url, string content, CacheMetadata metadata);

    void Delete(Guid sourceId);
}

/// <summary>
/// Keeps the last good ICS document per calendar so the widget works offline and starts
/// instantly. Calendar content is personal data: it is stored encrypted (DPAPI).
/// </summary>
public sealed class CalendarCache : ICalendarCache
{
    private readonly string _directory;
    private readonly ISecretProtector _protector;
    private readonly ILogger _logger;

    public CalendarCache(string directory, ISecretProtector protector, ILogger<CalendarCache>? logger = null)
    {
        _directory = directory;
        _protector = protector;
        _logger = (ILogger?)logger ?? NullLogger.Instance;
    }

    public static string HashUrl(Uri url)
    {
        ArgumentNullException.ThrowIfNull(url);
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(url.AbsoluteUri));
        return Convert.ToHexString(hash, 0, 8);
    }

    public CacheEntry? TryLoad(Guid sourceId, Uri url)
    {
        var (dataPath, metaPath) = Paths(sourceId);
        try
        {
            if (!File.Exists(dataPath) || !File.Exists(metaPath))
            {
                return null;
            }

            var meta = JsonSerializer.Deserialize(File.ReadAllText(metaPath), CacheJsonContext.Default.CacheMetadata);
            if (meta is null || meta.UrlHash != HashUrl(url))
            {
                return null;
            }

            var content = Encoding.UTF8.GetString(_protector.UnprotectBytes(File.ReadAllBytes(dataPath)));
            return new CacheEntry(content, meta);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or SecretUnavailableException)
        {
            _logger.LogWarning("Cache for calendar {Id} is unusable ({Error}); ignoring it.", sourceId, ex.GetType().Name);
            return null;
        }
    }

    public void Save(Guid sourceId, Uri url, string content, CacheMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        var (dataPath, metaPath) = Paths(sourceId);
        try
        {
            Directory.CreateDirectory(_directory);
            WriteAtomic(dataPath, _protector.ProtectBytes(Encoding.UTF8.GetBytes(content)));
            var meta = metadata with { UrlHash = HashUrl(url) };
            WriteAtomic(metaPath, JsonSerializer.SerializeToUtf8Bytes(meta, CacheJsonContext.Default.CacheMetadata));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Could not write cache for calendar {Id}.", sourceId);
        }
    }

    public void Delete(Guid sourceId)
    {
        var (dataPath, metaPath) = Paths(sourceId);
        TryDelete(dataPath);
        TryDelete(metaPath);
    }

    private (string Data, string Meta) Paths(Guid id) =>
        (Path.Combine(_directory, $"{id:N}.ics.bin"), Path.Combine(_directory, $"{id:N}.meta.json"));

    private static void WriteAtomic(string path, byte[] bytes)
    {
        var tmp = path + ".tmp";
        File.WriteAllBytes(tmp, bytes);
        File.Move(tmp, path, overwrite: true);
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Best effort.
        }
    }
}

[JsonSerializable(typeof(CacheMetadata))]
internal sealed partial class CacheJsonContext : JsonSerializerContext;
