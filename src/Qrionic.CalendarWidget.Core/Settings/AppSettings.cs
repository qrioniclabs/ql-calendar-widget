namespace Qrionic.CalendarWidget.Core.Settings;

/// <summary>Light/dark handling of the UI.</summary>
public enum ThemeMode
{
    System,
    Light,
    Dark,
}

/// <summary>12/24-hour clock preference.</summary>
public enum ClockFormat
{
    /// <summary>Use the pattern of the selected format culture (Windows regional settings by default).</summary>
    System,
    H24,
    H12,
}

/// <summary>How a running event shows how far it has progressed.</summary>
public enum ProgressStyle
{
    /// <summary>The colour stripe fills from the top; the rest of it stays faded.</summary>
    Stripe,

    /// <summary>The card fills lightly with the event colour from the left.</summary>
    Fill,

    /// <summary>No progress indicator.</summary>
    Off,
}

/// <summary>Kind of calendar source. Only <see cref="IcsUrl"/> is implemented in the MVP.</summary>
public enum CalendarSourceKind
{
    IcsUrl,
}

/// <summary>
/// Persisted user settings. Plain mutable POCO for System.Text.Json; always run
/// <see cref="SettingsNormalizer.Normalize"/> after loading or editing.
/// </summary>
public sealed class AppSettings
{
    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary><c>system</c>, <c>en</c>, <c>de</c> or <c>fr</c>.</summary>
    public string Language { get; set; } = LanguageSetting.System;

    /// <summary><c>system</c> or a .NET culture name (e.g. <c>de-DE</c>) used for date/time formats.</summary>
    public string FormatCulture { get; set; } = LanguageSetting.System;

    public ClockFormat ClockFormat { get; set; } = ClockFormat.System;

    public ThemeMode Theme { get; set; } = ThemeMode.System;

    /// <summary>
    /// Visual theme (fonts, colours, shapes): <c>default</c>, a built-in theme (<c>hacker</c>,
    /// <c>matrix</c>, <c>desert</c>) or <c>user:</c> plus the name of a file in the themes folder.
    /// </summary>
    public string VisualTheme { get; set; } = "default";

    /// <summary>Days shown including today.</summary>
    public int DaysAhead { get; set; } = 14;

    /// <summary>Automatic refresh interval in minutes.</summary>
    public int RefreshMinutes { get; set; } = 10;

    /// <summary>Strength of the glass tint, 0 (very transparent) .. 1 (almost opaque).</summary>
    public double GlassOpacity { get; set; } = 0.6;

    /// <summary>Text scale factor, 0.8 .. 1.5.</summary>
    public double FontScale { get; set; } = 1.0;

    public bool ShowPastEventsToday { get; set; } = true;

    /// <summary>Compact view: one line per event (time and title), no end time or place.</summary>
    public bool CompactView { get; set; }

    /// <summary>Progress indicator of running events.</summary>
    public ProgressStyle ProgressStyle { get; set; } = ProgressStyle.Stripe;

    /// <summary>When locked, the widget can neither be moved nor resized.</summary>
    public bool Locked { get; set; }

    /// <summary>Look for new versions on GitHub Releases (installed app only).</summary>
    public bool CheckForUpdates { get; set; } = true;

    /// <summary>Show the icon in the notification area. Without it, the widget's toolbar menu does the same.</summary>
    public bool ShowTrayIcon { get; set; } = true;

    /// <summary>
    /// Global shortcut that brings the widget to the front, for example <c>Ctrl+Alt+K</c>. Empty (the
    /// default) for none. See <see cref="Input.Hotkey"/>.
    /// </summary>
    public string Hotkey { get; set; } = string.Empty;

    /// <summary>Show calendar reminders as Windows notifications.</summary>
    public bool RemindersEnabled { get; set; } = true;

    /// <summary>Reminder in minutes before events that have none of their own; 0 = none.</summary>
    public int DefaultReminderMinutes { get; set; } = 15;

    /// <summary>Access to the AI assistant.</summary>
    public AiSettings Ai { get; set; } = new();

    public WindowPlacement? Window { get; set; }

    public List<CalendarSourceSettings> Sources { get; set; } = [];
}

/// <summary>Access to an AI service with an OpenAI-compatible API. Off until the user switches it on.</summary>
public sealed class AiSettings
{
    /// <summary>Shows the AI button in the widget toolbar.</summary>
    public bool Enabled { get; set; }

    /// <summary>Base address of the API (https only), or empty.</summary>
    public string Endpoint { get; set; } = string.Empty;

    /// <summary>Model name as the provider spells it.</summary>
    public string Model { get; set; } = string.Empty;

    /// <summary>The API key, encrypted for the current Windows user (DPAPI). Never store it in clear text.</summary>
    public string? ProtectedApiKey { get; set; }
}

/// <summary>Widget window bounds in physical screen pixels.</summary>
public sealed class WindowPlacement
{
    public int X { get; set; }

    public int Y { get; set; }

    public int Width { get; set; }

    public int Height { get; set; }
}

/// <summary>One configured calendar.</summary>
public sealed class CalendarSourceSettings
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public CalendarSourceKind Kind { get; set; } = CalendarSourceKind.IcsUrl;

    public string Name { get; set; } = string.Empty;

    /// <summary>Calendar colour as <c>#RRGGBB</c>.</summary>
    public string Color { get; set; } = Palette.Default[0];

    public bool Enabled { get; set; } = true;

    /// <summary>
    /// The ICS URL, encrypted for the current Windows user (DPAPI). Private ICS links are
    /// credentials: anyone holding them can read the calendar. Never store them in clear text.
    /// </summary>
    public string? ProtectedUrl { get; set; }
}

/// <summary>Constants for language-like settings.</summary>
public static class LanguageSetting
{
    public const string System = "system";
}

/// <summary>Default calendar colours offered in the UI.</summary>
public static class Palette
{
    public static readonly IReadOnlyList<string> Default =
    [
        "#3B82F6", // blue
        "#10B981", // emerald
        "#F59E0B", // amber
        "#EF4444", // red
        "#8B5CF6", // violet
        "#EC4899", // pink
        "#14B8A6", // teal
        "#F97316", // orange
        "#6366F1", // indigo
        "#84CC16", // lime
        "#06B6D4", // cyan
        "#64748B", // slate
    ];
}
