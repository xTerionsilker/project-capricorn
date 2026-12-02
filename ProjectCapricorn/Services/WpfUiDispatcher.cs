using System;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace ProjectCapricorn.Services;

/// <summary>
/// WPF-адаптер диспетчера и таймеров UI-потока.
/// </summary>
public sealed class WpfUiDispatcher : IUiDispatcher
{
    private readonly Dispatcher _dispatcher;

    public WpfUiDispatcher(Dispatcher dispatcher)
    {
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
    }

    public bool IsAvailable => !_dispatcher.HasShutdownStarted && !_dispatcher.HasShutdownFinished;

    public void Invoke(Action action) => _dispatcher.Invoke(action);

    public Task BeginInvoke(Action action) => _dispatcher.BeginInvoke(action).Task;

    public IUiTimer CreateTimer() => new WpfUiTimer();
}

internal sealed class WpfUiTimer : IUiTimer
{
    private readonly DispatcherTimer _timer = new();

    public TimeSpan Interval
    {
        get => _timer.Interval;
        set => _timer.Interval = value;
    }

    public bool IsEnabled => _timer.IsEnabled;

    public event EventHandler? Tick
    {
        add => _timer.Tick += value;
        remove => _timer.Tick -= value;
    }

    public void Start() => _timer.Start();

    public void Stop() => _timer.Stop();

    public void Dispose() => _timer.Stop();
}
