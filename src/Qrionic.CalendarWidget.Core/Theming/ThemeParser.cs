using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Qrionic.CalendarWidget.Core.Formatting;

namespace Qrionic.CalendarWidget.Core.Theming;

/// <summary>Outcome of reading a theme file: the theme (null if unusable) and what was skipped.</summary>
public sealed record ThemeParseResult(ThemeDefinition? Theme, IReadOnlyList<string> Problems);

/// <summary>
/// Reads theme files. Theme files are untrusted input (anyone can drop one into the themes
/// folder), so the format is deliberately small: a fixed list of tokens with typed, range-checked
/// values (<see cref="ThemeTokens"/>). No DTDs, no external entities, no XAML, no file paths.
/// A bad value skips only that token; a file that is not a theme is rejected as a whole.
/// </summary>
/// <example>
/// <code>
/// &lt;theme name="Night shift" author="me" format="1"&gt;
///   &lt;shared&gt;
///     &lt;token name="Font" value="Cascadia Mono, Consolas" /&gt;
///     &lt;token name="CardCornerRadius" value="2" /&gt;
///   &lt;/shared&gt;
///   &lt;light&gt;&lt;token name="Today" value="#0E7490" /&gt;&lt;/light&gt;
///   &lt;dark&gt;&lt;token name="Today" value="#22D3EE" /&gt;&lt;/dark&gt;
/// &lt;/theme&gt;
/// </code>
/// </example>
public static partial class ThemeParser
{
    /// <summary>Largest theme file read, in bytes. Real themes are a few KB.</summary>
    public const int MaxBytes = 64 * 1024;

    public const int MaxNameLength = 60;

    public const int MaxFontLength = 200;

    /// <summary>Version of the file format this build understands.</summary>
    public const int FormatVersion = 1;

    private const int MaxProblems = 20;

    public static ThemeParseResult Parse(string xml, string id, bool isBuiltIn = false)
    {
        ArgumentNullException.ThrowIfNull(xml);
        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(xml));
        return Parse(stream, id, isBuiltIn);
    }

    public static ThemeParseResult Parse(Stream stream, string id, bool isBuiltIn = false)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentException.ThrowIfNullOrWhiteSpace(id);

        var buffer = new MemoryStream();
        var chunk = new byte[8192];
        int read;
        while ((read = stream.Read(chunk, 0, chunk.Length)) > 0)
        {
            buffer.Write(chunk, 0, read);
            if (buffer.Length > MaxBytes)
            {
                return Fail($"File is larger than {MaxBytes / 1024} KB.");
            }
        }

        buffer.Position = 0;
        XDocument document;
        try
        {
            var settings = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                MaxCharactersInDocument = MaxBytes,
                MaxCharactersFromEntities = 0,
                IgnoreComments = true,
                IgnoreProcessingInstructions = true,
                IgnoreWhitespace = true,
                CloseInput = false,
            };
            using var reader = XmlReader.Create(buffer, settings);
            document = XDocument.Load(reader, LoadOptions.None);
        }
        catch (XmlException)
        {
            return Fail("Not well-formed XML (or it contains a DTD, which is not allowed).");
        }

        var root = document.Root;
        if (root is null || root.Name.LocalName != "theme" || root.Name.Namespace != XNamespace.None)
        {
            return Fail("The root element must be <theme>.");
        }

        var problems = new List<string>();
        var formatText = (string?)root.Attribute("format");
        if (formatText is not null && (!int.TryParse(formatText, NumberStyles.None, CultureInfo.InvariantCulture, out var format) || format > FormatVersion))
        {
            Add(problems, $"Format '{Short(formatText)}' is newer than this app understands ({FormatVersion}); unknown parts are skipped.");
        }

        var name = CleanName((string?)root.Attribute("name")) ?? id;
        var author = CleanName((string?)root.Attribute("author"));

        var light = new Dictionary<string, ThemeValue>(StringComparer.OrdinalIgnoreCase);
        var dark = new Dictionary<string, ThemeValue>(StringComparer.OrdinalIgnoreCase);
        var shared = new Dictionary<string, ThemeValue>(StringComparer.OrdinalIgnoreCase);
        var bothModes = new Dictionary<string, ThemeValue>(StringComparer.OrdinalIgnoreCase);

        foreach (var section in root.Elements())
        {
            var sectionName = section.Name.LocalName;
            if (section.Name.Namespace != XNamespace.None || sectionName is not ("shared" or "light" or "dark"))
            {
                Add(problems, $"Unknown section <{Short(sectionName)}> skipped.");
                continue;
            }

            foreach (var element in section.Elements())
            {
                if (element.Name.LocalName != "token" || element.Name.Namespace != XNamespace.None)
                {
                    Add(problems, $"Unknown element <{Short(element.Name.LocalName)}> in <{sectionName}> skipped.");
                    continue;
                }

                var tokenName = (string?)element.Attribute("name") ?? string.Empty;
                var token = ThemeTokens.Find(tokenName.Trim());
                if (token is null)
                {
                    Add(problems, $"Unknown token '{Short(tokenName)}' skipped.");
                    continue;
                }

                if (!token.PerMode && sectionName != "shared")
                {
                    Add(problems, $"Token '{token.Name}' is the same in light and dark; put it in <shared>.");
                    continue;
                }

                var raw = (string?)element.Attribute("value") ?? element.Value;
                if (!TryParseValue(token, raw, out var value))
                {
                    Add(problems, $"Invalid value for '{token.Name}' skipped.");
                    continue;
                }

                var target = sectionName switch
                {
                    "light" => light,
                    "dark" => dark,
                    _ => token.PerMode ? bothModes : shared,
                };
                target[token.Name] = value;
            }
        }

        // A per-mode token in <shared> applies to both modes unless a mode sets its own value.
        foreach (var (key, value) in bothModes)
        {
            light.TryAdd(key, value);
            dark.TryAdd(key, value);
        }

        return new ThemeParseResult(new ThemeDefinition(id, name, author, isBuiltIn, light, dark, shared), problems);
    }

    /// <summary>Validates and converts one value. Out-of-range numbers are rejected, not clamped.</summary>
    public static bool TryParseValue(ThemeToken token, string? raw, out ThemeValue value)
    {
        ArgumentNullException.ThrowIfNull(token);
        value = null!;
        var text = raw?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        switch (token.Kind)
        {
            case ThemeTokenKind.Color when TryParseColor(text, out var color):
                value = color;
                return true;
            case ThemeTokenKind.Number when TryParseNumber(text, token, out var number):
                value = new ThemeNumberValue(number);
                return true;
            case ThemeTokenKind.Thickness or ThemeTokenKind.CornerRadius when TryParseBox(text, token, out var box):
                value = box;
                return true;
            case ThemeTokenKind.FontFamily when IsSafeFontList(text):
                value = new ThemeFontValue(string.Join(", ", text.Split(',').Select(p => p.Trim())));
                return true;
            default:
                return false;
        }
    }

    private static bool TryParseColor(string text, out ThemeColorValue color)
    {
        color = null!;
        if (!ColorRegex().IsMatch(text))
        {
            return false;
        }

        var hex = text[1..];
        if (hex.Length == 3)
        {
            hex = string.Concat(hex.Select(c => new string(c, 2)));
        }

        if (hex.Length == 6)
        {
            hex = "FF" + hex;
        }

        var argb = uint.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        color = new ThemeColorValue((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb);
        return true;
    }

    private static bool TryParseNumber(string text, ThemeToken token, out double number) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out number)
        && double.IsFinite(number) && number >= token.Min && number <= token.Max;

    private static bool TryParseBox(string text, ThemeToken token, out ThemeBoxValue box)
    {
        box = null!;
        var parts = text.Split(',');
        if (parts.Length is not (1 or 4))
        {
            return false;
        }

        var numbers = new double[parts.Length];
        for (var i = 0; i < parts.Length; i++)
        {
            if (!TryParseNumber(parts[i].Trim(), token, out numbers[i]))
            {
                return false;
            }
        }

        box = numbers.Length == 1
            ? new ThemeBoxValue(numbers[0], numbers[0], numbers[0], numbers[0])
            : new ThemeBoxValue(numbers[0], numbers[1], numbers[2], numbers[3]);
        return true;
    }

    // Names of installed fonts only: no "ms-appx:///", file paths or "#" glyph references.
    private static bool IsSafeFontList(string text) =>
        text.Length <= MaxFontLength
        && FontRegex().IsMatch(text)
        && text.Split(',').All(part => part.Trim().Length > 0);

    private static string? CleanName(string? raw)
    {
        var text = TextSanitizer.ToPlainText(raw, MaxNameLength);
        return text is null ? null : WhitespaceRegex().Replace(text, " ");
    }

    private static string Short(string text) => text.Length <= 40 ? text : text[..40] + "…";

    private static void Add(List<string> problems, string problem)
    {
        if (problems.Count < MaxProblems)
        {
            problems.Add(problem);
        }
    }

    private static ThemeParseResult Fail(string problem) => new(null, [problem]);

    [GeneratedRegex("^#([0-9A-Fa-f]{3}|[0-9A-Fa-f]{6}|[0-9A-Fa-f]{8})$")]
    private static partial Regex ColorRegex();

    [GeneratedRegex(@"^[\p{L}\p{N} ,'_-]+$")]
    private static partial Regex FontRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();
}
