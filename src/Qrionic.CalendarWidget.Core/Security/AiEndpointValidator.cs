namespace Qrionic.CalendarWidget.Core.Security;

/// <summary>
/// Validates the base address of the AI service. HTTPS only: prompts and the API key must never
/// travel unencrypted. Credentials, queries and fragments are refused, so nothing secret ends up
/// in the (readable) settings file through this field.
/// </summary>
public static class AiEndpointValidator
{
    public const int MaxLength = 500;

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

        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri))
        {
            return new(null, UrlValidationError.Malformed);
        }

        if (uri.Scheme != Uri.UriSchemeHttps)
        {
            return new(null, UrlValidationError.InsecureScheme);
        }

        return string.IsNullOrEmpty(uri.Host) || uri.UserInfo.Length > 0 || uri.Query.Length > 0 || uri.Fragment.Length > 0
            ? new(null, UrlValidationError.Malformed)
            : new(uri, UrlValidationError.None);
    }
}
