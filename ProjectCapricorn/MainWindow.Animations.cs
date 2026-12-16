using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using ProjectCapricorn.Constants;
using ProjectCapricorn.Models;
using ProjectCapricorn.Services;
using ProjectCapricorn.Views;

namespace ProjectCapricorn;

public partial class MainWindow
{
    private static DoubleAnimationUsingKeyFrames CreateDiscreteKeyFrames(params (int Ms, double Value)[] frames)
    {
        var anim = new DoubleAnimationUsingKeyFrames();
        foreach (var (ms, val) in frames)
        {
            anim.KeyFrames.Add(new DiscreteDoubleKeyFrame(val, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(ms))));
        }
        return anim;
    }

    public void ToggleOrBringCapri()
    {
        if (_isDeparted) ArriveWithLightning();
        else DepartWithLightning();
    }

    public void DepartWithLightning()
    {
        if (_isDeparted || _isAnimating) return;
        StopGlide();
        _isAnimating = true;
        _coordinator.Bubble.Close();

        ChangeToRandomSprite();
        SplitAura(spreadMultiplier: 2.8, opacity: 0.75);
        _coordinator.Sound.Play(SoundEffect.GlitchBurst);

        var glitchX = CreateDiscreteKeyFrames((35, -12), (70, 10), (105, -8), (140, 14), (DepartPreGlitchMs, 0));
        var preScaleX = CreateDiscreteKeyFrames((70, 1.10), (130, 0.92), (DepartPreGlitchMs, 1.0));
        var glitchOp = CreateDiscreteKeyFrames((35, 0.35), (85, 0.95), (130, 0.25), (DepartPreGlitchMs, 1.0));
        glitchOp.Completed += (_, _) =>
        {
            if (!_isShuttingDown) LaunchDepartureBolt();
        };

        CharacterTranslate.BeginAnimation(TranslateTransform.XProperty, glitchX);
        CharacterScale.BeginAnimation(ScaleTransform.ScaleXProperty, preScaleX);
        BeginAnimation(OpacityProperty, glitchOp);
    }

    private void LaunchDepartureBolt()
    {
        if (_isShuttingDown) return;
        _coordinator.SetCharacterOnScreen(false);
        BeginAnimation(LeftProperty, null);
        BeginAnimation(TopProperty, null);

        double width = CharacterImage.Width > 0 ? CharacterImage.Width : BaseSize;
        double height = CharacterImage.Height > 0 ? CharacterImage.Height : BaseSize;
        double scale = width / BaseSize;
        double cx = Left + AuraPadding + (width / 2.0);
        double cy = Top + AuraPadding + (height / 2.0);

        var monitor = _coordinator.GetSelectedMonitor();
        Point edgePoint = FindNearestEdge(cx, cy, monitor.WorkAreaDip);
        double edgeLeft = edgePoint.X - AuraPadding - (width / 2.0);
        double edgeTop = edgePoint.Y - AuraPadding - (height / 2.0);

        _coordinator.Sound.Play(SoundEffect.DepartLightning);
        _coordinator.ScreenGlitch.TriggerBurst(ScreenGlitchLevel.Strong, 240);
        LightningOverlayWindow.StrikeCinematic(
            new Point(cx, cy), edgePoint, showLockOnReticle: false, preStrikeMs: 0, strikeMs: 340,
            shockwaveRadius: 110 * scale, shockwaveOrigin: new Point(cx, cy), targetBounds: monitor.WorkAreaDip);

        var launchEase = new ExponentialEase { EasingMode = EasingMode.EaseIn };
        var leftAnim = new DoubleAnimation(Left, edgeLeft, TimeSpan.FromMilliseconds(DepartLaunchMs)) { EasingFunction = launchEase };
        var topAnim = new DoubleAnimation(Top, edgeTop, TimeSpan.FromMilliseconds(DepartLaunchMs)) { EasingFunction = launchEase };
        var fadeAnim = new DoubleAnimation(1.0, 0.0, TimeSpan.FromMilliseconds(DepartLaunchMs));
        var scaleXAnim = new DoubleAnimation(1.0, 0.12, TimeSpan.FromMilliseconds(DepartLaunchMs));
        var scaleYAnim = new DoubleAnimation(1.0, 0.12, TimeSpan.FromMilliseconds(DepartLaunchMs));

        fadeAnim.Completed += (_, _) =>
        {
            if (_isShuttingDown) return;
            _isDeparted = true;
            _isAnimating = false;
            Visibility = Visibility.Hidden;
            _coordinator.SetCharacterOnScreen(false);
            SyncGlitchTimerState();
            _coordinator.ResetWakeWord();
            BeginAnimation(LeftProperty, null);
            BeginAnimation(TopProperty, null);
            ResetCharacterTransforms();
        };

        BeginAnimation(LeftProperty, leftAnim);
        BeginAnimation(TopProperty, topAnim);
        CharacterScale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleXAnim);
        CharacterScale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleYAnim);
        BeginAnimation(OpacityProperty, fadeAnim);
    }

    public void ArriveWithLightning(
        string? arrivalMessage = null,
        string? header = null,
        string? status = null,
        int displaySeconds = 3,
        bool suppressDefaultArrivalMessage = false)
    {
        if (!_isDeparted && !_isAnimating)
        {
            ResetIdleTimer();
            if (!string.IsNullOrEmpty(arrivalMessage))
            {
                _coordinator.Bubble.Show(arrivalMessage, header ?? "[CAPRI//ONLINE]", status ?? "READY", displaySeconds, SpeechBubblePriority.Normal);
            }
            return;
        }
        if (_isAnimating) return;
        _isAnimating = true;
        _pendingArrivalMessage = arrivalMessage;
        _pendingArrivalHeader = header;
        _pendingArrivalStatus = status;
        _pendingArrivalSeconds = displaySeconds;
        _suppressDefaultArrivalMessage = suppressDefaultArrivalMessage;
        ResetIdleTimer();

        double width = CharacterImage.Width > 0 ? CharacterImage.Width : BaseSize;
        double height = CharacterImage.Height > 0 ? CharacterImage.Height : BaseSize;
        double scale = width / BaseSize;
        var work = _coordinator.GetSelectedMonitor().WorkAreaDip;
        double targetLeft = (work.Left + 40) + (_rand.NextDouble() * Math.Max(0, work.Right - (width + AuraPadding * 2.0) - 40 - (work.Left + 40)));
        double targetTop = (work.Top + 40) + (_rand.NextDouble() * Math.Max(0, work.Bottom - (height + AuraPadding * 2.0) - 40 - (work.Top + 40)));
        Point targetCenter = new(targetLeft + AuraPadding + (width / 2.0), targetTop + AuraPadding + (height / 2.0));

        Point startPoint = FindNearestEdge(targetCenter.X, targetCenter.Y, work);
        double startLeft = startPoint.X - AuraPadding - (width / 2.0);
        double startTop = startPoint.Y - AuraPadding - (height / 2.0);
        Left = startLeft; Top = startTop; Opacity = 0; Visibility = Visibility.Visible;

        ChangeToRandomSprite();
        ResetCharacterTransforms();
        SplitAura(spreadMultiplier: 3.0, opacity: 0.75);
        _coordinator.Sound.Play(SoundEffect.GlitchBurst);

        LightningOverlayWindow.StrikeCinematic(
            startPoint, targetCenter, showLockOnReticle: true, preStrikeMs: ArrivePreStrikeMs, strikeMs: 360,
            shockwaveRadius: 130 * scale, shockwaveOrigin: targetCenter,
            onStrikeStart: () =>
            {
                if (_isShuttingDown) return;
                _coordinator.Sound.Play(SoundEffect.ArriveLightning);
                _coordinator.ScreenGlitch.TriggerBurst(ScreenGlitchLevel.Horrible, 220);

                var flyEase = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.25 };
                var leftAnim = new DoubleAnimation(startLeft, targetLeft, TimeSpan.FromMilliseconds(ArriveFlyMs)) { EasingFunction = flyEase };
                var topAnim = new DoubleAnimation(startTop, targetTop, TimeSpan.FromMilliseconds(ArriveFlyMs)) { EasingFunction = flyEase };
                var opAnim = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(ArriveFlyMs));
                opAnim.Completed += (_, _) => { if (!_isShuttingDown) StabilizeArrival(targetLeft, targetTop); };

                BeginAnimation(LeftProperty, leftAnim);
                BeginAnimation(TopProperty, topAnim);
                BeginAnimation(OpacityProperty, opAnim);
            },
            targetBounds: work);
    }

    private void StabilizeArrival(double targetLeft, double targetTop)
    {
        Left = targetLeft;
        Top = targetTop;
        BeginAnimation(LeftProperty, null);
        BeginAnimation(TopProperty, null);

        ChangeToRandomSprite();
        JitterAura();

        var glitchX = CreateDiscreteKeyFrames((35, -10), (75, 8), (125, -4), (ArriveStabilizeMs, 0));
        var glitchScaleX = CreateDiscreteKeyFrames((45, 0.86), (105, 1.12), (ArriveStabilizeMs, 1.0));
        var glitchScaleY = CreateDiscreteKeyFrames((45, 1.18), (105, 0.90), (ArriveStabilizeMs, 1.0));
        var glitchOp = CreateDiscreteKeyFrames((35, 0.45), (85, 1.0), (135, 0.65), (ArriveStabilizeMs, 1.0));

        glitchOp.Completed += (_, _) =>
        {
            if (_isShuttingDown) return;
            ResetCharacterTransforms();
            _isDeparted = false;
            _isAnimating = false;
            SyncGlitchTimerState();
            _coordinator.SetCharacterOnScreen(true);
            UpdateBubblePosition();
            FlushPendingArrivalBubble();
        };

        CharacterTranslate.BeginAnimation(TranslateTransform.XProperty, glitchX);
        CharacterScale.BeginAnimation(ScaleTransform.ScaleXProperty, glitchScaleX);
        CharacterScale.BeginAnimation(ScaleTransform.ScaleYProperty, glitchScaleY);
        BeginAnimation(OpacityProperty, glitchOp);
    }

    private void FlushPendingArrivalBubble()
    {
        string? customMessage = _pendingArrivalMessage;
        string? customHeader = _pendingArrivalHeader;
        string? customStatus = _pendingArrivalStatus;
        int customSeconds = _pendingArrivalSeconds;
        bool suppressDefault = _suppressDefaultArrivalMessage;
        _pendingArrivalMessage = null;
        _pendingArrivalHeader = null;
        _pendingArrivalStatus = null;
        _suppressDefaultArrivalMessage = false;

        if (!string.IsNullOrEmpty(customMessage))
        {
            _coordinator.Bubble.Show(customMessage, customHeader ?? "[CAPRI//ONLINE]", customStatus ?? "READY", customSeconds, SpeechBubblePriority.Normal);
        }
        else if (!suppressDefault)
        {
            _coordinator.Bubble.Show(CapriPhrases.ArriveOnline, "[CAPRI//ONLINE]", "READY", 3, SpeechBubblePriority.Ambient);
        }
    }

    public void PlayStartupMaterialize(bool isFirstRun) =>
        PlayMaterializeAnimation(forShutdown: false, isFirstRun: isFirstRun);

    private void PlayMaterializeAnimation(bool forShutdown, bool isFirstRun = false)
    {
        _isAnimating = true;
        SplitAura(spreadMultiplier: 2.4, opacity: 0.75);
        _coordinator.Sound.Play(SoundEffect.StartupBoot);

        var scaleX = CreateDiscreteKeyFrames((0, 1.35), (90, 0.88), (210, 1.06), (StartupAnimMs, 1.0));
        var scaleY = CreateDiscreteKeyFrames((0, 0.04), (90, 1.15), (210, 0.94), (StartupAnimMs, 1.0));
        var shiftX = CreateDiscreteKeyFrames((50, -10), (130, 8), (230, -5), (StartupAnimMs, 0));
        var opacityAnim = CreateDiscreteKeyFrames((0, 0.0), (55, 0.85), (120, 0.20), (195, 1.0), (260, 0.65), (StartupAnimMs, 1.0));

        opacityAnim.Completed += (_, _) =>
        {
            if (forShutdown)
            {
                ResetCharacterTransforms();
                _isDeparted = false;
                PlayShutdownCollapseAnimation();
                return;
            }
            if (_isShuttingDown) return;
            ResetCharacterTransforms();
            JitterAura();
            _isAnimating = false;
            ResetIdleTimer();
            if (isFirstRun)
            {
                _coordinator.Bubble.Show(CapriPhrases.FirstRunClaim, "[CAPRI//INTRUSION]", "CLAIMED", 5);
            }
            else
            {
                _coordinator.Bubble.Show(CapriPhrases.BootOnline, "[CAPRI//BOOT]", "ONLINE", 3);
            }
        };

        CharacterScale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleX);
        CharacterScale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleY);
        CharacterTranslate.BeginAnimation(TranslateTransform.XProperty, shiftX);
        BeginAnimation(OpacityProperty, opacityAnim);
    }

    private void PlayShutdownCollapseAnimation()
    {
        SplitAura(spreadMultiplier: 3.0, opacity: 0.85);
        _coordinator.Sound.Play(SoundEffect.ShutdownPowerOff);

        var scaleX = CreateDiscreteKeyFrames((85, 1.45), (ShutdownAnimMs, 0.0));
        var scaleY = CreateDiscreteKeyFrames((85, 0.06), (ShutdownAnimMs, 0.0));
        var shiftX = CreateDiscreteKeyFrames((45, 12), (140, -14), (ShutdownAnimMs, 0));
        var opacityAnim = CreateDiscreteKeyFrames((60, 0.85), (170, 0.25), (ShutdownAnimMs, 0.0));

        opacityAnim.Completed += (_, _) =>
        {
            _allowImmediateClose = true;
            Application.Current.Shutdown();
        };

        CharacterScale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleX);
        CharacterScale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleY);
        CharacterTranslate.BeginAnimation(TranslateTransform.XProperty, shiftX);
        BeginAnimation(OpacityProperty, opacityAnim);
    }

    private void EvadeEdgeWithTeleport()
    {
        if (_isAnimating || _isDeparted || _isShuttingDown) return;
        _isAnimating = true;
        _coordinator.Bubble.Close();

        double width = CharacterImage.Width > 0 ? CharacterImage.Width : BaseSize;
        double height = CharacterImage.Height > 0 ? CharacterImage.Height : BaseSize;
        double scale = width / BaseSize;
        double totalWidth = width + (AuraPadding * 2.0);
        double totalHeight = height + (AuraPadding * 2.0);
        Point startCenter = new(Left + AuraPadding + (width / 2.0), Top + AuraPadding + (height / 2.0));

        SplitAura(spreadMultiplier: 2.5, opacity: 0.75);
        _coordinator.Sound.Play(SoundEffect.GlitchBurst);

        var vanishDuration = TimeSpan.FromMilliseconds(120);
        var vanishOp = new DoubleAnimation(1.0, 0.0, vanishDuration);
        var vanishScaleX = new DoubleAnimation(1.0, 0.25, vanishDuration);
        var vanishScaleY = new DoubleAnimation(1.0, 1.35, vanishDuration);

        vanishOp.Completed += (_, _) =>
        {
            if (_isShuttingDown || _isDeparted) { _isAnimating = false; return; }

            var work = _coordinator.GetSelectedMonitor().WorkAreaDip;
            Point targetPos = DragThrowPhysics.PickSafeRespawnPosition(work, totalWidth, totalHeight, startCenter, _rand);
            Point targetCenter = new(targetPos.X + AuraPadding + (width / 2.0), targetPos.Y + AuraPadding + (height / 2.0));

            Left = targetPos.X; Top = targetPos.Y;
            ChangeToRandomSprite();
            ResetCharacterTransforms();
            SplitAura(spreadMultiplier: 2.4, opacity: 0.7);

            _coordinator.Sound.Play(SoundEffect.ArriveLightning);
            _coordinator.ScreenGlitch.TriggerBurst(ScreenGlitchLevel.Medium, 160);
            LightningOverlayWindow.StrikeCinematic(
                startCenter, targetCenter, showLockOnReticle: false, preStrikeMs: 0, strikeMs: 260,
                shockwaveRadius: 95 * scale, shockwaveOrigin: targetCenter, targetBounds: work);

            var appearDuration = TimeSpan.FromMilliseconds(160);
            var appearOp = new DoubleAnimation(0.0, 1.0, appearDuration);
            var appearScaleX = new DoubleAnimation(1.25, 1.0, appearDuration) { EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.25 } };
            var appearScaleY = new DoubleAnimation(0.75, 1.0, appearDuration) { EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.25 } };
            appearOp.Completed += (_, _) =>
            {
                ResetCharacterTransforms();
                JitterAura();
                _isAnimating = false;
                ResetIdleTimer();
                UpdateBubblePosition();
            };

            BeginAnimation(OpacityProperty, appearOp);
            CharacterScale.BeginAnimation(ScaleTransform.ScaleXProperty, appearScaleX);
            CharacterScale.BeginAnimation(ScaleTransform.ScaleYProperty, appearScaleY);
        };

        BeginAnimation(OpacityProperty, vanishOp);
        CharacterScale.BeginAnimation(ScaleTransform.ScaleXProperty, vanishScaleX);
        CharacterScale.BeginAnimation(ScaleTransform.ScaleYProperty, vanishScaleY);
    }

    private void ResetCharacterTransforms()
    {
        CharacterScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        CharacterScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        CharacterTranslate.BeginAnimation(TranslateTransform.XProperty, null);
        CharacterScale.ScaleX = 1.0;
        CharacterScale.ScaleY = 1.0;
        CharacterTranslate.X = 0;
    }

    private void SplitAura(double spreadMultiplier, double opacity)
    {
        double scale = (CharacterImage.Width > 0 ? (CharacterImage.Width / BaseSize) : 1.0) * spreadMultiplier;
        AuraTransform1.X = -10 * scale;
        AuraTransform1.Y = _rand.Next(-4, 5) * scale;
        AuraLayer1.Opacity = opacity;
        AuraLayer1.Fill = AuraColorBrushes[2];

        AuraTransform2.X = 10 * scale;
        AuraTransform2.Y = _rand.Next(-4, 5) * scale;
        AuraLayer2.Opacity = opacity;
        AuraLayer2.Fill = AuraColorBrushes[0];

        AuraTransform3.X = _rand.Next(-5, 6) * scale;
        AuraTransform3.Y = -10 * scale;
        AuraLayer3.Opacity = opacity * 0.85;
        AuraLayer3.Fill = AuraColorBrushes[1];
    }

    public void JitterAura()
    {
        if (_isDeparted) return;

        double scale = CharacterImage.Width > 0 ? (CharacterImage.Width / BaseSize) : 1.0;

        AuraTransform1.X = _rand.Next(-12, -4) * scale;
        AuraTransform1.Y = _rand.Next(-6, 7) * scale;
        AuraLayer1.Opacity = 0.35 + (_rand.NextDouble() * 0.20);
        AuraLayer1.Fill = AuraColorBrushes[_rand.Next(AuraColorBrushes.Length)];

        AuraTransform2.X = _rand.Next(5, 13) * scale;
        AuraTransform2.Y = _rand.Next(-6, 7) * scale;
        AuraLayer2.Opacity = 0.35 + (_rand.NextDouble() * 0.20);
        AuraLayer2.Fill = AuraColorBrushes[_rand.Next(AuraColorBrushes.Length)];

        AuraTransform3.X = _rand.Next(-8, 9) * scale;
        AuraTransform3.Y = (_rand.Next(0, 2) == 0 ? _rand.Next(-12, -4) : _rand.Next(5, 13)) * scale;
        AuraLayer3.Opacity = 0.30 + (_rand.NextDouble() * 0.20);
        AuraLayer3.Fill = AuraColorBrushes[_rand.Next(AuraColorBrushes.Length)];
    }

    private static Point FindNearestEdge(double x, double y, Rect work)
    {
        double distTop = Math.Abs(y - work.Top);
        double distBottom = Math.Abs(work.Bottom - y);
        double distLeft = Math.Abs(x - work.Left);
        double distRight = Math.Abs(work.Right - x);

        double min = Math.Min(Math.Min(distTop, distBottom), Math.Min(distLeft, distRight));
        if (min == distTop) return new Point(x, work.Top);
        if (min == distBottom) return new Point(x, work.Bottom);
        if (min == distLeft) return new Point(work.Left, y);
        return new Point(work.Right, y);
    }

    private void SyncGlitchTimerState()
    {
        bool shouldRun = !_isLowResourceMode && !_isEffectsSuppressed && !_isDeparted;
        if (shouldRun)
        {
            if (!_glitchTimer.IsEnabled) _glitchTimer.Start();
        }
        else
        {
            _glitchTimer.Stop();
            HideAllGlitchRects();
        }
    }

    private void HideAllGlitchRects()
    {
        foreach (var rect in _glitchRectPool) rect.Visibility = Visibility.Collapsed;
    }

    private void GlitchTimer_Tick(object? sender, EventArgs e)
    {
        if (_isDeparted || Visibility != Visibility.Visible || Opacity <= 0.05)
        {
            HideAllGlitchRects();
            return;
        }

        _glitchTicks++;
        if (_glitchTicks % 3 == 0) JitterAura();

        RenderGlitchArtifacts(isBurst: _isAnimating);
    }

    private void RenderGlitchArtifacts(bool isBurst)
    {
        double w = CharacterImage.Width > 0 ? CharacterImage.Width : BaseSize;
        double h = CharacterImage.Height > 0 ? CharacterImage.Height : BaseSize;
        int count = isBurst ? _rand.Next(8, 16) : _rand.Next(2, 6);

        for (int i = 0; i < count; i++)
        {
            Rectangle rect;
            if (i < _glitchRectPool.Count)
            {
                rect = _glitchRectPool[i];
                rect.Visibility = Visibility.Visible;
            }
            else
            {
                rect = new Rectangle();
                _glitchRectPool.Add(rect);
                GlitchCanvas.Children.Add(rect);
            }

            double barWidth = _rand.Next((int)(w * 0.15), (int)(w * 0.90));
            double barHeight = _rand.Next(2, isBurst ? 10 : 7);
            double left = _rand.Next(0, Math.Max(1, (int)(w - barWidth)));
            double top = _rand.Next(0, Math.Max(1, (int)(h - barHeight)));

            rect.Width = barWidth;
            rect.Height = barHeight;
            rect.Fill = PaletteBrushes[_rand.Next(PaletteBrushes.Length)];
            rect.Opacity = 0.45 + (_rand.NextDouble() * 0.45);
            Canvas.SetLeft(rect, left);
            Canvas.SetTop(rect, top);
        }

        for (int i = count; i < _glitchRectPool.Count; i++)
        {
            _glitchRectPool[i].Visibility = Visibility.Collapsed;
        }
    }
}
