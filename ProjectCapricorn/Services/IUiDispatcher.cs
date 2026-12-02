using System;
using System.Threading.Tasks;

namespace ProjectCapricorn.Services;

/// <summary>
/// Абстракция таймера UI-потока для изоляции сервисов от WPF DispatcherTimer.
/// </summary>
public interface IUiTimer : IDisposable
{
    TimeSpan Interval { get; set; }
    bool IsEnabled { get; }
    event EventHandler? Tick;
    void Start();
    void Stop();
}

/// <summary>
/// Абстракция диспетчера UI-потока для изоляции координатора от конкретного окна WPF.
/// </summary>
public interface IUiDispatcher
{
    bool IsAvailable { get; }
    void Invoke(Action action);
    Task BeginInvoke(Action action);
    IUiTimer CreateTimer();
}
