using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Qrionic.CalendarWidget.Core.Theming;
using Windows.UI;

namespace Qrionic.CalendarWidget.App.Theming;

/// <summary>
/// Puts a visual theme into effect by overwriting the <c>Widget.*</c> tokens of
/// <c>Themes/Default.xaml</c> in place. Only whitelisted, validated values from
/// <see cref="ThemeDefinition"/> are written: theme files never become XAML.
/// </summary>
/// <remarks>
/// Brushes are changed by setting their <see cref="SolidColorBrush.Color"/>, which updates every
/// element that uses them at once. Colours and opacities are replaced in the light/dark
/// dictionaries; shared values (font, sizes, shapes) are served by <see cref="Lookup"/>. Both are picked
/// up when the widget re-reads its tokens and rebuilds its rows.
/// The high-contrast dictionary is never touched: it always follows the system colours.
/// </remarks>
internal sealed class ThemeApplier
{
    private const string DefaultSource = "ms-appx:///Themes/Default.xaml";

    private static readonly Dictionary<string, object> SharedOverrides = new(StringComparer.Ordinal);
    private readonly ResourceDictionary _light;
    private readonly ResourceDictionary _dark;
    private readonly Dictionary<string, object> _baseLight = [];
    private readonly Dictionary<string, object> _baseDark = [];

    public ThemeApplier(ResourceDictionary appResources)
    {
        var root = appResources.MergedDictionaries.FirstOrDefault(d => d.ContainsKey("Widget.StripeWidth"))
            ?? throw new InvalidOperationException($"{DefaultSource} is not merged into the app resources.");
        _light = (ResourceDictionary)root.ThemeDictionaries["Light"];
        _dark = (ResourceDictionary)root.ThemeDictionaries["Dark"];

        // Remember the standard values, so switching back (or a partial theme) restores them.
        foreach (var token in ThemeTokens.All)
        {
            if (token.PerMode)
            {
                _baseLight[token.ResourceKey] = Snapshot(_light[token.ResourceKey]);
                _baseDark[token.ResourceKey] = Snapshot(_dark[token.ResourceKey]);
            }
        }
    }

    /// <summary>Id of the theme in effect (<see cref="ThemeLibrary.DefaultId"/> for the standard theme).</summary>
    public string CurrentId { get; private set; } = ThemeLibrary.DefaultId;

    /// <summary>Applies <paramref name="theme"/>, or the standard theme when null.</summary>
    public void Apply(ThemeDefinition? theme)
    {
        foreach (var token in ThemeTokens.All)
        {
            if (token.PerMode)
            {
                Write(_light, token, theme?.Get(token, dark: false), _baseLight[token.ResourceKey]);
                Write(_dark, token, theme?.Get(token, dark: true), _baseDark[token.ResourceKey]);
            }
            else
            {
                WriteShared(token, theme?.Get(token, dark: false));
            }
        }

        CurrentId = theme?.Id ?? ThemeLibrary.DefaultId;
    }

    /// <summary>
    /// A shared token (font, size, shape) as the theme sets it, else the standard value from the
    /// resources. Shared tokens are read in code only (<c>TypographyViewModel</c>).
    /// </summary>
    public static object? Lookup(string key) =>
        SharedOverrides.TryGetValue(key, out var value) ? value
        : Application.Current.Resources.TryGetValue(key, out var resource) ? resource
        : null;

    // WinUI refuses some runtime writes to the resource dictionaries (fonts, strings, and anything in
    // Default.xaml's own dictionary), so shared values stay in a plain dictionary.
    private static void WriteShared(ThemeToken token, ThemeValue? value)
    {
        object? resource = value switch
        {
            ThemeNumberValue n => n.Value,
            ThemeFontValue f => f.Families,
            ThemeBoxValue b when token.Kind == ThemeTokenKind.CornerRadius => new CornerRadius(b.First, b.Second, b.Third, b.Fourth),
            ThemeBoxValue b => new Thickness(b.First, b.Second, b.Third, b.Fourth),
            _ => null,
        };

        if (resource is null)
        {
            SharedOverrides.Remove(token.ResourceKey);
        }
        else
        {
            SharedOverrides[token.ResourceKey] = resource;
        }
    }

    private static void Write(ResourceDictionary dictionary, ThemeToken token, ThemeValue? value, object fallback)
    {
        var key = token.ResourceKey;
        var existing = dictionary[key];
        switch (existing)
        {
            case SolidColorBrush brush:
                brush.Color = value is ThemeColorValue c ? ToColor(c) : (Color)fallback;
                break;
            case Color:
                dictionary[key] = value is ThemeColorValue color ? ToColor(color) : fallback;
                break;
            case double:
                dictionary[key] = value is ThemeNumberValue n ? n.Value : fallback;
                break;
            default:
                throw new InvalidOperationException($"Token {key} has an unsupported resource type.");
        }
    }

    // Value copies of the standard resources (brushes are mutated later, so keep their colour).
    private static object Snapshot(object resource) => resource switch
    {
        SolidColorBrush brush => brush.Color,
        _ => resource,
    };

    private static Color ToColor(ThemeColorValue c) => Color.FromArgb(c.A, c.R, c.G, c.B);
}
