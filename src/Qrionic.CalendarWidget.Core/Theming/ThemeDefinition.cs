namespace Qrionic.CalendarWidget.Core.Theming;

/// <summary>A validated token value from a theme file.</summary>
public abstract record ThemeValue;

/// <summary>An ARGB colour.</summary>
public sealed record ThemeColorValue(byte A, byte R, byte G, byte B) : ThemeValue;

/// <summary>A number (size or opacity).</summary>
public sealed record ThemeNumberValue(double Value) : ThemeValue;

/// <summary>Four numbers: a thickness (left, top, right, bottom) or a corner radius (clockwise from top left).</summary>
public sealed record ThemeBoxValue(double First, double Second, double Third, double Fourth) : ThemeValue;

/// <summary>A comma-separated list of font family names, already checked for safe characters.</summary>
public sealed record ThemeFontValue(string Families) : ThemeValue;

/// <summary>
/// A parsed visual theme: only the tokens it sets. Everything else keeps the value of the
/// standard theme (<c>Themes/Default.xaml</c>).
/// </summary>
public sealed class ThemeDefinition
{
    private readonly IReadOnlyDictionary<string, ThemeValue> _light;
    private readonly IReadOnlyDictionary<string, ThemeValue> _dark;
    private readonly IReadOnlyDictionary<string, ThemeValue> _shared;

    internal ThemeDefinition(string id, string name, string? author, bool isBuiltIn,
        IReadOnlyDictionary<string, ThemeValue> light, IReadOnlyDictionary<string, ThemeValue> dark, IReadOnlyDictionary<string, ThemeValue> shared)
    {
        Id = id;
        Name = name;
        Author = author;
        IsBuiltIn = isBuiltIn;
        _light = light;
        _dark = dark;
        _shared = shared;
    }

    /// <summary>Stored in the settings: the built-in name (<c>hacker</c>) or <c>user:</c> plus the file name.</summary>
    public string Id { get; }

    /// <summary>Display name (plain text, sanitized).</summary>
    public string Name { get; }

    public string? Author { get; }

    public bool IsBuiltIn { get; }

    /// <summary>Number of values the theme sets (light, dark and shared together).</summary>
    public int Count => _light.Count + _dark.Count + _shared.Count;

    /// <summary>The theme's value for a token in the given mode, or null to keep the standard value.</summary>
    public ThemeValue? Get(ThemeToken token, bool dark)
    {
        ArgumentNullException.ThrowIfNull(token);
        if (!token.PerMode)
        {
            return _shared.GetValueOrDefault(token.Name);
        }

        return (dark ? _dark : _light).GetValueOrDefault(token.Name);
    }
}
