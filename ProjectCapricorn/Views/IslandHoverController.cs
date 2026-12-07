using System;
using System.Windows;
using System.Windows.Threading;
using ProjectCapricorn.Services;

namespace ProjectCapricorn.Views;

internal sealed class IslandHoverController
{
    private readonly DispatcherTimer _collapseTimer;
    private readonly Action _expand;
    private readonly Action _collapse;

    public IslandHoverController(Action expand, Action collapse)
    {
        _expand = expand ?? throw new ArgumentNullException(nameof(expand));
        _collapse = collapse ?? throw new ArgumentNullException(nameof(collapse));
        _collapseTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(180) };
        _collapseTimer.Tick += (_, _) =>
        {
            _collapseTimer.Stop();
            _collapse();
        };
    }

    public void AttachHoverTracking(Window window, FrameworkElement? interactiveElement = null) =>
        WindowClickThroughHelper.AttachHoverTracking(window, HandleHoverEnter, HandleHoverLeave, interactiveElement);

    public void HandleHoverEnter()
    {
        _collapseTimer.Stop();
        _expand();
    }

    public void HandleHoverLeave()
    {
        _collapseTimer.Stop();
        _collapseTimer.Start();
    }

    public void CancelPendingCollapse() => _collapseTimer.Stop();
}
