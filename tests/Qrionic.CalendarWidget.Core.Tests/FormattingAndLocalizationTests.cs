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
    public void Day_subtitle_and_month_follow_format_culture()
    {
        var de = Formatter(German, language: "de");
        var us = Formatter(Us);

        Assert.Equal("Freitag, 18. Dezember", de.DaySubtitle(Today, Today));
        Assert.Equal("21. Dezember", de.DaySubtitle(new DateOnly(2026, 12, 21), Today));
        Assert.Equal("December 21", us.DaySubtitle(new DateOnly(2026, 12, 21), Today));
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
    [InlineData("system", "fr-FR", "en")]
    [InlineData("de", "en-US", "de")]
    [InlineData("en", "de-DE", "en")]
    [InlineData("xx", "de-DE", "en")]
    public void Language_resolution(string setting, string system, string expected)
    {
        Assert.Equal(expected, Localizer.Resolve(setting, CultureInfo.GetCultureInfo(system)).Name);
    }

    [Fact]
    public void Every_english_string_has_a_german_translation()
    {
        var en = Localizer.GetKeys(CultureInfo.InvariantCulture).ToHashSet();
        var de = Localizer.GetKeys(CultureInfo.GetCultureInfo("de")).ToHashSet();

        Assert.NotEmpty(en);
        Assert.Empty(en.Except(de));
        Assert.Empty(de.Except(en));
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
