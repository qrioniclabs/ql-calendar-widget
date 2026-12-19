using Qrionic.CalendarWidget.Core.Settings;

namespace Qrionic.CalendarWidget.Core.Tests;

public sealed class SettingsTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "qlcw-tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public void Missing_file_yields_defaults()
    {
        var result = new SettingsStore(_dir).Load();

        Assert.False(result.WasReset);
        Assert.Equal(14, result.Settings.DaysAhead);
        Assert.Equal(10, result.Settings.RefreshMinutes);
        Assert.Equal(LanguageSetting.System, result.Settings.Language);
        Assert.Equal(ClockFormat.System, result.Settings.ClockFormat);
    }

    [Fact]
    public void Save_and_load_round_trip()
    {
        var store = new SettingsStore(_dir);
        var settings = new AppSettings
        {
            Language = "de",
            ClockFormat = ClockFormat.H12,
            FormatCulture = "en-GB",
            DaysAhead = 21,
            Theme = ThemeMode.Dark,
            Window = new WindowPlacement { X = 10, Y = 20, Width = 400, Height = 600 },
            Sources = [new CalendarSourceSettings { Name = "Private", Color = "#10B981", ProtectedUrl = "dpapi1:abc" }],
        };

        store.Save(settings);
        store.Save(settings); // second save exercises the replace + backup path
        var loaded = store.Load().Settings;

        Assert.Equal("de", loaded.Language);
        Assert.Equal(ClockFormat.H12, loaded.ClockFormat);
        Assert.Equal("en-GB", loaded.FormatCulture);
        Assert.Equal(21, loaded.DaysAhead);
        Assert.Equal(ThemeMode.Dark, loaded.Theme);
        Assert.Equal(400, loaded.Window!.Width);
        Assert.Equal("Private", Assert.Single(loaded.Sources).Name);
        Assert.True(File.Exists(store.FilePath + ".bak"));
        Assert.Contains("\"clockFormat\": \"H12\"", File.ReadAllText(store.FilePath), StringComparison.Ordinal);
    }

    [Fact]
    public void Corrupt_file_is_quarantined_and_backup_is_used()
    {
        var store = new SettingsStore(_dir);
        store.Save(new AppSettings { DaysAhead = 30 });
        store.Save(new AppSettings { DaysAhead = 31 });
        File.WriteAllText(store.FilePath, "{ this is not json");

        var result = store.Load();

        Assert.True(result.WasReset);
        Assert.Equal(30, result.Settings.DaysAhead); // from .bak
        Assert.NotEmpty(Directory.GetFiles(_dir, "settings.corrupt-*.json"));
    }

    [Fact]
    public void Corrupt_file_without_backup_resets_to_defaults()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(Path.Combine(_dir, SettingsStore.FileName), "\0\0garbage");

        var result = new SettingsStore(_dir).Load();

        Assert.True(result.WasReset);
        Assert.Equal(14, result.Settings.DaysAhead);
    }

    [Fact]
    public void Normalizer_repairs_invalid_values()
    {
        var id = Guid.NewGuid();
        var settings = new AppSettings
        {
            Language = "klingon",
            FormatCulture = "xx-INVALID",
            DaysAhead = 0,
            RefreshMinutes = 100000,
            GlassOpacity = double.NaN,
            FontScale = 9,
            Window = new WindowPlacement { Width = 5, Height = 5 },
            Sources =
            [
                new CalendarSourceSettings { Id = id, Name = "  A  ", Color = "not-a-colour" },
                new CalendarSourceSettings { Id = id, Name = new string('x', 500), Color = "red" },
                null!,
            ],
        };

        var fixes = SettingsNormalizer.Normalize(settings);

        Assert.NotEmpty(fixes);
        Assert.Equal(LanguageSetting.System, settings.Language);
        Assert.Equal(LanguageSetting.System, settings.FormatCulture);
        Assert.Equal(SettingsNormalizer.MinDays, settings.DaysAhead);
        Assert.Equal(SettingsNormalizer.MaxRefreshMinutes, settings.RefreshMinutes);
        Assert.Equal(0.6, settings.GlassOpacity);
        Assert.Equal(1.5, settings.FontScale);
        Assert.Null(settings.Window);
        Assert.Equal(2, settings.Sources.Count);
        Assert.Equal("A", settings.Sources[0].Name);
        Assert.Equal(Palette.Default[0], settings.Sources[0].Color);
        Assert.NotEqual(settings.Sources[0].Id, settings.Sources[1].Id);
        Assert.Equal(SettingsNormalizer.MaxNameLength, settings.Sources[1].Name.Length);
        Assert.Equal("#FF0000", settings.Sources[1].Color);
    }

    [Theory]
    [InlineData("de-DE", true)]
    [InlineData("en-US", true)]
    [InlineData("system", true)]
    [InlineData("de", false)] // neutral cultures carry no regional formats
    [InlineData("", false)]
    [InlineData("zz-ZZ", false)]
    public void Format_culture_validation(string name, bool valid)
    {
        Assert.Equal(valid, SettingsNormalizer.IsValidFormatCulture(name));
    }

    [Fact]
    public void Ai_is_off_by_default_and_repaired()
    {
        var settings = new AppSettings();
        Assert.False(settings.Ai.Enabled);

        settings.Ai = new AiSettings { Endpoint = "http://ai.example.com/v1", Model = " some\nmodel " };
        SettingsNormalizer.Normalize(settings);
        Assert.Equal(string.Empty, settings.Ai.Endpoint);
        Assert.Equal("somemodel", settings.Ai.Model);

        settings.Ai = null!;
        SettingsNormalizer.Normalize(settings);
        Assert.NotNull(settings.Ai);
    }

    [Theory]
    [InlineData("https://ai.example.com/v1", true)]
    [InlineData(" https://ai.example.com ", true)]
    [InlineData("http://ai.example.com/v1", false)]
    [InlineData("http://localhost:11434/v1", false)]
    [InlineData("https://user:secret@ai.example.com/v1", false)]
    [InlineData("https://ai.example.com/v1?key=secret", false)]
    [InlineData("file:///C:/x", false)]
    [InlineData("ai.example.com", false)]
    [InlineData("", false)]
    public void Ai_address_must_be_plain_https(string input, bool valid) =>
        Assert.Equal(valid, Security.AiEndpointValidator.Validate(input).IsValid);
}
