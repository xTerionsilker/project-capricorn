using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using ProjectCapricorn.Services;

namespace ProjectCapricorn;

public partial class MainWindow
{
    private bool _dragMoved;

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        StopGlide();
        ResetIdleTimer();
        _coordinator.ScheduleNextSelfReminder();
        if (e.ChangedButton == MouseButton.Left && !_isAnimating)
        {
            _dragMoved = false;
            _isDragging = true;
            _dragAnchor = e.GetPosition(this);
            _dragPhysics.Reset();
            _trailOverlay?.ResetChain();
            CaptureMouse();
        }
    }

    private void Window_MouseLeftButtonUp(object sender, MouseButtonEventArgs e) => EndDrag();

    private void Window_LostMouseCapture(object sender, MouseEventArgs e) => EndDrag();

    private void EndDrag()
    {
        if (!_isDragging) return;
        _isDragging = false;
        if (IsMouseCaptured) ReleaseMouseCapture();
        UpdateBubblePosition();

        if (!_isAnimating && !_isDeparted && !_isShuttingDown)
        {
            (double vx, double vy) = _dragPhysics.ComputeReleaseVelocity(Stopwatch.GetTimestamp());
            if (vx != 0.0 || vy != 0.0) StartGlide(vx, vy);
        }
    }

    private void Window_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        ResetIdleTimer();
        _coordinator.OpenSettingsWindow();
    }

    private void Window_MouseEnter(object sender, MouseEventArgs e)
    {
        ResetIdleTimer();
        PlayHoverSquash();
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        ResetIdleTimer();
        const double step = 24.0;
        switch (e.Key)
        {
            case Key.Left: DetachPerch(); Left -= step; e.Handled = true; break;
            case Key.Right: DetachPerch(); Left += step; e.Handled = true; break;
            case Key.Up: DetachPerch(); Top -= step; e.Handled = true; break;
            case Key.Down: DetachPerch(); Top += step; e.Handled = true; break;
            case Key.Enter:
            case Key.Space:
            case Key.Apps:
                _coordinator.OpenSettingsWindow();
                e.Handled = true;
                break;
            case Key.Escape:
                DepartWithLightning();
                e.Handled = true;
                break;
        }
    }

    private void Window_MouseMove(object sender, MouseEventArgs e)
    {
        ResetIdleTimer();
        if (_isDragging && e.LeftButton == MouseButtonState.Pressed)
        {
            Point current = e.GetPosition(this);
            double dx = current.X - _dragAnchor.X;
            double dy = current.Y - _dragAnchor.Y;
            if (!_dragMoved)
            {
                if (Math.Abs(dx) < SystemParameters.MinimumHorizontalDragDistance
                    && Math.Abs(dy) < SystemParameters.MinimumVerticalDragDistance) return;
                _dragMoved = true;
                if (_behavior.State is PerchState.Slipped or PerchState.Suspended or PerchState.Returning)
                    DetachPerch();
                else
                    SlipPerch(PerchSlipReason.Dragged);
            }
            Left += dx;
            Top += dy;
            _dragPhysics.RecordDragDelta(dx, dy, Stopwatch.GetTimestamp());
            EmitCharacterTrail(isThrowGlide: false);
            UpdateBubblePosition();
        }
    }

    private void StartGlide(double vx, double vy)
    {
        // Посадка уже сорвана драгом (SlipPerch с pending-возвратом) — glide её не трогает.
        _glideVx = vx;
        _glideVy = vy;
        _lastGlideTicks = Stopwatch.GetTimestamp();
        if (_isGliding) return;

        _isGliding = true;
        CompositionTarget.Rendering += OnGlideRendering;
    }

    private void StopGlide()
    {
        if (!_isGliding) return;
        _isGliding = false;
        _trailOverlay?.ResetChain();
        CompositionTarget.Rendering -= OnGlideRendering;
    }

    private void OnGlideRendering(object? sender, EventArgs e)
    {
        if (!_isGliding || _isAnimating || _isDeparted || _isShuttingDown)
        {
            StopGlide();
            return;
        }

        long nowTicks = Stopwatch.GetTimestamp();
        double dt = Math.Min(0.05, Math.Max(0.0, (nowTicks - _lastGlideTicks) / (double)Stopwatch.Frequency));
        _lastGlideTicks = nowTicks;

        double left = Left;
        double top = Top;
        bool moving = DragThrowPhysics.StepGlide(ref left, ref top, ref _glideVx, ref _glideVy, dt);
        Left = left;
        Top = top;
        EmitCharacterTrail(isThrowGlide: true, _glideVx, _glideVy);
        UpdateBubblePosition();
        ResetIdleTimer();

        double width = CharacterImage.Width > 0 ? CharacterImage.Width : BaseSize;
        double height = CharacterImage.Height > 0 ? CharacterImage.Height : BaseSize;
        var charBounds = new Rect(Left + AuraPadding, Top + AuraPadding, width, height);
        var work = _coordinator.GetSelectedMonitor().WorkAreaDip;

        if (DragThrowPhysics.IsApproachingEdge(charBounds, work, _glideVx, _glideVy))
        {
            StopGlide();
            EvadeEdgeWithTeleport();
            return;
        }

        if (!moving) StopGlide();
    }

    private void EmitCharacterTrail(bool isThrowGlide, double vx = 0, double vy = 0)
    {
        if (_trailOverlay == null || _isDeparted || _isShuttingDown) return;
        double width = CharacterImage.Width > 0 ? CharacterImage.Width : BaseSize;
        double height = CharacterImage.Height > 0 ? CharacterImage.Height : BaseSize;
        _trailOverlay.EmitTrail(
            new Point(Left + AuraPadding, Top + AuraPadding),
            width,
            height,
            CharacterImage.Source,
            isThrowGlide,
            vx,
            vy);
    }
}
