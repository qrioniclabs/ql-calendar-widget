using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Qrionic.CalendarWidget.Core.Settings;

/// <summary>Result of loading settings from disk.</summary>
public sealed record SettingsLoadResult(AppSettings Settings, bool WasReset, IReadOnlyList<string> Fixes);

/// <summary>
/// Loads and saves <see cref="AppSettings"/> as JSON.
/// Writes are atomic (temp file + replace) and keep one backup; a corrupt file is moved aside
/// instead of being overwritten, so the user never silently loses configuration.
/// </summary>
public sealed class SettingsStore
{
    public const string FileName = "settings.json";

    private readonly string _path;
    private readonly string _backupPath;
    private readonly ILogger _logger;
    private readonly Lock _writeGate = new();

    public SettingsStore(string directory, ILogger<SettingsStore>? logger = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        Directory = directory;
        _path = Path.Combine(directory, FileName);
        _backupPath = _path + ".bak";
        _logger = (ILogger?)logger ?? NullLogger.Instance;
    }

    public string Directory { get; }

    public string FilePath => _path;

    public SettingsLoadResult Load()
    {
        if (!File.Exists(_path))
        {
            var fresh = new AppSettings();
            return new SettingsLoadResult(fresh, false, SettingsNormalizer.Normalize(fresh));
        }

        if (TryRead(_path, out var settings, out var error))
        {
            return new SettingsLoadResult(settings, false, SettingsNormalizer.Normalize(settings));
        }

        _logger.LogWarning("Settings file is unreadable ({Error}); trying backup.", error);
        QuarantineCorruptFile();

        if (File.Exists(_backupPath) && TryRead(_backupPath, out var backup, out _))
        {
            return new SettingsLoadResult(backup, true, SettingsNormalizer.Normalize(backup));
        }

        var defaults = new AppSettings();
        return new SettingsLoadResult(defaults, true, SettingsNormalizer.Normalize(defaults));
    }

    public void Save(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var json = JsonSerializer.Serialize(settings, SettingsJsonContext.Default.AppSettings);

        lock (_writeGate)
        {
            System.IO.Directory.CreateDirectory(Directory);
            var tmp = _path + ".tmp";
            File.WriteAllText(tmp, json);

            if (File.Exists(_path))
            {
                // Atomic on NTFS; previous version becomes the backup.
                File.Replace(tmp, _path, _backupPath, ignoreMetadataErrors: true);
            }
            else
            {
                File.Move(tmp, _path);
            }
        }
    }

    internal static bool TryRead(string path, out AppSettings settings, out string? error)
    {
        try
        {
            var json = File.ReadAllText(path);
            settings = JsonSerializer.Deserialize(json, SettingsJsonContext.Default.AppSettings) ?? new AppSettings();
            error = null;
            return true;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            settings = new AppSettings();
            error = ex.GetType().Name;
            return false;
        }
    }

    private void QuarantineCorruptFile()
    {
        try
        {
            var target = Path.Combine(Directory, $"settings.corrupt-{DateTime.Now:yyyyMMdd-HHmmss}.json");
            File.Move(_path, target, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Could not move corrupt settings file aside.");
        }
    }
}

[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true)]
[JsonSerializable(typeof(AppSettings))]
internal sealed partial class SettingsJsonContext : JsonSerializerContext;
