using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Qrionic.CalendarWidget.App.Services;
using Velopack;

namespace Qrionic.CalendarWidget.App;

/// <summary>Custom entry point: enforces a single instance before any UI is created.</summary>
public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        // Velopack install/update/uninstall hooks run (and exit) here, before anything else.
        VelopackApp.Build()
            .OnBeforeUninstallFastCallback(_ =>
            {
                RemoveAutostart();
                ReminderService.UnregisterAll();
            })
            .Run();

        // Demo mode has its own instance slot so it can run next to the real widget.
        var demo = args.Any(a => string.Equals(a, "--demo", StringComparison.OrdinalIgnoreCase));
        using var instance = SingleInstance.Acquire(demo ? ".demo" : string.Empty);
        if (!instance.IsFirst)
        {
            // A click on a reminder reaches the running instance directly; a second process
            // started for it in a race must not open the settings.
            if (args.Any(a => a.StartsWith("----AppNotificationActivated:", StringComparison.Ordinal)))
            {
                return 0;
            }

            // Already running: ask the running instance to show its settings, then quit.
            instance.SignalFirstInstance();
            return 0;
        }

        WinRT.ComWrappersSupport.InitializeComWrappers();
        Application.Start(p =>
        {
            var context = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
            SynchronizationContext.SetSynchronizationContext(context);
            _ = new App(instance, args);
        });
        return 0;
    }

    private static void RemoveAutostart()
    {
        try
        {
            Autostart.SetEnabled(false);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            // Uninstall must not fail because of the Run key.
        }
    }
}
