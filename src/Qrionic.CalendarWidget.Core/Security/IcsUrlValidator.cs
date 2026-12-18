namespace Qrionic.CalendarWidget.Core.Security;

/// <summary>Why an entered calendar address was rejected. Values double as localization keys.</summary>
public enum UrlValidationError
{
    None,
    Empty,
    TooLong,
    Malformed,
    InsecureScheme,
    UnsupportedScheme,
    GoogleEmbedLink,
    GooglePageLink,
}

public sealed record UrlValidationResult(Uri? Url, UrlValidationError Error)
{
    public bool IsValid => Error == UrlValidationError.None && Url is not null;
}

/// <summary>
/// Validates user-entered ICS addresses. Only HTTPS is accepted: a private ICS link is a
/// credential and must never travel unencrypted. <c>webcal://</c> is mapped to HTTPS.
/// </summary>
public static class IcsUrlValidator
{
    public const int MaxLength = 2048;

    public static UrlValidationResult Validate(string? input)
    {
        var text = input?.Trim() ?? string.Empty;
        if (text.Length == 0)
        {
            return new(null, UrlValidationError.Empty);
        }

        if (text.Length > MaxLength)
        {
            return new(null, UrlValidationError.TooLong);
        }

        if (text.StartsWith("webcal://", StringComparison.OrdinalIgnoreCase)
            || text.StartsWith("webcals://", StringComparison.OrdinalIgnoreCase))
        {
            text = "https://" + text[(text.IndexOf("://", StringComparison.Ordinal) + 3)..];
        }

        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri))
        {
            return new(null, UrlValidationError.Malformed);
        }

        if (uri.Scheme == Uri.UriSchemeHttp)
        {
            return new(null, UrlValidationError.InsecureScheme);
        }

        if (uri.Scheme != Uri.UriSchemeHttps)
        {
            return new(null, UrlValidationError.UnsupportedScheme);
        }

        if (string.IsNullOrEmpty(uri.Host))
        {
            return new(null, UrlValidationError.Malformed);
        }

        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            // Credentials embedded in URLs end up in logs and proxies; not supported.
            return new(null, UrlValidationError.Malformed);
        }

        if (IsGoogleHost(uri))
        {
            var path = uri.AbsolutePath;
            if (path.Contains("/embed", StringComparison.OrdinalIgnoreCase))
            {
                return new(null, UrlValidationError.GoogleEmbedLink);
            }

            if (!path.Contains("/ical/", StringComparison.OrdinalIgnoreCase))
            {
                return new(null, UrlValidationError.GooglePageLink);
            }
        }

        return new(uri, UrlValidationError.None);
    }

    private static bool IsGoogleHost(Uri uri) =>
        uri.Host.Equals("calendar.google.com", StringComparison.OrdinalIgnoreCase)
        || uri.Host.Equals("www.google.com", StringComparison.OrdinalIgnoreCase);
}
