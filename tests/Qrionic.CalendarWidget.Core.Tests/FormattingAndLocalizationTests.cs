using System.Globalization;
using Qrionic.CalendarWidget.Core.Formatting;
using Qrionic.CalendarWidget.Core.Localization;
using Qrionic.CalendarWidget.Core.Settings;

namespace Qrionic.CalendarWidget.Core.Tests;

public class FormattingAndLocalizationTests
{
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");
    private static readonly CultureInfo Us = CultureInfo.GetCultureInfo("en-US");
    private static readonly DateOnly Today = new(2026, 12, 18);

    private static DisplayFormatter Formatter(CultureInfo format, ClockFormat clock = ClockFormat.System, string language = "en") =>
        new(format, clock, new Localizer(language, Us));

    [Fact]
    public void German_format_uses_24_hour_clock()
    {
        Assert.Equal("09:05", Formatter(German).FormatTime(new DateTime(2026, 1, 1, 9, 5, 0)));
    }

    [Fact]
    public void Us_format_uses_12_hour_clock()
    {
        var text = Formatter(Us).FormatTime(new DateTime(2026, 1, 1, 21, 5, 0));

        Assert.Contains("9:05", text, StringComparison.Ordinal);
        Assert.Contains("PM", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Clock_override_24h_wins_over_culture()
    {
        Assert.Equal("21:05", Formatter(Us, ClockFormat.H24).FormatTime(new DateTime(2026, 1, 1, 21, 5, 0)));
    }

    [Fact]
    public void Clock_override_12h_works_for_cultures_without_designators()
    {
        var f = Formatter(German, ClockFormat.H12);

        Assert.Equal("9:05 PM", f.FormatTime(new DateTime(2026, 1, 1, 21, 5, 0)));
        Assert.Equal("9:05 AM", f.FormatTime(new DateTime(2026, 1, 1, 9, 5, 0)));
        Assert.True(f.Uses12HourClock);
    }

    [Fact]
    public void Day_titles_use_ui_language()
    {
        var de = Formatter(German, language: "de");
        var en = Formatter(German, language: "en");

        Assert.Equal("Heute", de.DayTitle(Today, Today));
        Assert.Equal("Morgen", de.DayTitle(Today.AddDays(1), Today));
        Assert.Equal("Today", en.DayTitle(Today, Today));
        Assert.Equal("Sonntag", de.DayTitle(Today.AddDays(2), Today)); // weekday from format culture
    }

    [Fact]
    public void Day_heading_always_names_the_weekday()
    {
        var de = Formatter(German, language: "de");
        var fr = Formatter(CultureInfo.GetCultureInfo("fr-FR"), language: "fr");

        Assert.Equal("Heute, Freitag", de.DayHeading(Today, Today));
        Assert.Equal("Morgen, Samstag", de.DayHeading(Today.AddDays(1), Today));
        Assert.Equal("Sonntag", de.DayHeading(Today.AddDays(2), Today));
        Assert.Equal("Demain, samedi", fr.DayHeading(Today.AddDays(1), Today));
        Assert.Equal("Dimanche", fr.DayHeading(Today.AddDays(2), Today));
    }

    [Fact]
    public void Day_subtitle_and_month_follow_format_culture()
    {
        var de = Formatter(German, language: "de");
        var us = Formatter(Us);

        Assert.Equal("18. Dez.", de.DaySubtitle(Today, Today));
        Assert.Equal("21. Dez.", de.DaySubtitle(new DateOnly(2026, 12, 21), Today));
        Assert.Equal("Dec 21", us.DaySubtitle(new DateOnly(2026, 12, 21), Today));
        Assert.Equal("Dezember 2026", de.MonthYear(Today));
        Assert.Contains("2027", de.DaySubtitle(new DateOnly(2027, 1, 4), Today), StringComparison.Ordinal);
        Assert.DoesNotContain("Montag", de.DaySubtitle(new DateOnly(2027, 1, 4), Today), StringComparison.Ordinal);
    }

    [Fact]
    public void Weekday_short_has_no_trailing_dot()
    {
        Assert.False(Formatter(German).WeekdayShort(Today).EndsWith('.'));
    }

    [Theory]
    [InlineData("system", "de-AT", "de")]
    [InlineData("system", "fr-CA", "fr")]
    [InlineData("system", "it-IT", "en")]
    [InlineData("fr", "de-DE", "fr")]
    [InlineData("de", "en-US", "de")]
    [InlineData("en", "de-DE", "en")]
    [InlineData("xx", "de-DE", "en")]
    public void Language_resolution(string setting, string system, string expected)
    {
        Assert.Equal(expected, Localizer.Resolve(setting, CultureInfo.GetCultureInfo(system)).Name);
    }

    [Theory]
    [InlineData("de")]
    [InlineData("fr")]
    public void Every_english_string_is_translated(string language)
    {
        var en = Localizer.GetKeys(CultureInfo.InvariantCulture).ToHashSet();
        var translated = Localizer.GetKeys(CultureInfo.GetCultureInfo(language)).ToHashSet();

        Assert.NotEmpty(en);
        Assert.Empty(en.Except(translated));
        Assert.Empty(translated.Except(en));

        // Same placeholders, or string.Format would throw or drop a value.
        var neutral = new Localizer("en", Us);
        var target = new Localizer(language, Us);
        foreach (var key in en)
        {
            Assert.Equal(Placeholders(neutral[key]), Placeholders(target[key]));
        }

        static IEnumerable<string> Placeholders(string text) =>
            System.Text.RegularExpressions.Regex.Matches(text, @"\{\d\}").Select(m => m.Value).Order();
    }

    [Fact]
    public void Missing_key_is_visible_but_does_not_throw()
    {
        Assert.Equal("[Does_Not_Exist]", new Localizer("en", Us)["Does_Not_Exist"]);
    }

    [Fact]
    public void Language_can_be_switched_at_runtime()
    {
        var localizer = new Localizer("en", Us);
        var raised = 0;
        localizer.LanguageChanged += (_, _) => raised++;

        localizer.SetLanguage("de");

        Assert.Equal("Heute", localizer["Agenda_Today"]);
        Assert.Equal(1, raised);
    }

    [Fact]
    public void Format_culture_resolution_falls_back_to_system()
    {
        Assert.Equal(German, DisplayFormatter.ResolveFormatCulture("system", German));
        Assert.Equal(German, DisplayFormatter.ResolveFormatCulture("nonsense", German));
        Assert.Equal("en-GB", DisplayFormatter.ResolveFormatCulture("en-GB", German).Name);
    }
}
