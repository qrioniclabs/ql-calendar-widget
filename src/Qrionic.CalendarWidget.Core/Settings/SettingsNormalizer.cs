using System.Globalization;
using Qrionic.CalendarWidget.Core.Ics;
using Qrionic.CalendarWidget.Core.Input;
using Qrionic.CalendarWidget.Core.Reminders;
using Qrionic.CalendarWidget.Core.Security;

namespace Qrionic.CalendarWidget.Core.Settings;

/// <summary>
/// Validates and repairs settings so the rest of the app can trust them. Settings files are
/// user-editable and may be hand-edited, outdated or partially corrupt.
/// </summary>
public static class SettingsNormalizer
{
    public const int MinDays = 1;
    public const int MaxDays = 90;
    public const int MinRefreshMinutes = 1;
    public const int MaxRefreshMinutes = 24 * 60;
    public const int MaxSources = 50;
    public const int MaxNameLength = 100;
    public const int MaxVisualThemeLength = 120;
    public const int MaxAiModelLength = 200;

    public static readonly IReadOnlyList<string> SupportedLanguages = ["en", "de", "fr"];

    /// <summary>Normalizes in place and returns a list of human-readable fixes (for logging).</summary>
    public static IReadOnlyList<string> Normalize(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var fixes = new List<string>();

        if (settings.SchemaVersion != AppSettings.CurrentSchemaVersion)
        {
            fixes.Add($"Schema version {settings.SchemaVersion} migrated to {AppSettings.CurrentSchemaVersion}.");
            settings.SchemaVersion = AppSettings.CurrentSchemaVersion;
        }

        var language = settings.Language?.Trim().ToLowerInvariant();
        if (language != LanguageSetting.System && !SupportedLanguages.Contains(language))
        {
            fixes.Add($"Unknown language '{settings.Language}' reset to system.");
            language = LanguageSetting.System;
        }

        settings.Language = language!;

        if (!IsValidFormatCulture(settings.FormatCulture))
        {
            fixes.Add($"Unknown format culture '{settings.FormatCulture}' reset to system.");
            settings.FormatCulture = LanguageSetting.System;
        }

        if (!Enum.IsDefined(settings.ClockFormat))
        {
            settings.ClockFormat = ClockFormat.System;
            fixes.Add("Invalid clock format reset.");
        }

        if (!Enum.IsDefined(settings.Theme))
        {
            settings.Theme = ThemeMode.System;
            fixes.Add("Invalid theme reset.");
        }

        var visualTheme = settings.VisualTheme?.Trim();
        if (string.IsNullOrEmpty(visualTheme) || visualTheme.Length > MaxVisualThemeLength || visualTheme.Any(char.IsControl))
        {
            if (!string.IsNullOrEmpty(visualTheme))
            {
                fixes.Add("Invalid visual theme reset to default.");
            }

            visualTheme = "default";
        }

        settings.VisualTheme = visualTheme;

        if (!Enum.IsDefined(settings.ProgressStyle))
        {
            settings.ProgressStyle = ProgressStyle.Stripe;
            fixes.Add("Invalid progress style reset.");
        }

        settings.DaysAhead = Clamp(settings.DaysAhead, MinDays, MaxDays, nameof(settings.DaysAhead), fixes);
        settings.RefreshMinutes = Clamp(settings.RefreshMinutes, MinRefreshMinutes, MaxRefreshMinutes, nameof(settings.RefreshMinutes), fixes);
        settings.DefaultReminderMinutes = Clamp(settings.DefaultReminderMinutes, 0, ReminderPlanner.MaxDefaultMinutes, nameof(settings.DefaultReminderMinutes), fixes);
        settings.GlassOpacity = ClampDouble(settings.GlassOpacity, 0, 1, 0.6);
        settings.FontScale = ClampDouble(settings.FontScale, 0.8, 1.5, 1.0);

        // Off by default; null comes from settings files written before the shortcut existed.
        if (Hotkey.TryParse(settings.Hotkey, out var hotkey))
        {
            settings.Hotkey = hotkey.ToString();
        }
        else
        {
            if (!string.IsNullOrEmpty(settings.Hotkey))
            {
                fixes.Add("Invalid shortcut switched off.");
            }

            settings.Hotkey = string.Empty;
        }

        settings.Ai ??= new AiSettings();
        settings.Ai.Endpoint = settings.Ai.Endpoint?.Trim() ?? string.Empty;
        if (settings.Ai.Endpoint.Length > 0 && !AiEndpointValidator.Validate(settings.Ai.Endpoint).IsValid)
        {
            settings.Ai.Endpoint = string.Empty;
            fixes.Add("Invalid AI address removed.");
        }

        var model = new string((settings.Ai.Model ?? string.Empty).Where(c => !char.IsControl(c)).ToArray()).Trim();
        settings.Ai.Model = model.Length > MaxAiModelLength ? model[..MaxAiModelLength] : model;

        if (settings.Window is { } w && (w.Width < 120 || w.Height < 120 || w.Width > 10000 || w.Height > 10000))
        {
            fixes.Add("Implausible window placement discarded.");
            settings.Window = null;
        }

        settings.Sources ??= [];
        var ids = new HashSet<Guid>();
        var cleaned = new List<CalendarSourceSettings>();
        foreach (var source in settings.Sources)
        {
            if (source is null)
            {
                continue;
            }

            if (cleaned.Count >= MaxSources)
            {
                fixes.Add($"More than {MaxSources} calendars; the rest were dropped.");
                break;
            }

            if (source.Id == Guid.Empty || !ids.Add(source.Id))
            {
                source.Id = Guid.NewGuid();
                ids.Add(source.Id);
                fixes.Add("Calendar with missing/duplicate id got a new id.");
            }

            source.Name = (source.Name ?? string.Empty).Trim();
            if (source.Name.Length > MaxNameLength)
            {
                source.Name = source.Name[..MaxNameLength];
            }

            if (!Enum.IsDefined(source.Kind))
            {
                source.Kind = CalendarSourceKind.IcsUrl;
            }

            if (CssColor.TryParse(source.Color, out var hex))
            {
                source.Color = hex;
            }
            else
            {
                source.Color = Palette.Default[cleaned.Count % Palette.Default.Count];
                fixes.Add("Invalid calendar colour replaced.");
            }

            cleaned.Add(source);
        }

        settings.Sources = cleaned;
        return fixes;
    }

    public static bool IsValidFormatCulture(string? name)
    {
        if (string.IsNullOrWhiteSpace(name) || name == LanguageSetting.System)
        {
            return name == LanguageSetting.System;
        }

        try
        {
            var culture = CultureInfo.GetCultureInfo(name, predefinedOnly: true);
            return !culture.IsNeutralCulture;
        }
        catch (CultureNotFoundException)
        {
            return false;
        }
    }

    private static int Clamp(int value, int min, int max, string name, List<string> fixes)
    {
        if (value < min || value > max)
        {
            fixes.Add($"{name}={value} clamped to [{min}, {max}].");
            return Math.Clamp(value, min, max);
        }

        return value;
    }

    private static double ClampDouble(double value, double min, double max, double fallback) =>
        double.IsFinite(value) ? Math.Clamp(value, min, max) : fallback;
}
