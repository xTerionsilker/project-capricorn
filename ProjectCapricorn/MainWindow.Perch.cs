using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using ProjectCapricorn.Constants;
using ProjectCapricorn.Services;

namespace ProjectCapricorn;

public partial class MainWindow
{
    private readonly PerchBehaviorController _behavior = new(Random.Shared);
    private PerchSurface _surface;
    private CapriPerchPose? _pose;
    private double _placementFraction;
    private long _nextPerchCheck;
    private long _lastMotion;
    private Point _returnStart;
    private DisplayMonitorInfo? _perchMonitor;
    private bool _landingPending;

    private bool PerchSuppressed => _isLowResourceMode || _isEffectsSuppressed || WindowAnimationHelper.AreEffectsSuppressed;

    private bool TryPreparePerch(out double windowLeft, out double windowTop)
    {
        DetachPerch();
        windowLeft = windowTop = 0;
        if (_isShuttingDown || _isDragging || _characterBitmaps.Count == 0 || PerchSuppressed) return false;

        var monitor = _coordinator.GetSelectedMonitor();
        _placementFraction = _rand.NextDouble();
        PerchPlacement placement;
        if (!(ForegroundWindowDetector.TryGetForegroundWindowRect(out var r)
            && PerchSurface.Matches(r, monitor) && !ForegroundWindowDetector.IsCoveringMonitor(r)
            && TryPose(new(r, PerchSurfaceKind.Window, PerchEdge.Top), monitor, out placement))
            && !(ForegroundWindowDetector.TryGetTaskbar(monitor, out var bar) && TryPose(bar, monitor, out placement)))
            return false;

        windowLeft = placement.Frame.Left;
        windowTop = placement.Frame.Top;
        _perchMonitor = monitor;
        _behavior.Land(Environment.TickCount64);
        _landingPending = true;
        _nextPerchCheck = 0;
        SetPerchInterval(16);
        _perchTimer.Start();
        return true;
    }

    private bool TryPose(PerchSurface surface, DisplayMonitorInfo monitor, out PerchPlacement placement)
    {
        var geometry = surface.Geometry(monitor);
        foreach (var pose in _behavior.Candidates(_pose))
        {
            if (!CapriPerchCalculator.TryCalculate(geometry, CharacterImage.Width, AuraPadding, pose,
                _placementFraction, out placement) || !SetCurrentSprite(pose.SpriteIndex)) continue;
            _surface = surface;
            _pose = pose;
            PerchRotation.Angle = placement.Angle;
            return true;
        }
        placement = default;
        return false;
    }

    private void SetPerchInterval(int ms)
    {
        var interval = TimeSpan.FromMilliseconds(ms);
        if (_perchTimer.Interval != interval) _perchTimer.Interval = interval;
    }

    private void ResetPerchMotion()
    {
        PerchSquash.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        PerchOffset.BeginAnimation(TranslateTransform.YProperty, null);
    }

    private void DetachPerch()
    {
        _perchTimer.Stop();
        if (_behavior.State != PerchState.Slipped) ReleasePerchRotation();
        else PerchRotation.Angle = 0;
        _behavior.Reset();
        _pose = null;
        _surface = default;
        _landingPending = false;
        ResetPerchMotion();
    }

    private void ReleasePerchRotation()
    {
        PerchRotation.Angle = 0;
        // При развороте прозрачное поле лежачей позы может оказаться сбоку.
        if (_surface.Kind != PerchSurfaceKind.Taskbar || _perchMonitor == null
            || _isDragging || _isAnimating) return;
        var bounds = _perchMonitor.BoundsDip;
        var size = CharacterImage.Width;
        Left = Math.Clamp(Left, bounds.Left - AuraPadding, Math.Max(bounds.Left, bounds.Right - size) - AuraPadding);
        Top = Math.Clamp(Top, bounds.Top - AuraPadding, Math.Max(bounds.Top, bounds.Bottom - size) - AuraPadding);
    }

    private void SlipPerch(PerchSlipReason reason)
    {
        if (_pose == null) return;
        bool retry = _behavior.State == PerchState.Returning;
        _behavior.Slip(reason, Environment.TickCount64);
        if (_behavior.State == PerchState.Free) { DetachPerch(); return; }
        SetPerchInterval(250);
        _landingPending = false;
        ReleasePerchRotation();
        ResetPerchMotion();
        if (retry || reason == PerchSlipReason.Silent || PerchSuppressed) return;
        if (reason == PerchSlipReason.Edge) PlayPerchMotion(10, 0.94);
        bool dragged = reason == PerchSlipReason.Dragged;
        _coordinator.Bubble.Show(dragged ? CapriPhrases.PerchDraggedOff : CapriPhrases.PerchEdgeSlip,
            "[CAPRI//PERCH]", dragged ? "PULLED" : "SLIP", 3, SpeechBubblePriority.Ambient);
    }

    private void PlayPerchMotion(double offset, double squash)
    {
        if (PerchSuppressed) return;
        var motion = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
        motion.KeyFrames.Add(new LinearDoubleKeyFrame(offset, TimeSpan.Zero));
        motion.KeyFrames.Add(new LinearDoubleKeyFrame(-offset * 0.25, TimeSpan.FromMilliseconds(115)));
        motion.KeyFrames.Add(new LinearDoubleKeyFrame(0, TimeSpan.FromMilliseconds(260)));
        PerchOffset.BeginAnimation(TranslateTransform.YProperty, motion);
        PerchSquash.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1, squash,
            TimeSpan.FromMilliseconds(120)) { AutoReverse = true, FillBehavior = FillBehavior.Stop });
    }

    private void PerchTimer_Tick(object? sender, EventArgs e)
    {
        if (_pose == null || _isShuttingDown) { DetachPerch(); return; }
        if (_isAnimating || _isDragging || _isGliding) return;
        if (_isDeparted) { DetachPerch(); return; }
        long now = Environment.TickCount64;
        if (PerchSuppressed)
        {
            var owner = _surface.Physical;
            if (!ForegroundWindowDetector.IsWindowAlive(owner.Handle, owner.ProcessId)
                || !ForegroundWindowDetector.IsOnMonitor(owner.Handle, owner.Monitor))
            {
                DetachPerch();
                return;
            }
            if (_behavior.State != PerchState.Suspended) ResetPerchMotion();
            _behavior.Suspend(true, now);
            _nextPerchCheck = 0;
            SetPerchInterval(500);
            return;
        }
        _behavior.Suspend(false, now);
        var old = _surface.Physical;
        bool waiting = _behavior.State == PerchState.Slipped;
        SetPerchInterval(waiting ? 250 : 16);
        if (waiting)
        {
            if (!ForegroundWindowDetector.IsWindowAlive(old.Handle, old.ProcessId)
                || !ForegroundWindowDetector.IsOnMonitor(old.Handle, old.Monitor)
                || !ForegroundWindowDetector.IsOnMonitor(new WindowInteropHelper(this).Handle, old.Monitor))
            {
                DetachPerch();
                return;
            }
            if (!_behavior.BeginReturn(now)) return;
            _returnStart = new(Left, Top);
        }

        if (!ForegroundWindowDetector.TryGetWindowPhysicalRect(old.Handle, out var basic))
        {
            if (!ForegroundWindowDetector.IsWindowAlive(old.Handle, old.ProcessId)) DetachPerch();
            else SlipPerch(PerchSlipReason.Silent);
            return;
        }
        if (basic.ProcessId != old.ProcessId) { DetachPerch(); return; }
        bool moved = basic.Left != old.Left || basic.Top != old.Top || basic.Right != old.Right || basic.Bottom != old.Bottom;
        if (_behavior.State is PerchState.Settling or PerchState.TransitioningPose && !_landingPending && now >= _behavior.Due)
            _behavior.Rest(now);
        bool shift = _behavior.State == PerchState.Perched && now >= _behavior.Due;
        bool returning = _behavior.State == PerchState.Returning;
        if (!moved && !shift && !returning && now < _nextPerchCheck) return;
        if (now >= _nextPerchCheck || waiting || _perchMonitor == null)
        {
            _perchMonitor = _coordinator.GetSelectedMonitor();
            _nextPerchCheck = now + 1000;
        }

        if (!ForegroundWindowDetector.TryGetWindowRect(old.Handle, out var rect) || !_surface.SameOwner(rect))
        {
            DetachPerch();
            return;
        }
        var monitor = _perchMonitor;
        if (!PerchSurface.Matches(rect, monitor)) { DetachPerch(); return; }
        var current = _surface with { Physical = rect };
        if (current.Kind == PerchSurfaceKind.Taskbar
            ? !ForegroundWindowDetector.TryReadTaskbar(rect, monitor, out current)
            : ForegroundWindowDetector.IsCoveringMonitor(rect))
        {
            SlipPerch(PerchSlipReason.Silent);
            return;
        }

        _surface = current;
        PerchPlacement target;
        if (shift && TryPose(current, monitor, out target))
        {
            _behavior.Land(now, shift: true);
            PlayPerchMotion(-9, 0.89);
        }
        else
        {
            if (shift) _behavior.Rest(now);
            if (!CapriPerchCalculator.TryCalculate(current.Geometry(monitor), CharacterImage.Width,
                AuraPadding, _pose, _placementFraction, out target))
            {
                SlipPerch(returning ? _behavior.Reason : PerchSlipReason.Edge);
                return;
            }
        }

        if (returning)
        {
            double progress = Math.Clamp((now - _behavior.Due) / 420.0, 0, 1);
            PerchRotation.Angle = target.Angle;
            if (progress < 1)
            {
                SetPerchInterval(16);
                double t = progress * progress * (3 - 2 * progress);
                Left = _returnStart.X + (target.Frame.Left - _returnStart.X) * t;
                Top = _returnStart.Y + (target.Frame.Top - _returnStart.Y) * t;
                return;
            }
            SetCurrentSprite(_pose.SpriteIndex);
            if (_behavior.Reason != PerchSlipReason.Silent)
                _coordinator.Bubble.Show(CapriPhrases.PerchReturn, "[CAPRI//PERCH]", "BACK", 3, SpeechBubblePriority.Ambient);
        }
        PerchRotation.Angle = target.Angle;
        Left = target.Frame.Left;
        Top = target.Frame.Top;
        if (_landingPending || returning)
        {
            _landingPending = false;
            _behavior.Land(now);
            PlayPerchMotion(-12, 0.90);
        }
        else if (moved && _behavior.State == PerchState.Perched && now - _lastMotion > 400)
            PlayPerchMotion(-3, 0.96);
        if (moved) _lastMotion = now;
    }
}
