namespace Qrionic.CalendarWidget.Core.Security;

/// <summary>
/// Helpers to keep secrets and personal data out of logs and the UI.
/// </summary>
public static class Redaction
{
    /// <summary>For logs: scheme and host only, e.g. <c>https://calendar.google.com/…</c>.</summary>
    public static string ForLog(Uri? uri) =>
        uri is null ? "(none)" : $"{uri.Scheme}://{uri.Host}/…";

    /// <summary>
    /// For display: host plus a masked tail so users can tell links apart without exposing them,
    /// e.g. <c>calendar.google.com/…••••/basic.ics</c>.
    /// </summary>
    public static string ForDisplay(Uri? uri)
    {
        if (uri is null)
        {
            return string.Empty;
        }

        var lastSegment = uri.Segments.Length > 0 ? uri.Segments[^1].Trim('/') : string.Empty;
        if (lastSegment.Length > 24)
        {
            lastSegment = "…" + lastSegment[^8..];
        }

        return $"{uri.Host}/…••••/{lastSegment}";
    }
}
