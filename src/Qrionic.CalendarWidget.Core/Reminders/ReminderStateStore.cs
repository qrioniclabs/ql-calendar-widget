using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Qrionic.CalendarWidget.Core.Reminders;

/// <summary>What happened to a reminder.</summary>
public enum ReminderStatus
{
    /// <summary>Shown or dismissed: it does not come again.</summary>
    Done,

    /// <summary>Snoozed: it comes again at <see cref="ReminderEntry.SnoozedUntil"/>.</summary>
    Snoozed,
}

/// <summary>Stored state of one reminder. Times are wall clock.</summary>
public sealed class ReminderEntry
{
    public ReminderStatus Status { get; set; }

    public DateTime? SnoozedUntil { get; set; }

    /// <summary>The entry is dropped after this moment (the event is long over).</summary>
    public DateTime Expires { get; set; }
}

/// <summary>Read access to reminder state, for <see cref="ReminderPlanner.Due"/>.</summary>
public interface IReminderStateLookup
{
    bool TryGet(string key, [NotNullWhen(true)] out ReminderEntry? entry);
}

/// <summary>
/// Remembers which reminders were shown, dismissed or snoozed, in <c>reminders.json</c>.
/// Holds only hashed keys and times, never titles or other calendar text. Losing the file is
/// harmless: at worst a reminder of the last 24 hours shows once more.
/// Not thread-safe; use it from one thread.
/// </summary>
public sealed class ReminderStateStore : IReminderStateLookup
{
    public const string FileName = "reminders.json";
    public const int CurrentSchemaVersion = 1;

    /// <summary>Entries stay this long after their event ended.</summary>
    public static readonly TimeSpan Retention = TimeSpan.FromDays(2);

    private const int MaxEntries = 5000;

    private readonly string _path;
    private readonly ILogger _logger;
    private Dictionary<string, ReminderEntry> _entries = new(StringComparer.Ordinal);
    private bool _dirty;

    public ReminderStateStore(string directory, ILogger<ReminderStateStore>? logger = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        Directory = directory;
        _path = Path.Combine(directory, FileName);
        _logger = (ILogger?)logger ?? NullLogger.Instance;
    }

    public string Directory { get; }

    public int Count => _entries.Count;

    /// <summary>Unsaved changes exist.</summary>
    public bool IsDirty => _dirty;

    public bool TryGet(string key, [NotNullWhen(true)] out ReminderEntry? entry) => _entries.TryGetValue(key, out entry);

    /// <summary>Loads the file (a missing or broken file means "nothing remembered yet").</summary>
    public void Load(DateTime now)
    {
        _entries = new Dictionary<string, ReminderEntry>(StringComparer.Ordinal);
        _dirty = false;
        if (!File.Exists(_path))
        {
            return;
        }

        try
        {
            var file = JsonSerializer.Deserialize(File.ReadAllText(_path), ReminderJsonContext.Default.ReminderStateFile);
            foreach (var (key, entry) in file?.Entries ?? [])
            {
                if (IsValidKey(key) && entry is not null && Enum.IsDefined(entry.Status))
                {
                    _entries[key] = entry;
                }
            }
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            _logger.LogWarning("Reminder state is unreadable ({Error}); starting fresh.", ex.GetType().Name);
            _dirty = true;
        }

        Prune(now);
    }

    /// <summary>The reminder was shown or dismissed and does not come again.</summary>
    public void MarkDone(string key, DateTime expires)
    {
        _entries[key] = new ReminderEntry { Status = ReminderStatus.Done, Expires = expires };
        _dirty = true;
    }

    /// <summary>The reminder comes again at <paramref name="until"/>.</summary>
    public void Snooze(string key, DateTime until, DateTime expires)
    {
        _entries[key] = new ReminderEntry
        {
            Status = ReminderStatus.Snoozed,
            SnoozedUntil = until,
            Expires = expires > until ? expires : until + Retention,
        };
        _dirty = true;
    }

    /// <summary>Drops expired entries, and the oldest ones beyond the size limit.</summary>
    public void Prune(DateTime now)
    {
        var remove = _entries.Where(e => e.Value.Expires <= now).Select(e => e.Key).ToList();
        var surplus = _entries.Count - remove.Count - MaxEntries;
        if (surplus > 0)
        {
            remove.AddRange(_entries.Where(e => e.Value.Expires > now).OrderBy(e => e.Value.Expires).Take(surplus).Select(e => e.Key));
        }

        foreach (var key in remove)
        {
            _entries.Remove(key);
        }

        _dirty |= remove.Count > 0;
    }

    /// <summary>Writes the file if something changed (atomic: temp file, then replace).</summary>
    public void Save()
    {
        if (!_dirty)
        {
            return;
        }

        var json = JsonSerializer.Serialize(
            new ReminderStateFile { SchemaVersion = CurrentSchemaVersion, Entries = _entries },
            ReminderJsonContext.Default.ReminderStateFile);
        System.IO.Directory.CreateDirectory(Directory);
        var tmp = _path + ".tmp";
        File.WriteAllText(tmp, json);
        File.Move(tmp, _path, overwrite: true);
        _dirty = false;
    }

    private static bool IsValidKey(string key) =>
        key.Length == 32 && key.All(c => c is (>= '0' and <= '9') or (>= 'a' and <= 'f'));
}

/// <summary>On-disk shape of <c>reminders.json</c>.</summary>
public sealed class ReminderStateFile
{
    public int SchemaVersion { get; set; } = ReminderStateStore.CurrentSchemaVersion;

    public Dictionary<string, ReminderEntry> Entries { get; set; } = [];
}

[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(ReminderStateFile))]
internal sealed partial class ReminderJsonContext : JsonSerializerContext;
