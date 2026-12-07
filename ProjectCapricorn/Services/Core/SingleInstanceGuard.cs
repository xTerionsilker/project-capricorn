using System.Threading;

namespace ProjectCapricorn.Services;

public sealed class SingleInstanceGuard : IDisposable
{
    public const string DefaultMutexName = @"Local\ProjectCapricorn_SingleInstance_Mutex";
    public const string DefaultActivationEventName = @"Local\ProjectCapricorn_ActivateExisting_Event";

    private readonly string _mutexName;
    private readonly string _activationEventName;
    private Mutex? _mutex;
    private EventWaitHandle? _activationEvent;
    private RegisteredWaitHandle? _registeredWait;

    public SingleInstanceGuard(
        string mutexName = DefaultMutexName,
        string activationEventName = DefaultActivationEventName)
    {
        _mutexName = mutexName;
        _activationEventName = activationEventName;
    }

    public bool TryAcquire()
    {
        if (_mutex != null) return true;

        var mutex = new Mutex(initiallyOwned: false, _mutexName);
        bool acquired;
        try
        {
            acquired = mutex.WaitOne(0, false);
        }
        catch (AbandonedMutexException)
        {
            acquired = true;
        }

        if (!acquired)
        {
            mutex.Dispose();
            return false;
        }

        _mutex = mutex;
        return true;
    }

    public void SignalExistingInstance()
    {
        using var signalEvent = new EventWaitHandle(false, EventResetMode.AutoReset, _activationEventName);
        signalEvent.Set();
    }

    public void StartListening(Action onActivated)
    {
        if (_activationEvent != null) return;

        _activationEvent = new EventWaitHandle(false, EventResetMode.AutoReset, _activationEventName);
        _registeredWait = ThreadPool.RegisterWaitForSingleObject(
            _activationEvent,
            (_, timedOut) =>
            {
                if (!timedOut) onActivated();
            },
            null,
            Timeout.Infinite,
            executeOnlyOnce: false);
    }

    public void Dispose()
    {
        _registeredWait?.Unregister(null);
        _registeredWait = null;

        _activationEvent?.Dispose();
        _activationEvent = null;

        if (_mutex != null)
        {
            try
            {
                _mutex.ReleaseMutex();
            }
            catch (ApplicationException)
            {
            }

            _mutex.Dispose();
            _mutex = null;
        }
    }
}
