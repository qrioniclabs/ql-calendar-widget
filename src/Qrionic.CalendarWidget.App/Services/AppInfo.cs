using System.Diagnostics;
using System.Reflection;

namespace Qrionic.CalendarWidget.App.Services;

/// <summary>Static facts about the app: names, folders, version, links.</summary>
internal static class AppInfo
{
    public const string ProductName = "ql Calendar Widget";
    public const string Brand = "qrionic labs";

    /// <summary>Public links; <c>null</c> hides the corresponding button until they exist.</summary>
    public static Uri? RepositoryUrl { get; } = new("https://github.com/qrioniclabs/ql-calendar-widget");

    public static Uri? SupportUrl => null;

    /// <summary>"Support the project" links on the About page. Only links that are set are shown.</summary>
    public static Uri? PayPalUrl { get; } = new("https://paypal.me/janwiemer1");

    /// <inheritdoc cref="PayPalUrl"/>
    public static Uri? KoFiUrl { get; } = new("https://ko-fi.com/qrioniclabs");

    public static string RoamingDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Brand, ProductName);

    public static string LocalDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Brand, ProductName);

    public static string CacheDirectory { get; } = Path.Combine(LocalDirectory, "cache");

    public static string LogDirectory { get; } = Path.Combine(LocalDirectory, "logs");

    public static string AppDirectory { get; } = AppContext.BaseDirectory;

    public static string IconPath { get; } = Path.Combine(AppContext.BaseDirectory, "Assets", "app.ico");

    /// <summary>
    /// Registered with Windows for notifications; the taskbar uses it too. Windows caches it by
    /// path, so the file gets a new name whenever the icon changes.
    /// </summary>
    public static string NotificationIconPath { get; } = Path.Combine(AppContext.BaseDirectory, "Assets", "app-icon-2.png");

    public static string Version { get; } =
        typeof(AppInfo).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
        ?? typeof(AppInfo).Assembly.GetName().Version?.ToString(3)
        ?? "0.0.0";

    public static string UserAgent => $"ql-calendar-widget/{Version} (Windows)";

    /// <summary>Opens a web link in the default browser. Only http(s) is ever launched.</summary>
    public static bool TryOpenWebLink(Uri? uri)
    {
        if (uri is null || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            return false;
        }

        try
        {
            Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
            return true;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return false;
        }
    }

    /// <summary>Opens the notification page of the Windows settings (fixed address, no input).</summary>
    public static void OpenNotificationSettings()
    {
        try
        {
            Process.Start(new ProcessStartInfo("ms-settings:notifications") { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            // Nothing sensible to do.
        }
    }

    /// <summary>Opens a local folder or file in Explorer.</summary>
    public static void OpenInExplorer(string path)
    {
        try
        {
            Directory.CreateDirectory(Directory.Exists(path) || !File.Exists(path) ? path : Path.GetDirectoryName(path)!);
            Process.Start(new ProcessStartInfo("explorer.exe") { ArgumentList = { path }, UseShellExecute = false });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or IOException or UnauthorizedAccessException)
        {
            // Nothing sensible to do.
        }
    }
}
