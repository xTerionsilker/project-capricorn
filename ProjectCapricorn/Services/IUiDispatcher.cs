using System;
using System.Threading.Tasks;

namespace ProjectCapricorn.Services;

public interface IUiTimer : IDisposable
{
    TimeSpan Interval { get; set; }
    bool IsEnabled { get; }
    event EventHandler? Tick;
    void Start();
    void Stop();
}

public interface IUiDispatcher
{
    bool IsAvailable { get; }
    void Invoke(Action action);
    Task BeginInvoke(Action action);
    IUiTimer CreateTimer();
}
