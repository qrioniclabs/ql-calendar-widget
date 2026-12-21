using Qrionic.CalendarWidget.Core.Ics;
using Qrionic.CalendarWidget.Core.Security;

namespace Qrionic.CalendarWidget.Core.Tests;

public class SecurityTests
{
    private const string GoogleIcs = "https://calendar.google.com/calendar/ical/someone%40gmail.com/private-0123456789abcdef0123456789abcdef/basic.ics";

    [Fact]
    public void Valid_https_url_is_accepted()
    {
        var result = IcsUrlValidator.Validate("  " + GoogleIcs + "  ");

        Assert.True(result.IsValid);
        Assert.Equal(Uri.UriSchemeHttps, result.Url!.Scheme);
    }

    [Fact]
    public void Webcal_is_mapped_to_https()
    {
        var result = IcsUrlValidator.Validate("webcal://example.com/cal.ics");

        Assert.True(result.IsValid);
        Assert.Equal("https://example.com/cal.ics", result.Url!.AbsoluteUri);
    }

    [Theory]
    [InlineData("", UrlValidationError.Empty)]
    [InlineData("   ", UrlValidationError.Empty)]
    [InlineData("http://example.com/cal.ics", UrlValidationError.InsecureScheme)]
    [InlineData("file:///C:/Windows/win.ini", UrlValidationError.UnsupportedScheme)]
    [InlineData("javascript:alert(1)", UrlValidationError.UnsupportedScheme)]
    [InlineData("ftp://example.com/cal.ics", UrlValidationError.UnsupportedScheme)]
    [InlineData("not a url", UrlValidationError.Malformed)]
    [InlineData("https://user:pass@example.com/cal.ics", UrlValidationError.Malformed)]
    [InlineData("https://calendar.google.com/calendar/embed?src=someone%40gmail.com", UrlValidationError.GoogleEmbedLink)]
    [InlineData("https://calendar.google.com/calendar/u/0/r", UrlValidationError.GooglePageLink)]
    public void Invalid_urls_are_rejected(string input, UrlValidationError expected)
    {
        var result = IcsUrlValidator.Validate(input);

        Assert.False(result.IsValid);
        Assert.Equal(expected, result.Error);
    }

    [Fact]
    public void Overlong_url_is_rejected()
    {
        var result = IcsUrlValidator.Validate("https://example.com/" + new string('a', IcsUrlValidator.MaxLength));

        Assert.Equal(UrlValidationError.TooLong, result.Error);
    }

    [Fact]
    public void Redaction_never_exposes_the_secret_path()
    {
        var uri = new Uri(GoogleIcs);

        var log = Redaction.ForLog(uri);
        var display = Redaction.ForDisplay(uri);

        Assert.DoesNotContain("private-", log, StringComparison.Ordinal);
        Assert.DoesNotContain("0123456789abcdef", log, StringComparison.Ordinal);
        Assert.DoesNotContain("private-", display, StringComparison.Ordinal);
        Assert.DoesNotContain("someone", display, StringComparison.Ordinal);
        Assert.StartsWith("calendar.google.com", display, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("https://p01-caldav.icloud.com/published/2/MTIzNDU2Nzg5MDEyMzQ1NksecretTOKEN", "p01-caldav.icloud.com/…••••")]
    [InlineData("https://cloud.example.com/remote.php/dav/public-calendars/AbCdSecret42?export", "cloud.example.com/…••••")]
    [InlineData("https://example.com/my-secret-name.ics", "example.com/…••••")]
    [InlineData("https://outlook.live.com/owa/calendar/abc-secret/def-secret/calendar.ics", "outlook.live.com/…••••/calendar.ics")]
    public void Display_hides_secrets_in_the_last_path_segment(string address, string expected) =>
        Assert.Equal(expected, Redaction.ForDisplay(new Uri(address)));

    [Theory]
    [InlineData("webcal://p01-caldav.icloud.com/published/2/MTIzNDU2Nzg5MDEyMzQ1Njc4OTA")]
    [InlineData("https://outlook.live.com/owa/calendar/0000/1111/calendar.ics")]
    [InlineData("https://outlook.office365.com/owa/calendar/0000@example.com/1111/calendar.ics")]
    public void Published_iCloud_and_Outlook_addresses_are_accepted(string address)
    {
        var result = IcsUrlValidator.Validate(address);

        Assert.True(result.IsValid);
        Assert.Equal(Uri.UriSchemeHttps, result.Url!.Scheme);
    }

    [Fact]
    public void Dpapi_round_trip_and_tamper_detection()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var protector = new DpapiSecretProtector();
        var protectedText = protector.Protect(GoogleIcs);

        Assert.StartsWith("dpapi1:", protectedText, StringComparison.Ordinal);
        Assert.DoesNotContain("google", protectedText, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(GoogleIcs, protector.Unprotect(protectedText));

        var tampered = protectedText[..^6] + (protectedText[^6] == 'A' ? "B" : "A") + protectedText[^5..];
        Assert.Throws<SecretUnavailableException>(() => protector.Unprotect(tampered));
        Assert.Throws<SecretUnavailableException>(() => protector.Unprotect("plain-text"));
        Assert.Throws<SecretUnavailableException>(() => protector.Unprotect("dpapi1:!!!"));
    }

    [Theory]
    [InlineData("tomato", "#FF6347")]
    [InlineData("#abc", "#AABBCC")]
    [InlineData("#11223344", "#112233")]
    [InlineData(" RebeccaPurple ", "#663399")]
    public void Css_colours_are_normalized(string input, string expected)
    {
        Assert.True(CssColor.TryParse(input, out var hex));
        Assert.Equal(expected, hex);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("#12")]
    [InlineData("#GGGGGG")]
    [InlineData("expression(alert(1))")]
    public void Invalid_colours_are_rejected(string? input)
    {
        Assert.False(CssColor.TryParse(input, out _));
    }
}
