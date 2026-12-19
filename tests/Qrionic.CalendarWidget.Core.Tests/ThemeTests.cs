using System.Xml.Linq;
using Qrionic.CalendarWidget.Core.Settings;
using Qrionic.CalendarWidget.Core.Theming;

namespace Qrionic.CalendarWidget.Core.Tests;

public class ThemeTests
{
    private static ThemeToken Token(string name) => ThemeTokens.Find(name) ?? throw new InvalidOperationException(name);

    [Fact]
    public void BuiltInThemes_ParseWithoutProblems_AndSetLightAndDark()
    {
        Assert.Equal(["hacker", "matrix", "desert"], ThemeLibrary.BuiltIn.Select(t => t.Id));
        var assembly = typeof(ThemeLibrary).Assembly;
        foreach (var theme in ThemeLibrary.BuiltIn)
        {
            using var stream = assembly.GetManifestResourceStream($"Qrionic.CalendarWidget.Core.Theming.BuiltIn.{theme.Id}.xml")!;
            var result = ThemeParser.Parse(stream, theme.Id, isBuiltIn: true);
            Assert.Empty(result.Problems);
            Assert.True(theme.IsBuiltIn);

            // Every colour is defined for both modes, so a built-in theme never mixes with the standard look.
            foreach (var token in ThemeTokens.All.Where(t => t.Kind == ThemeTokenKind.Color))
            {
                Assert.NotNull(theme.Get(token, dark: false));
                Assert.NotNull(theme.Get(token, dark: true));
            }

            Assert.NotNull(theme.Get(Token("Font"), dark: false));
        }
    }

    [Fact]
    public void EveryToken_ExistsInDefaultXaml()
    {
        // The standard theme must define each token, in Light and Dark when it differs per mode.
        var path = Path.Combine(FindRepoRoot(), "src", "Qrionic.CalendarWidget.App", "Themes", "Default.xaml");
        var doc = XDocument.Load(path);
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        string? Key(XElement e) => (string?)e.Attribute(x + "Key");

        var themed = doc.Root!.Elements().Single(e => e.Name.LocalName == "ResourceDictionary.ThemeDictionaries").Elements().ToList();
        var light = themed.Single(e => Key(e) == "Light").Elements().Select(Key).ToHashSet();
        var dark = themed.Single(e => Key(e) == "Dark").Elements().Select(Key).ToHashSet();
        var contrast = themed.Single(e => Key(e) == "HighContrast").Elements().Select(Key).ToHashSet();
        var shared = doc.Root.Elements().Select(Key).ToHashSet();

        foreach (var token in ThemeTokens.All)
        {
            if (token.PerMode)
            {
                Assert.Contains(token.ResourceKey, light);
                Assert.Contains(token.ResourceKey, dark);
                Assert.Contains(token.ResourceKey, contrast);
            }
            else
            {
                Assert.Contains(token.ResourceKey, shared);
            }
        }
    }

    [Fact]
    public void Parse_ReadsAllValueKinds()
    {
        var result = ThemeParser.Parse("""
            <theme name="Test" author="Someone" format="1">
              <shared>
                <token name="Font" value=" Cascadia Mono ,Consolas " />
                <token name="CardCornerRadius" value="4" />
                <token name="CardPadding" value="0,6,10,6" />
                <token name="TitleSize" value="13.5" />
                <token name="EventTintOpacity" value="0.2" />
              </shared>
              <light>
                <token name="today" value="#0E7490" />
                <token name="EventTintOpacity" value="0.1" />
              </light>
              <dark>
                <token name="Today" value="#8022D3EE" />
                <token name="Now" value="#F0A" />
              </dark>
            </theme>
            """, "user:test");

        Assert.Empty(result.Problems);
        var theme = result.Theme!;
        Assert.Equal("Test", theme.Name);
        Assert.Equal("Someone", theme.Author);
        Assert.False(theme.IsBuiltIn);
        Assert.Equal(new ThemeFontValue("Cascadia Mono, Consolas"), theme.Get(Token("Font"), false));
        Assert.Equal(new ThemeBoxValue(4, 4, 4, 4), theme.Get(Token("CardCornerRadius"), true));
        Assert.Equal(new ThemeBoxValue(0, 6, 10, 6), theme.Get(Token("CardPadding"), false));
        Assert.Equal(new ThemeNumberValue(13.5), theme.Get(Token("TitleSize"), false));
        Assert.Equal(new ThemeColorValue(0xFF, 0x0E, 0x74, 0x90), theme.Get(Token("Today"), false));
        Assert.Equal(new ThemeColorValue(0x80, 0x22, 0xD3, 0xEE), theme.Get(Token("Today"), true));
        Assert.Equal(new ThemeColorValue(0xFF, 0xFF, 0x00, 0xAA), theme.Get(Token("Now"), true));
        Assert.Null(theme.Get(Token("Now"), false));

        // A per-mode token in <shared> applies to both modes; a mode's own value wins.
        Assert.Equal(new ThemeNumberValue(0.1), theme.Get(Token("EventTintOpacity"), false));
        Assert.Equal(new ThemeNumberValue(0.2), theme.Get(Token("EventTintOpacity"), true));
    }

    [Theory]
    [InlineData("TextPrimary", "red")]
    [InlineData("TextPrimary", "#12345")]
    [InlineData("TextPrimary", "#GGHHII")]
    [InlineData("EventTintOpacity", "1.5")]
    [InlineData("EventTintOpacity", "NaN")]
    [InlineData("TitleSize", "200")]
    [InlineData("TitleSize", "12px")]
    [InlineData("CardPadding", "1,2")]
    [InlineData("CardPadding", "1,2,3,99")]
    [InlineData("CardCornerRadius", "-1")]
    [InlineData("Font", "ms-appx:///Assets/evil.ttf#Evil")]
    [InlineData("Font", "C:\\Windows\\Fonts\\x.ttf")]
    [InlineData("Font", "Segoe UI,,")]
    [InlineData("Font", "")]
    public void TryParseValue_RejectsBadValues(string token, string value) =>
        Assert.False(ThemeParser.TryParseValue(Token(token), value, out _));

    [Fact]
    public void Parse_SkipsBadTokens_ButKeepsTheRest()
    {
        var result = ThemeParser.Parse("""
            <theme name="Mixed">
              <light>
                <token name="TextPrimary" value="#111111" />
                <token name="NoSuchToken" value="#222222" />
                <token name="TextSecondary" value="not a colour" />
                <token name="Font" value="Consolas" />
              </light>
              <style />
            </theme>
            """, "user:mixed");

        Assert.NotNull(result.Theme);
        Assert.Equal(1, result.Theme.Count);
        Assert.Equal(4, result.Problems.Count);
    }

    [Theory]
    [InlineData("not xml at all")]
    [InlineData("<colors />")]
    [InlineData("<t:theme xmlns:t=\"urn:x\" />")]
    public void Parse_RejectsNonThemes(string xml)
    {
        var result = ThemeParser.Parse(xml, "user:bad");
        Assert.Null(result.Theme);
        Assert.Single(result.Problems);
    }

    [Fact]
    public void Parse_RejectsDtdAndEntities()
    {
        // Classic XXE / billion-laughs shapes must never be expanded.
        var result = ThemeParser.Parse("""
            <?xml version="1.0"?>
            <!DOCTYPE theme [ <!ENTITY e SYSTEM "file:///C:/Windows/win.ini"> ]>
            <theme name="&e;" />
            """, "user:xxe");
        Assert.Null(result.Theme);
    }

    [Fact]
    public void Parse_RejectsOversizedFiles()
    {
        var xml = "<theme name=\"big\">" + new string(' ', ThemeParser.MaxBytes) + "</theme>";
        var result = ThemeParser.Parse(xml, "user:big");
        Assert.Null(result.Theme);
    }

    [Fact]
    public void Parse_SanitizesName_AndFallsBackToId()
    {
        var controls = ThemeParser.Parse("<theme name=\"Evil&#x202E;Name\n  two\" />", "user:a").Theme!;
        Assert.Equal("EvilName two", controls.Name);

        var unnamed = ThemeParser.Parse("<theme />", "user:plain").Theme!;
        Assert.Equal("user:plain", unnamed.Name);

        var longName = ThemeParser.Parse($"<theme name=\"{new string('x', 200)}\" />", "user:long").Theme!;
        Assert.True(longName.Name.Length <= ThemeParser.MaxNameLength + 1);
    }

    [Fact]
    public void Library_LoadsUserThemes_SkipsBrokenFiles_AndFindsById()
    {
        var dir = Directory.CreateTempSubdirectory("ql-themes-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(dir, "night.xml"), "<theme name=\"Night\"><dark><token name=\"Today\" value=\"#22D3EE\" /></dark></theme>");
            File.WriteAllText(Path.Combine(dir, "broken.xml"), "<theme");
            File.WriteAllText(Path.Combine(dir, "notes.txt"), "<theme name=\"Ignored\" />");
            Directory.CreateDirectory(Path.Combine(dir, "sub"));
            File.WriteAllText(Path.Combine(dir, "sub", "deep.xml"), "<theme name=\"Deep\" />");

            var library = ThemeLibrary.Load(dir);

            Assert.Equal(["hacker", "matrix", "desert", "user:night"], library.Themes.Select(t => t.Id));
            Assert.Equal("Night", library.Find("user:NIGHT")!.Name);
            Assert.Null(library.Find(ThemeLibrary.DefaultId));
            Assert.Null(library.Find("user:missing"));
            Assert.Equal("Matrix", library.Find("matrix")!.Name);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void PrepareFolder_WritesReadmeAndExamples_KeepsUserFiles_AndExamplesAreNotListed()
    {
        var dir = Path.Combine(Path.GetTempPath(), "ql-themes-prep-" + Guid.NewGuid());
        try
        {
            ThemeLibrary.PrepareFolder(dir);
            Assert.True(File.Exists(Path.Combine(dir, "README.txt")));
            foreach (var id in new[] { "hacker", "matrix", "desert" })
            {
                var example = Path.Combine(dir, "examples", id + ".xml");
                Assert.Empty(ThemeParser.Parse(File.ReadAllText(example), "user:" + id).Problems);
            }

            File.WriteAllText(Path.Combine(dir, "README.txt"), "mine");
            ThemeLibrary.PrepareFolder(dir);
            Assert.Equal("mine", File.ReadAllText(Path.Combine(dir, "README.txt")));

            // Examples sit in a subfolder, so the built-in themes are not listed twice.
            Assert.Equal(3, ThemeLibrary.Load(dir).Themes.Count);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Library_WithoutFolder_HasBuiltInsOnly()
    {
        var library = ThemeLibrary.Load(Path.Combine(Path.GetTempPath(), "ql-no-such-folder-" + Guid.NewGuid()));
        Assert.Equal(3, library.Themes.Count);
    }

    [Fact]
    public void Normalizer_KeepsThemeIds_AndRepairsProgressStyle()
    {
        var settings = new AppSettings { VisualTheme = " user:My Theme ", ProgressStyle = (ProgressStyle)42 };
        SettingsNormalizer.Normalize(settings);
        Assert.Equal("user:My Theme", settings.VisualTheme);
        Assert.Equal(ProgressStyle.Stripe, settings.ProgressStyle);

        settings.VisualTheme = "bad\u0001id";
        SettingsNormalizer.Normalize(settings);
        Assert.Equal("default", settings.VisualTheme);
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "ql-calendar-widget.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }
}
