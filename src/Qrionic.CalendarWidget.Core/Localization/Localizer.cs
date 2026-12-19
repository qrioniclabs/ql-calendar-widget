using System.Globalization;
using System.Resources;
using Qrionic.CalendarWidget.Core.Settings;

namespace Qrionic.CalendarWidget.Core.Localization;

/// <summary>
/// Resolves UI strings for the selected UI language. The language can be switched at runtime
/// without touching the thread cultures (which keep the Windows regional format).
/// </summary>
public sealed class Localizer
{
    private static readonly ResourceManager Resources =
        new("Qrionic.CalendarWidget.Core.Localization.Strings", typeof(Localizer).Assembly);

    public Localizer(string languageSetting, CultureInfo systemUiCulture)
    {
        SystemUiCulture = systemUiCulture;
        Culture = Resolve(languageSetting, systemUiCulture);
    }

    /// <summary>Raised after <see cref="SetLanguage"/> changed the effective language.</summary>
    public event EventHandler? LanguageChanged;

    public CultureInfo SystemUiCulture { get; }

    /// <summary>Effective UI culture (<c>en</c>, <c>de</c> or <c>fr</c>).</summary>
    public CultureInfo Culture { get; private set; }

    public string this[string key] => Get(key);

    /// <summary>Maps a language setting (<c>system</c>, <c>en</c>, <c>de</c>, <c>fr</c>) to a supported culture.</summary>
    public static CultureInfo Resolve(string? languageSetting, CultureInfo systemUiCulture)
    {
        ArgumentNullException.ThrowIfNull(systemUiCulture);
        var name = string.IsNullOrWhiteSpace(languageSetting) || languageSetting == LanguageSetting.System
            ? systemUiCulture.TwoLetterISOLanguageName
            : languageSetting;

        return SettingsNormalizer.SupportedLanguages.Contains(name, StringComparer.OrdinalIgnoreCase)
            ? CultureInfo.GetCultureInfo(name.ToLowerInvariant())
            : CultureInfo.GetCultureInfo("en");
    }

    public void SetLanguage(string languageSetting)
    {
        var next = Resolve(languageSetting, SystemUiCulture);
        if (next.Name == Culture.Name)
        {
            return;
        }

        Culture = next;
        LanguageChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Returns the string or <c>[key]</c> if it does not exist (visible, never throws).</summary>
    public string Get(string key)
    {
        try
        {
            return Resources.GetString(key, Culture) ?? $"[{key}]";
        }
        catch (MissingManifestResourceException)
        {
            return $"[{key}]";
        }
    }

    public string Format(string key, params object?[] args) =>
        string.Format(Culture, Get(key), args);

    /// <summary>All keys of the neutral (English) resources; used by tests and tooling.</summary>
    public static IReadOnlyCollection<string> GetKeys(CultureInfo culture)
    {
        var set = Resources.GetResourceSet(culture, createIfNotExists: true, tryParents: false);
        if (set is null)
        {
            return [];
        }

        var keys = new List<string>();
        foreach (System.Collections.DictionaryEntry entry in set)
        {
            keys.Add((string)entry.Key);
        }

        return keys;
    }
}
