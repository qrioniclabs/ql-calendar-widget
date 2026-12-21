namespace Qrionic.CalendarWidget.Core.Security;

/// <summary>
/// Helpers to keep secrets and personal data out of logs and the UI.
/// </summary>
public static class Redaction
{
    private static readonly string[] GenericFileNames = ["basic.ics", "calendar.ics"];

    /// <summary>For logs: scheme and host only, e.g. <c>https://calendar.google.com/…</c>.</summary>
    public static string ForLog(Uri? uri) =>
        uri is null ? "(none)" : $"{uri.Scheme}://{uri.Host}/…";

    /// <summary>
    /// For display: the host, plus the file name if it is a generic one,
    /// e.g. <c>calendar.google.com/…••••/basic.ics</c>. Many providers (iCloud, Nextcloud) put the
    /// secret itself into the last path segment, so anything else there stays hidden.
    /// </summary>
    public static string ForDisplay(Uri? uri)
    {
        if (uri is null)
        {
            return string.Empty;
        }

        var lastSegment = uri.Segments.Length > 0 ? uri.Segments[^1].Trim('/') : string.Empty;
        return GenericFileNames.Contains(lastSegment, StringComparer.OrdinalIgnoreCase)
            ? $"{uri.Host}/…••••/{lastSegment}"
            : $"{uri.Host}/…••••";
    }
}
