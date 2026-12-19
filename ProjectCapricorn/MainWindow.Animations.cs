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
        DetachPerch();
        _isAnimating = true;
        _coordinator.Bubble.Close();

        // Фаза «предчувствия»: тело не дёргается и спрайт не меняется —
        // аура схлопывается внутрь и заливается фиолетом, Капри слегка
        // кренится к ближайшему краю, где вот-вот откроется шов.
        double width = CharacterImage.Width > 0 ? CharacterImage.Width : BaseSize;
        double height = CharacterImage.Height > 0 ? CharacterImage.Height : BaseSize;
        double cx = Left + AuraPadding + (width / 2.0);
        double cy = Top + AuraPadding + (height / 2.0);
        var monitor = _coordinator.GetSelectedMonitor();
        Point edgePoint = FindNearestEdge(cx, cy, monitor.WorkAreaDip);
        double dx = edgePoint.X - cx;
        double dy = edgePoint.Y - cy;
        double len = Math.Sqrt((dx * dx) + (dy * dy));
        Point dir = len > 0 ? new Point(dx / len, dy / len) : new Point(1, 0);

        _coordinator.Sound.Play(SoundEffect.GlitchBurst);

        AuraLayer1.Fill = CapriPalette.Ultraviolet;
        AuraLayer2.Fill = CapriPalette.Ultraviolet;
        AuraLayer3.Fill = CapriPalette.Ultraviolet;

        var anticipation = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(DepartAnticipationMs));
        anticipation.Completed += (_, _) =>
        {
            if (!_isShuttingDown) LaunchDepartureBolt();
        };

        var easeOut = new CubicEase { EasingMode = EasingMode.EaseOut };
        AuraTransform1.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(AuraTransform1.X, 0, TimeSpan.FromMilliseconds(DepartAnticipationMs)) { EasingFunction = easeOut });
        AuraTransform1.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(AuraTransform1.Y, 0, TimeSpan.FromMilliseconds(DepartAnticipationMs)) { EasingFunction = easeOut });
        AuraTransform2.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(AuraTransform2.X, 0, TimeSpan.FromMilliseconds(DepartAnticipationMs)) { EasingFunction = easeOut });
        AuraTransform2.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(AuraTransform2.Y, 0, TimeSpan.FromMilliseconds(DepartAnticipationMs)) { EasingFunction = easeOut });
        AuraTransform3.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(AuraTransform3.X, 0, TimeSpan.FromMilliseconds(DepartAnticipationMs)) { EasingFunction = easeOut });
        AuraTransform3.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(AuraTransform3.Y, 0, TimeSpan.FromMilliseconds(DepartAnticipationMs)) { EasingFunction = easeOut });
        AuraLayer1.BeginAnimation(OpacityProperty, new DoubleAnimation(AuraLayer1.Opacity, 0.55, TimeSpan.FromMilliseconds(DepartAnticipationMs)));
        AuraLayer2.BeginAnimation(OpacityProperty, new DoubleAnimation(AuraLayer2.Opacity, 0.50, TimeSpan.FromMilliseconds(DepartAnticipationMs)));
        AuraLayer3.BeginAnimation(OpacityProperty, new DoubleAnimation(AuraLayer3.Opacity, 0.45, TimeSpan.FromMilliseconds(DepartAnticipationMs)));

        CharacterTranslate.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(CharacterTranslate.X, dir.X * 6, TimeSpan.FromMilliseconds(DepartAnticipationMs)) { EasingFunction = easeOut });
        CharacterTranslate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(CharacterTranslate.Y, dir.Y * 6, TimeSpan.FromMilliseconds(DepartAnticipationMs)) { EasingFunction = easeOut });
        BeginAnimation(OpacityProperty, anticipation);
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

        // Направление ухода — для ауры-призрака: слои остаются позади, против хода.
        double dx = edgePoint.X - cx;
        double dy = edgePoint.Y - cy;
        double len = Math.Sqrt((dx * dx) + (dy * dy));
        Point dir = len > 0 ? new Point(dx / len, dy / len) : new Point(1, 0);
        Point perp = new(-dir.Y, dir.X);

        AuraTransform1.BeginAnimation(TranslateTransform.XProperty, null);
        AuraTransform1.BeginAnimation(TranslateTransform.YProperty, null);
        AuraTransform2.BeginAnimation(TranslateTransform.XProperty, null);
        AuraTransform2.BeginAnimation(TranslateTransform.YProperty, null);
        AuraTransform3.BeginAnimation(TranslateTransform.XProperty, null);
        AuraTransform3.BeginAnimation(TranslateTransform.YProperty, null);
        AuraLayer1.BeginAnimation(OpacityProperty, null);
        AuraLayer2.BeginAnimation(OpacityProperty, null);
        AuraLayer3.BeginAnimation(OpacityProperty, null);
        CharacterTranslate.BeginAnimation(TranslateTransform.XProperty, null);
        CharacterTranslate.BeginAnimation(TranslateTransform.YProperty, null);
        CharacterTranslate.X = 0;
        CharacterTranslate.Y = 0;

        AuraLayer1.Fill = CapriPalette.Ultraviolet;
        AuraLayer2.Fill = CapriPalette.ElectricBlue;
        AuraLayer3.Fill = CapriPalette.HazardRed;
        AuraLayer1.Opacity = 0.85;
        AuraLayer2.Opacity = 0.70;
        AuraLayer3.Opacity = 0.60;
        AuraTransform1.X = ((-dir.X * 22) + (perp.X * 4)) * scale;
        AuraTransform1.Y = ((-dir.Y * 22) + (perp.Y * 4)) * scale;
        AuraTransform2.X = ((-dir.X * 16) - (perp.X * 6)) * scale;
        AuraTransform2.Y = ((-dir.Y * 16) - (perp.Y * 6)) * scale;
        AuraTransform3.X = (-dir.X * 26) * scale;
        AuraTransform3.Y = (-dir.Y * 26) * scale;

        _coordinator.Sound.Play(SoundEffect.DepartLightning);
        _coordinator.ScreenGlitch.TriggerBurst(ScreenGlitchLevel.Strong, 260, new Point(cx, cy), 280 * scale);
        LightningOverlayWindow.StrikeCinematic(
            LightningKind.Depart,
            new Point(cx, cy), edgePoint, preStrikeMs: 0, strikeMs: 260,
            shockwaveRadius: 110 * scale, shockwaveOrigin: new Point(cx, cy), targetBounds: monitor.WorkAreaDip);

        // Тело уходит сквозь шов: масштаб держится больше половины пути и
        // схлопывается только у самой точки края, прозрачность срезается
        // жёстко в последние миллисекунды, а не тает по дороге.
        var launchEase = new ExponentialEase { EasingMode = EasingMode.EaseIn };
        var leftAnim = new DoubleAnimation(Left, edgeLeft, TimeSpan.FromMilliseconds(DepartSlipMs)) { EasingFunction = launchEase };
        var topAnim = new DoubleAnimation(Top, edgeTop, TimeSpan.FromMilliseconds(DepartSlipMs)) { EasingFunction = launchEase };

        DoubleAnimationUsingKeyFrames MakeSlipScale()
        {
            var anim = new DoubleAnimationUsingKeyFrames();
            anim.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            anim.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(DepartSlipMs * 0.55))));
            anim.KeyFrames.Add(new LinearDoubleKeyFrame(0.22, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(DepartSlipMs))));
            return anim;
        }

        var fadeAnim = new DoubleAnimationUsingKeyFrames();
        fadeAnim.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        fadeAnim.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(DepartSlipMs - 60))));
        fadeAnim.KeyFrames.Add(new LinearDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(DepartSlipMs))));

        var scaleXAnim = MakeSlipScale();
        var scaleYAnim = MakeSlipScale();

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
        bool perched = TryPreparePerch(out double perchLeft, out double perchTop);
        double targetLeft, targetTop;
        if (perched)
        {
            targetLeft = perchLeft;
            targetTop = perchTop;
        }
        else
        {
            targetLeft = (work.Left + 40) + (_rand.NextDouble() * Math.Max(0, work.Right - (width + AuraPadding * 2.0) - 40 - (work.Left + 40)));
            targetTop = (work.Top + 40) + (_rand.NextDouble() * Math.Max(0, work.Bottom - (height + AuraPadding * 2.0) - 40 - (work.Top + 40)));
        }
        Point targetCenter = new(targetLeft + AuraPadding + (width / 2.0), targetTop + AuraPadding + (height / 2.0));

        Point startPoint = FindNearestEdge(targetCenter.X, targetCenter.Y, work);
        double startLeft = startPoint.X - AuraPadding - (width / 2.0);
        double startTop = startPoint.Y - AuraPadding - (height / 2.0);
        Left = startLeft; Top = startTop; Opacity = 0; Visibility = Visibility.Visible;

        if (!perched) ChangeToRandomSprite();
        ResetCharacterTransforms();
        SplitAura(spreadMultiplier: 3.0, opacity: 0.75);
        _coordinator.Sound.Play(SoundEffect.GlitchBurst);

        // Шов вскрывается на краю экрана, лидер тянется к точке, а в момент
        // удара Капри просто уже там: тело цело, глитчится только мир вокруг.
        LightningOverlayWindow.StrikeCinematic(
            LightningKind.Arrive,
            startPoint, targetCenter, preStrikeMs: ArriveSeamMs, strikeMs: 320,
            shockwaveRadius: 130 * scale, shockwaveOrigin: targetCenter,
            onStrikeStart: () =>
            {
                if (_isShuttingDown) return;
                _coordinator.Sound.Play(SoundEffect.ArriveLightning);
                _coordinator.ScreenGlitch.TriggerBurst(ScreenGlitchLevel.Horrible, 220, targetCenter, 320 * scale);

                Left = targetLeft;
                Top = targetTop;

                // Ауру прячем на время среза-раскрытия: иначе под обрезанным
                // спрайтом видны плоские цветные плиты слоёв.
                AuraLayer1.Opacity = 0;
                AuraLayer2.Opacity = 0;
                AuraLayer3.Opacity = 0;

                double imgW = CharacterImage.Width > 0 ? CharacterImage.Width : BaseSize;
                double imgH = CharacterImage.Height > 0 ? CharacterImage.Height : BaseSize;
                var clip = new RectangleGeometry(new Rect(0, 0, imgW, 0));
                CharacterImage.Clip = clip;

                var reveal = new RectAnimation(
                    new Rect(0, 0, imgW, 0),
                    new Rect(0, 0, imgW, imgH),
                    TimeSpan.FromMilliseconds(ArriveMaterializeMs));
                reveal.Completed += (_, _) =>
                {
                    CharacterImage.Clip = null;
                    if (!_isShuttingDown) StabilizeArrival(targetLeft, targetTop, scale);
                };
                clip.BeginAnimation(RectangleGeometry.RectProperty, reveal);

                var flicker = CreateDiscreteKeyFrames((0, 0.0), (35, 1.0), (75, 0.45), (115, 1.0), (ArriveMaterializeMs, 1.0));
                BeginAnimation(OpacityProperty, flicker);
            },
            targetBounds: work);
    }

    private void StabilizeArrival(double targetLeft, double targetTop, double scale)
    {
        Left = targetLeft;
        Top = targetTop;
        BeginAnimation(LeftProperty, null);
        BeginAnimation(TopProperty, null);

        ResetCharacterTransforms();

        // Тело не дёргается: только разнесённая аура снапится обратно
        // в покоистые смещения, мир вокруг перестаёт глитчиться.
        var easeOut = new CubicEase { EasingMode = EasingMode.EaseOut };
        var settleDuration = TimeSpan.FromMilliseconds(ArriveSettleMs);

        AuraTransform1.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(AuraTransform1.X, -8 * scale, settleDuration) { EasingFunction = easeOut });
        AuraTransform1.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(AuraTransform1.Y, 2 * scale, settleDuration) { EasingFunction = easeOut });
        AuraTransform2.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(AuraTransform2.X, 8 * scale, settleDuration) { EasingFunction = easeOut });
        AuraTransform2.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(AuraTransform2.Y, -2 * scale, settleDuration) { EasingFunction = easeOut });
        AuraTransform3.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(AuraTransform3.X, -2 * scale, settleDuration) { EasingFunction = easeOut });
        AuraTransform3.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(AuraTransform3.Y, -8 * scale, settleDuration) { EasingFunction = easeOut });

        var settle = new DoubleAnimation(AuraLayer1.Opacity, 0.35, settleDuration);
        settle.Completed += (_, _) =>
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

        AuraLayer1.BeginAnimation(OpacityProperty, settle);
        AuraLayer2.BeginAnimation(OpacityProperty, new DoubleAnimation(AuraLayer2.Opacity, 0.35, settleDuration));
        AuraLayer3.BeginAnimation(OpacityProperty, new DoubleAnimation(AuraLayer3.Opacity, 0.30, settleDuration));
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
        if (!forShutdown && TryPreparePerch(out double perchLeft, out double perchTop))
        {
            Left = perchLeft;
            Top = perchTop;
        }
        else if (forShutdown)
        {
            DetachPerch();
        }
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
            bool perched = TryPreparePerch(out double perchLeft, out double perchTop);
            Point targetPos = perched
                ? new Point(perchLeft, perchTop)
                : DragThrowPhysics.PickSafeRespawnPosition(work, totalWidth, totalHeight, startCenter, _rand);
            Point targetCenter = new(targetPos.X + AuraPadding + (width / 2.0), targetPos.Y + AuraPadding + (height / 2.0));

            Left = targetPos.X; Top = targetPos.Y;
            if (!perched) ChangeToRandomSprite();
            ResetCharacterTransforms();
            SplitAura(spreadMultiplier: 2.4, opacity: 0.7);

            _coordinator.Sound.Play(SoundEffect.ArriveLightning);
            _coordinator.ScreenGlitch.TriggerBurst(ScreenGlitchLevel.Medium, 180, targetCenter, 240 * scale);
            LightningOverlayWindow.StrikeCinematic(
                LightningKind.Teleport,
                startCenter, targetCenter, preStrikeMs: 0, strikeMs: 260,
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
        if (_isDeparted || _isAnimating) return;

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

    // Посадка на верх активного окна при появлении Капри: окно не полноэкранное,
    // его верх не у края рабочей области (спрайт с паддингом помещается сверху),
    // поза из сидячих/лежачих спрайтов выбирается случайно среди влезающих по ширине.
    private bool TryPreparePerch(out double windowLeft, out double windowTop)
    {
        windowLeft = 0;
        windowTop = 0;
        DetachPerch();
        if (_isShuttingDown || _characterBitmaps.Count == 0
            || _isLowResourceMode || _isEffectsSuppressed
            || WindowAnimationHelper.AreEffectsSuppressed)
        {
            return false;
        }
        if (!ForegroundWindowDetector.TryGetForegroundWindowRect(out var foreground)
            || ForegroundWindowDetector.IsCoveringMonitor(foreground))
        {
            return false;
        }

        var monitor = _coordinator.GetSelectedMonitor();
        double scaleX = 1.0, scaleY = 1.0;
        if (monitor.BoundsPx is { Width: > 0, Height: > 0 } boundsPx)
        {
            // Окно с другого монитора: его DIP шкала не совпадает с выбранным монитором.
            if (foreground.MonitorLeft != boundsPx.X || foreground.MonitorTop != boundsPx.Y
                || foreground.MonitorRight != boundsPx.X + boundsPx.Width
                || foreground.MonitorBottom != boundsPx.Y + boundsPx.Height)
            {
                return false;
            }
            scaleX = monitor.BoundsDip.Width / boundsPx.Width;
            scaleY = monitor.BoundsDip.Height / boundsPx.Height;
            if (scaleX <= 0 || scaleY <= 0) { scaleX = 1.0; scaleY = 1.0; }
        }

        var windowDip = new Rect(
            foreground.Left * scaleX, foreground.Top * scaleY,
            (foreground.Right - foreground.Left) * scaleX,
            (foreground.Bottom - foreground.Top) * scaleY);
        double spriteSize = CharacterImage.Width > 0 ? CharacterImage.Width : BaseSize;

        int start = _rand.Next(CapriPerchCalculator.Poses.Count);
        for (int i = 0; i < CapriPerchCalculator.Poses.Count; i++)
        {
            var pose = CapriPerchCalculator.Poses[(start + i) % CapriPerchCalculator.Poses.Count];
            double fraction = _rand.NextDouble();
            if (!CapriPerchCalculator.TryCalculate(windowDip, monitor.WorkAreaDip, spriteSize, AuraPadding, pose, fraction, out var spriteRect))
            {
                continue;
            }
            if (!SetCurrentSprite(pose.SpriteIndex)) continue;

            _perchHwnd = foreground.Handle;
            _perchPid = foreground.ProcessId;
            _perchPose = pose;
            _perchPlacementFraction = fraction;
            _perchScaleX = scaleX;
            _perchScaleY = scaleY;
            _perchMonitorRect = foreground;
            _perchLastRect = new WindowPhysicalRect(foreground.Left, foreground.Top, foreground.Right, foreground.Bottom, foreground.ProcessId);
            windowLeft = spriteRect.Left - AuraPadding;
            windowTop = spriteRect.Top - AuraPadding;
            _perchTimer.Start();
            return true;
        }
        return false;
    }

    private enum PerchSlipReason { Silent, Edge, Dragged }

    private void DetachPerch()
    {
        _perchTimer.Stop();
        _perchHwnd = IntPtr.Zero;
        _perchPid = 0;
        _perchPose = null;
        ClearPendingPerchReturn();
    }

    private void ClearPendingPerchReturn()
    {
        _returnPerchTimer.Stop();
        _returnHwnd = IntPtr.Zero;
        _returnPid = 0;
        _returnPose = null;
    }

    // Срыв с насеста: слежение стоп, но окно запоминается pending-возвратом —
    // через интервал Капри попробует перелететь обратно (если окно живо и гребень снова влезает).
    private void SlipPerch(PerchSlipReason reason)
    {
        if (_perchHwnd == IntPtr.Zero || _perchPose == null) return;
        _returnHwnd = _perchHwnd;
        _returnPid = _perchPid;
        _returnPose = _perchPose;
        _returnPlacementFraction = _perchPlacementFraction;
        _returnScaleX = _perchScaleX;
        _returnScaleY = _perchScaleY;
        _returnMonitorRect = _perchMonitorRect;
        _perchTimer.Stop();
        _perchHwnd = IntPtr.Zero;
        _perchPid = 0;
        _perchPose = null;
        _returnPerchTimer.Start();

        if (reason == PerchSlipReason.Edge)
        {
            _coordinator.Bubble.Show(CapriPhrases.PerchEdgeSlip, "[CAPRI//PERCH]", "OFF_TOP", 3, SpeechBubblePriority.Ambient);
        }
        else if (reason == PerchSlipReason.Dragged)
        {
            _coordinator.Bubble.Show(CapriPhrases.PerchDraggedOff, "[CAPRI//PERCH]", "PULLED", 3, SpeechBubblePriority.Ambient);
        }
    }

    // Кадровое слежение (16 мс): лёгкий rect окна; пока окно неподвижно — ранний выход
    // без мониторных запросов, окно двинулось — полная валидация и снап вплотную за гребнем.
    private void PerchTimer_Tick(object? sender, EventArgs e)
    {
        if (_perchHwnd == IntPtr.Zero) { _perchTimer.Stop(); return; }
        if (_isAnimating || _isDeparted || _isDragging || _isGliding || _isShuttingDown) return;
        if (_isLowResourceMode || _isEffectsSuppressed || WindowAnimationHelper.AreEffectsSuppressed
            || _perchPose == null)
        {
            SlipPerch(PerchSlipReason.Silent);
            return;
        }
        if (!ForegroundWindowDetector.TryGetWindowPhysicalRect(_perchHwnd, out var basic))
        {
            if (ForegroundWindowDetector.IsWindowAlive(_perchHwnd, _perchPid))
            {
                SlipPerch(PerchSlipReason.Silent); // свёрнуто в иконку — вернётся при восстановлении
            }
            else
            {
                DetachPerch();
            }
            return;
        }
        if (basic.ProcessId != _perchPid) { DetachPerch(); return; }
        if (basic == _perchLastRect) return;
        _perchLastRect = basic;

        if (!ForegroundWindowDetector.TryGetWindowRect(_perchHwnd, out var rect)
            || rect.ProcessId != _perchPid
            || rect.MonitorLeft != _perchMonitorRect.MonitorLeft || rect.MonitorTop != _perchMonitorRect.MonitorTop
            || rect.MonitorRight != _perchMonitorRect.MonitorRight || rect.MonitorBottom != _perchMonitorRect.MonitorBottom)
        {
            DetachPerch();
            return;
        }
        if (ForegroundWindowDetector.IsCoveringMonitor(rect))
        {
            SlipPerch(PerchSlipReason.Silent);
            return;
        }

        var windowDip = new Rect(
            rect.Left * _perchScaleX, rect.Top * _perchScaleY,
            (rect.Right - rect.Left) * _perchScaleX,
            (rect.Bottom - rect.Top) * _perchScaleY);
        double spriteSize = CharacterImage.Width > 0 ? CharacterImage.Width : BaseSize;
        if (!CapriPerchCalculator.TryCalculate(windowDip, _coordinator.GetSelectedMonitor().WorkAreaDip,
                spriteSize, AuraPadding, _perchPose, _perchPlacementFraction, out var spriteRect))
        {
            SlipPerch(PerchSlipReason.Edge); // окно прижалось верхом к краю — слетела
            return;
        }

        double newLeft = spriteRect.Left - AuraPadding;
        double newTop = spriteRect.Top - AuraPadding;
        if (Math.Abs(newLeft - Left) > 0.5 || Math.Abs(newTop - Top) > 0.5)
        {
            Left = newLeft;
            Top = newTop;
        }
    }

    // Попытка возврата на окно каждые 4 с: окно живо на том же мониторе и гребень
    // снова влезает — перелёт к нему (450 мс) и возобновление кадрового слежения.
    private void ReturnPerchTimer_Tick(object? sender, EventArgs e)
    {
        if (_returnHwnd == IntPtr.Zero) { _returnPerchTimer.Stop(); return; }
        if (_isAnimating || _isDeparted || _isDragging || _isGliding || _isShuttingDown) return;
        if (_isLowResourceMode || _isEffectsSuppressed || WindowAnimationHelper.AreEffectsSuppressed) return;
        if (_returnPose == null) { ClearPendingPerchReturn(); return; }

        if (!ForegroundWindowDetector.TryGetWindowRect(_returnHwnd, out var rect))
        {
            if (!ForegroundWindowDetector.IsWindowAlive(_returnHwnd, _returnPid))
            {
                ClearPendingPerchReturn();
            }
            return;
        }
        if (rect.ProcessId != _returnPid
            || rect.MonitorLeft != _returnMonitorRect.MonitorLeft || rect.MonitorTop != _returnMonitorRect.MonitorTop
            || rect.MonitorRight != _returnMonitorRect.MonitorRight || rect.MonitorBottom != _returnMonitorRect.MonitorBottom)
        {
            ClearPendingPerchReturn();
            return;
        }
        if (ForegroundWindowDetector.IsCoveringMonitor(rect)) return;

        var windowDip = new Rect(
            rect.Left * _returnScaleX, rect.Top * _returnScaleY,
            (rect.Right - rect.Left) * _returnScaleX,
            (rect.Bottom - rect.Top) * _returnScaleY);
        double spriteSize = CharacterImage.Width > 0 ? CharacterImage.Width : BaseSize;
        if (!CapriPerchCalculator.TryCalculate(windowDip, _coordinator.GetSelectedMonitor().WorkAreaDip,
                spriteSize, AuraPadding, _returnPose, _returnPlacementFraction, out var spriteRect))
        {
            return;
        }

        var pose = _returnPose;
        var hwnd = _returnHwnd;
        uint pid = _returnPid;
        double fraction = _returnPlacementFraction;
        double scaleX = _returnScaleX, scaleY = _returnScaleY;
        double newLeft = spriteRect.Left - AuraPadding;
        double newTop = spriteRect.Top - AuraPadding;
        ClearPendingPerchReturn();

        SetCurrentSprite(pose.SpriteIndex);
        _perchHwnd = hwnd;
        _perchPid = pid;
        _perchPose = pose;
        _perchPlacementFraction = fraction;
        _perchScaleX = scaleX;
        _perchScaleY = scaleY;
        _perchMonitorRect = rect;
        _perchLastRect = new WindowPhysicalRect(rect.Left, rect.Top, rect.Right, rect.Bottom, rect.ProcessId);

        _coordinator.Bubble.Show(CapriPhrases.PerchReturn, "[CAPRI//PERCH]", "BACK_ON_TOP", 3, SpeechBubblePriority.Ambient);

        _isAnimating = true;
        var duration = TimeSpan.FromMilliseconds(450);
        var ease = new CubicEase { EasingMode = EasingMode.EaseInOut };
        var topAnim = new DoubleAnimation(Top, newTop, duration) { EasingFunction = ease };
        topAnim.Completed += (_, _) =>
        {
            if (_isShuttingDown || _isDeparted) return;
            BeginAnimation(LeftProperty, null);
            BeginAnimation(TopProperty, null);
            Left = newLeft;
            Top = newTop;
            _isAnimating = false;
            _perchTimer.Start();
        };
        BeginAnimation(LeftProperty, new DoubleAnimation(Left, newLeft, duration) { EasingFunction = ease });
        BeginAnimation(TopProperty, topAnim);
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

        SyncIdleMotionState(shouldRun);
    }

    // Дыхание и покачивание живут на внутренних слоях и повторяют гейт глитч-таймера:
    // в покое Капри тихо дышит и пассивно покачивается, при подавлении/уходе — замерла.
    private void SyncIdleMotionState(bool shouldRun)
    {
        if (shouldRun && !_idleMotionActive)
        {
            _idleMotionActive = true;
            var sine = new SineEase { EasingMode = EasingMode.EaseInOut };
            BreathScale.BeginAnimation(ScaleTransform.ScaleYProperty,
                new DoubleAnimation(1.0, 1.015, TimeSpan.FromMilliseconds(1800))
                {
                    AutoReverse = true,
                    RepeatBehavior = RepeatBehavior.Forever,
                    EasingFunction = sine,
                });
            BreathScale.BeginAnimation(ScaleTransform.ScaleXProperty,
                new DoubleAnimation(1.0, 0.995, TimeSpan.FromMilliseconds(1800))
                {
                    AutoReverse = true,
                    RepeatBehavior = RepeatBehavior.Forever,
                    EasingFunction = sine,
                });
            StartSwayAnimations();
        }
        else if (!shouldRun && _idleMotionActive)
        {
            _idleMotionActive = false;
            BreathScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            BreathScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            BreathScale.ScaleY = 1.0;
            BreathScale.ScaleX = 1.0;
            SwayRotate.BeginAnimation(RotateTransform.AngleProperty, null);
            SwayTranslate.BeginAnimation(TranslateTransform.XProperty, null);
            SwayTranslate.BeginAnimation(TranslateTransform.YProperty, null);
            SwayRotate.Angle = 0;
            SwayTranslate.X = 0;
            SwayTranslate.Y = 0;
        }
    }

    // Пассивное покачивание спрайта относительно ауры-фона: слабый наклон и дрейф
    // в разные стороны на разных периодах дают параллакс — передний план «плывёт»
    // поверх силуэтов, кадр читается объёмным. Амплитуды дрейфа — в масштабе спрайта.
    private void StartSwayAnimations()
    {
        double scale = CharacterImage.Width > 0 ? (CharacterImage.Width / BaseSize) : 1.0;
        SwayRotate.BeginAnimation(RotateTransform.AngleProperty, CreateSineAnimation(1.1, 6800));
        SwayTranslate.BeginAnimation(TranslateTransform.XProperty, CreateSineAnimation(2.6 * scale, 5400));
        SwayTranslate.BeginAnimation(TranslateTransform.YProperty, CreateSineAnimation(1.7 * scale, 4300));
    }

    // Синус с нуля: старт без скачка из покоя, RepeatBehavior крутит цикл дальше.
    private static DoubleAnimationUsingKeyFrames CreateSineAnimation(double amplitude, int periodMs)
    {
        var anim = new DoubleAnimationUsingKeyFrames { RepeatBehavior = RepeatBehavior.Forever };
        const int segments = 32;
        for (int i = 0; i <= segments; i++)
        {
            double value = amplitude * Math.Sin(2.0 * Math.PI * i / segments);
            anim.KeyFrames.Add(new LinearDoubleKeyFrame(value,
                KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(periodMs * i / (double)segments))));
        }
        return anim;
    }

    // Ховер-«пок» Капри: быстрый сквош с возвратом на отдельном HoverScale.
    private void PlayHoverSquash()
    {
        if (_isAnimating || _isDeparted || _isDragging || _isShuttingDown
            || _isLowResourceMode || _isEffectsSuppressed
            || WindowAnimationHelper.AreEffectsSuppressed)
        {
            return;
        }

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        HoverScale.BeginAnimation(ScaleTransform.ScaleXProperty,
            new DoubleAnimation(1.05, TimeSpan.FromMilliseconds(130))
            {
                AutoReverse = true,
                EasingFunction = ease,
            });
        HoverScale.BeginAnimation(ScaleTransform.ScaleYProperty,
            new DoubleAnimation(0.94, TimeSpan.FromMilliseconds(130))
            {
                AutoReverse = true,
                EasingFunction = ease,
            });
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
