namespace Qrionic.CalendarWidget.App.Services;

/// <summary>
/// Ensures one running instance per Windows session. A second start signals the first one
/// (which then opens its settings) and exits.
/// </summary>
internal sealed class SingleInstance : IDisposable
{
    private const string MutexName = @"Local\qrionic-labs.ql-calendar-widget";
    private const string EventName = @"Local\qrionic-labs.ql-calendar-widget.activate";

    private readonly Mutex _mutex;
    private readonly EventWaitHandle _activateEvent;
    private RegisteredWaitHandle? _registration;

    private SingleInstance(Mutex mutex, EventWaitHandle activateEvent, bool isFirst)
    {
        _mutex = mutex;
        _activateEvent = activateEvent;
        IsFirst = isFirst;
    }

    public bool IsFirst { get; }

    /// <param name="suffix">Separates independent instance slots (e.g. demo mode).</param>
    public static SingleInstance Acquire(string suffix)
    {
        var mutex = new Mutex(initiallyOwned: true, MutexName + suffix, out var createdNew);
        var activateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, EventName + suffix);
        return new SingleInstance(mutex, activateEvent, createdNew);
    }

    /// <summary>Called by a second instance to wake the first one.</summary>
    public void SignalFirstInstance() => _activateEvent.Set();

    /// <summary>Called by the first instance; <paramref name="onActivated"/> runs on a thread-pool thread.</summary>
    public void ListenForActivation(Action onActivated)
    {
        _registration = ThreadPool.RegisterWaitForSingleObject(_activateEvent, (_, _) => onActivated(), null, Timeout.Infinite, executeOnlyOnce: false);
    }

    public void Dispose()
    {
        _registration?.Unregister(null);
        if (IsFirst)
        {
            try
            {
                _mutex.ReleaseMutex();
            }
            catch (ApplicationException)
            {
                // Not owned by this thread anymore.
            }
        }

        _mutex.Dispose();
        _activateEvent.Dispose();
    }
}
