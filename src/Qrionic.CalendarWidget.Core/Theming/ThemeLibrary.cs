using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Qrionic.CalendarWidget.Core.Theming;

/// <summary>
/// The visual themes on offer: the standard theme (no file, <see cref="DefaultId"/>), the built-in
/// themes shipped inside this assembly and the user's own theme files (<c>themes\*.xml</c> next to
/// the settings). User themes are read once per <see cref="Load"/>, i.e. at start-up and when the
/// settings window opens.
/// </summary>
public sealed class ThemeLibrary
{
    public const string DefaultId = "default";

    /// <summary>Prefix of user theme ids; the rest is the file name without extension.</summary>
    public const string UserPrefix = "user:";

    public const int MaxUserThemes = 50;

    // Display order of the built-in themes (file names in Theming/BuiltIn).
    private static readonly string[] BuiltInIds = ["hacker", "matrix", "desert"];

    private static readonly Lazy<IReadOnlyList<ThemeDefinition>> BuiltInThemes = new(LoadBuiltIn);

    private ThemeLibrary(IReadOnlyList<ThemeDefinition> themes) => Themes = themes;

    /// <summary>Themes shipped with the app, in display order.</summary>
    public static IReadOnlyList<ThemeDefinition> BuiltIn => BuiltInThemes.Value;

    /// <summary>Built-in themes first, then user themes by name. The standard theme is not listed.</summary>
    public IReadOnlyList<ThemeDefinition> Themes { get; }

    /// <summary>Reads the built-in themes and every <c>*.xml</c> in <paramref name="userDirectory"/> (not recursive).</summary>
    public static ThemeLibrary Load(string? userDirectory, ILogger? logger = null)
    {
        logger ??= NullLogger.Instance;
        var themes = new List<ThemeDefinition>(BuiltIn);
        if (string.IsNullOrEmpty(userDirectory) || !Directory.Exists(userDirectory))
        {
            return new ThemeLibrary(themes);
        }

        var user = new List<ThemeDefinition>();
        try
        {
            var files = Directory.EnumerateFiles(userDirectory, "*.xml", SearchOption.TopDirectoryOnly)
                .Order(StringComparer.OrdinalIgnoreCase)
                .Take(MaxUserThemes + 1)
                .ToList();
            if (files.Count > MaxUserThemes)
            {
                logger.LogWarning("More than {Max} theme files; the rest are ignored.", MaxUserThemes);
                files.RemoveAt(MaxUserThemes);
            }

            foreach (var file in files)
            {
                if (TryLoadFile(file, logger) is { } theme)
                {
                    user.Add(theme);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Could not list the themes folder.");
        }

        themes.AddRange(user.OrderBy(t => t.Name, StringComparer.CurrentCultureIgnoreCase));
        return new ThemeLibrary(themes);
    }

    /// <summary>The theme with this id, or null for the standard theme and for unknown ids.</summary>
    public ThemeDefinition? Find(string? id) =>
        string.IsNullOrEmpty(id) || id == DefaultId ? null : Themes.FirstOrDefault(t => string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Creates the themes folder with a short README and the built-in themes as starting points in
    /// <c>examples\</c> (a subfolder, so they are not listed twice). Existing files are kept.
    /// </summary>
    public static void PrepareFolder(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        var examples = Path.Combine(directory, "examples");
        Directory.CreateDirectory(examples);

        var readme = Path.Combine(directory, "README.txt");
        if (!File.Exists(readme))
        {
            File.WriteAllText(readme, ReadmeText);
        }

        var assembly = typeof(ThemeLibrary).Assembly;
        foreach (var id in BuiltInIds)
        {
            var target = Path.Combine(examples, id + ".xml");
            if (File.Exists(target))
            {
                continue;
            }

            using var source = assembly.GetManifestResourceStream($"Qrionic.CalendarWidget.Core.Theming.BuiltIn.{id}.xml")!;
            using var file = File.Create(target);
            source.CopyTo(file);
        }
    }

    private const string ReadmeText = """
        ql Calendar Widget - your own themes
        ====================================

        Put theme files (*.xml) into this folder. They appear under
        Settings > Appearance > Style the next time the settings window opens.
        Edited a theme that is in use? Reopen the settings window to see the change.

        The folder "examples" holds the built-in themes. Copy one up here, rename it
        and change the name="..." attribute to start your own.

        Smallest useful theme (save it as night.xml):

        <theme name="Night" format="1">
          <shared>
            <token name="Font" value="Cascadia Mono, Consolas" />
            <token name="CardCornerRadius" value="2" />
          </shared>
          <light>
            <token name="Today" value="#0E7490" />
          </light>
          <dark>
            <token name="Today" value="#22D3EE" />
          </dark>
        </theme>

        Everything you leave out keeps the standard look. Colours are #RRGGBB or
        #AARRGGBB (alpha first). All tokens and their limits:
        https://github.com/qrioniclabs/ql-calendar-widget/blob/main/docs/THEMING.md

        """;

    private static ThemeDefinition? TryLoadFile(string path, ILogger logger)
    {
        var id = UserPrefix + Path.GetFileNameWithoutExtension(path);
        try
        {
            var info = new FileInfo(path);
            if (info.Length > ThemeParser.MaxBytes)
            {
                logger.LogWarning("Theme file {Id} is larger than {Kb} KB; skipped.", id, ThemeParser.MaxBytes / 1024);
                return null;
            }

            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var result = ThemeParser.Parse(stream, id);
            foreach (var problem in result.Problems)
            {
                logger.LogWarning("Theme {Id}: {Problem}", id, problem);
            }

            return result.Theme;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Could not read theme file {Id}.", id);
            return null;
        }
    }

    private static List<ThemeDefinition> LoadBuiltIn()
    {
        var assembly = typeof(ThemeLibrary).Assembly;
        var themes = new List<ThemeDefinition>();
        foreach (var id in BuiltInIds)
        {
            using var stream = assembly.GetManifestResourceStream($"Qrionic.CalendarWidget.Core.Theming.BuiltIn.{id}.xml")
                ?? throw new InvalidOperationException($"Built-in theme '{id}' is missing.");
            var result = ThemeParser.Parse(stream, id, isBuiltIn: true);
            themes.Add(result.Theme ?? throw new InvalidOperationException($"Built-in theme '{id}' is invalid."));
        }

        return themes;
    }
}
