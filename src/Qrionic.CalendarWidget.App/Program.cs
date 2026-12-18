using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Qrionic.CalendarWidget.App.Services;

namespace Qrionic.CalendarWidget.App;

/// <summary>Custom entry point: enforces a single instance before any UI is created.</summary>
public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        using var instance = SingleInstance.Acquire();
        if (!instance.IsFirst)
        {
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
}
