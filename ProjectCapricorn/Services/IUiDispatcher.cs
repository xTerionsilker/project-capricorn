using System;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace ProjectCapricorn.Services;

/// <summary>
/// Абстракция диспетчера UI-потока для изоляции координатора от конкретного окна WPF.
/// </summary>
public interface IUiDispatcher
{
    bool IsAvailable { get; }
    void Invoke(Action action);
    Task BeginInvoke(Action action);
}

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
}
