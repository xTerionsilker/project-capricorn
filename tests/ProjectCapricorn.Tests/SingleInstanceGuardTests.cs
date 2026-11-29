using ProjectCapricorn.Services;

namespace ProjectCapricorn.Tests;

public class SingleInstanceGuardTests
{
    [Fact]
    public void TryAcquire_BlocksSecondGuardUntilFirstIsDisposed()
    {
        string suffix = Guid.NewGuid().ToString("N");
        string mutexName = $@"Local\ProjectCapricorn_TestMutex_{suffix}";
        string eventName = $@"Local\ProjectCapricorn_TestEvent_{suffix}";

        using var first = new SingleInstanceGuard(mutexName, eventName);
        Assert.True(first.TryAcquire());

        // Mutex is owned by an OS thread on Windows, so test second guard from a dedicated thread
        bool secondAcquired = true;
        var secondThread = new Thread(() =>
        {
            using var second = new SingleInstanceGuard(mutexName, eventName);
            secondAcquired = second.TryAcquire();
        });
        secondThread.Start();
        secondThread.Join();

        Assert.False(secondAcquired);

        first.Dispose();

        bool reacquired = false;
        var thirdThread = new Thread(() =>
        {
            using var third = new SingleInstanceGuard(mutexName, eventName);
            reacquired = third.TryAcquire();
        });
        thirdThread.Start();
        thirdThread.Join();

        Assert.True(reacquired);
    }

    [Fact]
    public void SignalExistingInstance_TriggersListenerCallback()
    {
        string suffix = Guid.NewGuid().ToString("N");
        string mutexName = $@"Local\ProjectCapricorn_TestMutex_{suffix}";
        string eventName = $@"Local\ProjectCapricorn_TestEvent_{suffix}";

        using var listenerGuard = new SingleInstanceGuard(mutexName, eventName);
        using var signaled = new ManualResetEventSlim(false);

        Assert.True(listenerGuard.TryAcquire());
        listenerGuard.StartListening(() => signaled.Set());

        using var secondGuard = new SingleInstanceGuard(mutexName, eventName);
        secondGuard.SignalExistingInstance();

        Assert.True(signaled.Wait(TimeSpan.FromSeconds(2)));
    }
}
