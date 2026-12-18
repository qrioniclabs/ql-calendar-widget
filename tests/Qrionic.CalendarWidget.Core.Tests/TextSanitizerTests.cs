using Qrionic.CalendarWidget.Core.Formatting;

namespace Qrionic.CalendarWidget.Core.Tests;

public class TextSanitizerTests
{
    [Fact]
    public void Html_from_google_is_converted_to_plain_text()
    {
        var html = "Agenda:<br>1. Intro<br/><ul><li>Point A</li><li>Point B</li></ul><b>Bold</b> &amp; <a href=\"https://x.y\">link</a>";

        var text = TextSanitizer.ToPlainText(html);

        Assert.Equal("Agenda:\n1. Intro\n\n• Point A\n• Point B\nBold & link", text);
    }

    [Fact]
    public void Scripts_and_styles_are_removed_entirely()
    {
        var text = TextSanitizer.ToPlainText("<p>Hi</p><script>alert('x')</script><style>p{}</style>");

        Assert.Equal("Hi", text);
    }

    [Fact]
    public void Plain_text_is_kept_including_angle_brackets()
    {
        Assert.Equal("a < b and c > d", TextSanitizer.ToPlainText("a < b and c > d"));
    }

    [Fact]
    public void Bidi_and_control_characters_are_removed()
    {
        Assert.Equal("abcdef", TextSanitizer.ToPlainText("abc\u202Edef\u0007"));
    }

    [Fact]
    public void Long_text_is_truncated()
    {
        var text = TextSanitizer.ToPlainText(new string('x', 100), maxLength: 10);

        Assert.Equal(11, text!.Length);
        Assert.EndsWith("…", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("<br><br>")]
    public void Empty_input_yields_null(string? input)
    {
        Assert.Null(TextSanitizer.ToPlainText(input));
    }
}
