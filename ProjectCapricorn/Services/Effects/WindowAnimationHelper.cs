using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using ProjectCapricorn.Constants;

namespace ProjectCapricorn.Services;

public static class WindowAnimationHelper
{
    private const double SeamOpenMs = 200.0;
    private const double SeamCloseMs = 160.0;
    private const double CompactSeamMs = 120.0;
    private const double IslandBootMs = 240.0;
    private const double IslandShutdownMs = 180.0;
    private const double ModeTickMs = 70.0;

    public static bool IsLowResourceMode { get; set; }
    public static bool IsFullscreenSuppressed { get; set; }
    public static bool IsFocusModeSuppressed { get; set; }

    private static bool IsReducedMotion => !SystemParameters.ClientAreaAnimation;
    public static bool AreEffectsSuppressed =>
        IsLowResourceMode || IsFullscreenSuppressed || IsFocusModeSuppressed || IsReducedMotion;

    private static SolidColorBrush[] GlitchBrushes => CapriPalette.GlitchColors;

    private static readonly ConditionalWeakTable<DependencyObject, AmbientGlitchState> AmbientStates = new();
    private static readonly ConditionalWeakTable<DependencyObject, SeamOverlayAdorner> SeamOverlays = new();

    // Направление шва и оверлей не живут в XAML: их накладываем поверх любого
    // корневого контента, включая StackPanel у справки, не меняя его layout.
    private static double SeamDirection(Window window)
    {
        double cx = window.Left + window.ActualWidth * 0.5;
        if (double.IsNaN(cx) || window.ActualWidth <= 0) return -1.0;
        Rect work = SystemParameters.WorkArea;
        return cx < (work.Left + work.Right) * 0.5 ? -1.0 : 1.0;
    }

    private static DoubleAnimationUsingKeyFrames Frames(double durationMs, params (double At, double Value)[] frames)
    {
        var animation = new DoubleAnimationUsingKeyFrames();
        foreach (var (at, value) in frames)
        {
            animation.KeyFrames.Add(new DiscreteDoubleKeyFrame(
                value, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * at))));
        }
        return animation;
    }

    private static void ClearMotion(Window window, TranslateTransform translate, ScaleTransform scale)
    {
        window.BeginAnimation(UIElement.OpacityProperty, null);
        translate.BeginAnimation(TranslateTransform.XProperty, null);
        translate.BeginAnimation(TranslateTransform.YProperty, null);
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
    }

    private static void ResetMotion(Window window, TranslateTransform translate, ScaleTransform scale)
    {
        window.Opacity = 1.0;
        translate.X = 0.0;
        translate.Y = 0.0;
        scale.ScaleX = 1.0;
        scale.ScaleY = 1.0;
    }

    private static FrameworkElement WindowRoot(Window window) => window.Content as FrameworkElement ?? window;

    private static SeamOverlayAdorner? EnsureSeamOverlay(
        DependencyObject key, UIElement adorned, double width, double height, int stripCount)
    {
        var layer = AdornerLayer.GetAdornerLayer(adorned);
        if (layer is null) return null;

        RemoveSeamOverlay(key, adorned);
        var adorner = new SeamOverlayAdorner(adorned, Math.Max(1.0, width), Math.Max(1.0, height), stripCount);
        layer.Add(adorner);
        SeamOverlays.Add(key, adorner);
        return adorner;
    }

    private static void RemoveSeamOverlay(DependencyObject key, UIElement adorned)
    {
        if (!SeamOverlays.TryGetValue(key, out var adorner)) return;
        AdornerLayer.GetAdornerLayer(adorned)?.Remove(adorner);
        SeamOverlays.Remove(key);
    }

    public static void AttachGlitchAnimations(
        Window window,
        TranslateTransform translate,
        ScaleTransform scale,
        ISoundPlayer? sound = null,
        Func<bool>? canCloseImmediately = null,
        bool compact = false)
    {
        bool isClosing = false;
        bool closed = false;
        window.Closed += (_, _) => closed = true;

        window.Loaded += (_, _) => PlaySeamOpen(window, translate, scale, sound, compact);
        window.Closing += (_, e) =>
        {
            bool isAppShuttingDown = Application.Current?.Dispatcher.HasShutdownStarted == true;
            if (e.Cancel || isClosing || isAppShuttingDown || canCloseImmediately?.Invoke() == true) return;
            // При подавленных эффектах PlaySeamClose вызывает callback прямо внутри Closing.
            if (AreEffectsSuppressed)
            {
                sound?.Play(SoundEffect.UiClose);
                return;
            }

            e.Cancel = true;
            isClosing = true;
            PlaySeamClose(window, translate, scale, sound, () =>
            {
                if (!closed) window.Close();
            }, compact);
        };
    }

    public static void PlaySeamOpen(
        Window window,
        TranslateTransform translate,
        ScaleTransform scale,
        ISoundPlayer? sound = null,
        bool compact = false)
    {
        sound?.Play(SoundEffect.UiOpen);
        ClearMotion(window, translate, scale);
        window.Opacity = 1.0;
        if (AreEffectsSuppressed)
        {
            ResetMotion(window, translate, scale);
            return;
        }

        double ms = compact ? CompactSeamMs : SeamOpenMs;
        double dir = SeamDirection(window);
        FrameworkElement root = WindowRoot(window);
        double width = root.ActualWidth > 0 ? root.ActualWidth : window.ActualWidth;
        double height = root.ActualHeight > 0 ? root.ActualHeight : window.ActualHeight;
        var overlay = EnsureSeamOverlay(window, root, width, height, 3);

        window.BeginAnimation(UIElement.OpacityProperty, Frames(ms,
            (0.00, 0.0), (0.20, 0.9), (0.35, 0.15), (0.55, 0.85), (0.75, 0.4), (1.00, 1.0)));

        scale.BeginAnimation(ScaleTransform.ScaleYProperty, Frames(ms,
            (0.00, 0.06), (0.35, 0.85), (0.55, 1.08), (0.75, 0.98), (1.00, 1.0)));
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, Frames(ms,
            (0.00, 1.04), (0.55, 0.98), (1.00, 1.0)));

        translate.BeginAnimation(TranslateTransform.XProperty, Frames(ms,
            (0.00, dir * 8.0), (0.20, -dir * 4.0), (0.55, dir * 3.0), (0.80, -dir), (1.00, 0.0)));
        translate.BeginAnimation(TranslateTransform.YProperty, Frames(ms, (0.00, 0.0), (1.00, 0.0)));

        if (overlay is not null) AnimateSeamStrips(overlay, width, height, ms, opening: true);
    }

    public static void PlaySeamClose(
        Window window,
        TranslateTransform translate,
        ScaleTransform scale,
        ISoundPlayer? sound,
        Action onComplete,
        bool compact = false)
    {
        sound?.Play(SoundEffect.UiClose);
        ClearMotion(window, translate, scale);
        if (AreEffectsSuppressed)
        {
            window.Opacity = 0.0;
            onComplete();
            return;
        }

        double ms = compact ? CompactSeamMs : SeamCloseMs;
        double dir = SeamDirection(window);
        FrameworkElement root = WindowRoot(window);
        double width = root.ActualWidth > 0 ? root.ActualWidth : window.ActualWidth;
        double height = root.ActualHeight > 0 ? root.ActualHeight : window.ActualHeight;
        var overlay = EnsureSeamOverlay(window, root, width, height, 3);

        bool finished = false;
        var opacity = Frames(ms,
            (0.00, 1.0), (0.25, 0.4), (0.50, 0.85), (0.72, 0.3), (0.88, 0.0), (1.00, 0.0));
        opacity.Completed += (_, _) =>
        {
            if (finished) return;
            finished = true;
            RemoveSeamOverlay(window, root);
            onComplete();
        };
        window.BeginAnimation(UIElement.OpacityProperty, opacity);

        scale.BeginAnimation(ScaleTransform.ScaleYProperty, Frames(ms,
            (0.00, 1.0), (0.25, 1.05), (0.50, 0.55), (0.75, 0.14), (0.88, 0.04), (1.00, 0.02)));
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, Frames(ms,
            (0.00, 1.0), (0.50, 1.03), (1.00, 1.0)));

        translate.BeginAnimation(TranslateTransform.XProperty, Frames(ms,
            (0.00, 0.0), (0.25, -dir * 2.0), (0.50, dir * 4.0), (0.75, -dir * 6.0), (1.00, dir * 8.0)));

        if (overlay is not null) AnimateSeamStrips(overlay, width, height, ms, opening: false);
    }

    private static void AnimateSeamStrips(SeamOverlayAdorner overlay, double width, double height, double ms, bool opening)
    {
        var strips = overlay.Strips;
        if (strips.Length < 3) return;

        Place(strips[0], width * 0.08, height * 0.50, width * 0.84, 1.5, CapriPalette.Ultraviolet);
        Place(strips[1], width * 0.14, height * 0.34, width * 0.60, 1.0, CapriPalette.HazardRed);
        Place(strips[2], width * 0.22, height * 0.66, width * 0.52, 1.0, CapriPalette.ElectricBlue);

        if (opening)
        {
            strips[0].BeginAnimation(UIElement.OpacityProperty, Frames(ms,
                (0.00, 0.0), (0.10, 0.9), (0.35, 0.2), (0.60, 0.55), (1.00, 0.0)));
            strips[1].BeginAnimation(UIElement.OpacityProperty, Frames(ms,
                (0.00, 0.0), (0.20, 0.7), (0.48, 0.0), (0.75, 0.35), (1.00, 0.0)));
            strips[2].BeginAnimation(UIElement.OpacityProperty, Frames(ms,
                (0.00, 0.0), (0.25, 0.65), (0.55, 0.0), (0.80, 0.3), (1.00, 0.0)));
        }
        else
        {
            strips[0].BeginAnimation(UIElement.OpacityProperty, Frames(ms,
                (0.00, 0.0), (0.25, 0.85), (0.55, 0.15), (0.88, 0.5), (1.00, 0.0)));
            strips[1].BeginAnimation(UIElement.OpacityProperty, Frames(ms,
                (0.00, 0.0), (0.50, 0.6), (1.00, 0.0)));
            strips[2].BeginAnimation(UIElement.OpacityProperty, Frames(ms,
                (0.00, 0.0), (0.60, 0.5), (1.00, 0.0)));
        }
    }

    private static void Place(Rectangle rect, double left, double top, double width, double height, Brush brush)
    {
        rect.Fill = brush;
        rect.Width = Math.Max(1.0, width);
        rect.Height = Math.Max(1.0, height);
        Canvas.SetLeft(rect, left);
        Canvas.SetTop(rect, top);
    }

    public static void PlayIslandBoot(
        Window window,
        TranslateTransform translate,
        ScaleTransform scale,
        UIElement content,
        UIElement frame,
        ScaleTransform spineScale)
    {
        ClearIslandMotion(content, frame, spineScale);
        ClearMotion(window, translate, scale);
        window.Opacity = 1.0;
        if (AreEffectsSuppressed)
        {
            ResetMotion(window, translate, scale);
            RestoreIslandVisuals(content, frame, spineScale);
            return;
        }

        double dir = SeamDirection(window);
        spineScale.BeginAnimation(ScaleTransform.ScaleYProperty, Frames(IslandBootMs,
            (0.00, 0.0), (0.25, 1.0), (1.00, 1.0)));
        frame.BeginAnimation(UIElement.OpacityProperty, Frames(IslandBootMs,
            (0.00, 0.0), (0.35, 1.0), (1.00, 1.0)));
        content.BeginAnimation(UIElement.OpacityProperty, Frames(IslandBootMs,
            (0.00, 0.0), (0.33, 0.15), (0.60, 0.65), (0.83, 1.0), (1.00, 1.0)));

        scale.BeginAnimation(ScaleTransform.ScaleYProperty, Frames(IslandBootMs,
            (0.00, 0.90), (0.60, 1.02), (1.00, 1.0)));
        translate.BeginAnimation(TranslateTransform.XProperty, Frames(IslandBootMs,
            (0.00, dir * 4.0), (0.60, -dir), (1.00, 0.0)));
    }

    public static void PlayIslandShutdown(
        Window window,
        TranslateTransform translate,
        ScaleTransform scale,
        UIElement content,
        UIElement frame,
        ScaleTransform spineScale,
        Action onComplete)
    {
        ClearIslandMotion(content, frame, spineScale);
        ClearMotion(window, translate, scale);
        if (AreEffectsSuppressed)
        {
            window.Opacity = 0.0;
            RestoreIslandVisuals(content, frame, spineScale);
            onComplete();
            return;
        }

        double dir = SeamDirection(window);
        content.BeginAnimation(UIElement.OpacityProperty, Frames(IslandShutdownMs,
            (0.00, 1.0), (0.33, 0.4), (0.66, 0.0), (1.00, 0.0)));
        spineScale.BeginAnimation(ScaleTransform.ScaleYProperty, Frames(IslandShutdownMs,
            (0.00, 1.0), (0.45, 1.0), (0.78, 0.0), (1.00, 0.0)));
        frame.BeginAnimation(UIElement.OpacityProperty, Frames(IslandShutdownMs,
            (0.00, 1.0), (0.55, 0.5), (0.88, 0.0), (1.00, 0.0)));

        bool finished = false;
        var opacity = Frames(IslandShutdownMs, (0.00, 1.0), (0.70, 0.6), (1.00, 0.0));
        opacity.Completed += (_, _) =>
        {
            if (finished) return;
            finished = true;
            RestoreIslandVisuals(content, frame, spineScale);
            onComplete();
        };
        window.BeginAnimation(UIElement.OpacityProperty, opacity);

        scale.BeginAnimation(ScaleTransform.ScaleYProperty, Frames(IslandShutdownMs,
            (0.00, 1.0), (0.60, 0.96), (1.00, 0.90)));
        translate.BeginAnimation(TranslateTransform.XProperty, Frames(IslandShutdownMs,
            (0.00, 0.0), (0.50, dir * 3.0), (1.00, dir * 6.0)));
    }

    private static void ClearIslandMotion(UIElement content, UIElement frame, ScaleTransform spineScale)
    {
        content.BeginAnimation(UIElement.OpacityProperty, null);
        frame.BeginAnimation(UIElement.OpacityProperty, null);
        spineScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
    }

    private static void RestoreIslandVisuals(UIElement content, UIElement frame, ScaleTransform spineScale)
    {
        content.Opacity = 1.0;
        frame.Opacity = 1.0;
        spineScale.ScaleY = 1.0;
    }

    // Короткая полоска при смене компакт/expanded: тот же «шов», но в миниатюре.
    public static void PlayIslandModeTick(Panel host)
    {
        if (AreEffectsSuppressed || host.ActualWidth <= 0 || host.ActualHeight <= 0) return;
        var adorner = EnsureSeamOverlay(host, host, host.ActualWidth, host.ActualHeight, 2);
        if (adorner is null) return;

        Place(adorner.Strips[0], 0.0, host.ActualHeight * 0.35, host.ActualWidth, 1.0, CapriPalette.Ultraviolet);
        Place(adorner.Strips[1], host.ActualWidth * 0.12, host.ActualHeight * 0.62, host.ActualWidth * 0.7, 1.0,
            CapriPalette.ElectricBlue);

        bool finished = false;
        var fade = new DoubleAnimation(0.0, 0.55, TimeSpan.FromMilliseconds(ModeTickMs * 0.35))
        {
            AutoReverse = true,
            FillBehavior = FillBehavior.Stop
        };
        fade.Completed += (_, _) =>
        {
            if (finished) return;
            finished = true;
            RemoveSeamOverlay(host, host);
        };
        foreach (var strip in adorner.Strips)
        {
            strip.BeginAnimation(UIElement.OpacityProperty, fade);
        }
    }

    public static void TriggerGlitch(Window window)
    {
        if (AmbientStates.TryGetValue(window, out var state)) state.TriggerBurst();
    }

    // Компактный «шов» для смены контента: фейд + микроподъём на 3 px за 140 мс.
    // Контенты вкладок — ScrollViewer/Grid без собственного RenderTransform;
    // если трансформ уже задан не тот, просто не трогаем сдвиг.
    public static void PlayContentEnter(UIElement element)
    {
        if (AreEffectsSuppressed) return;

        var duration = TimeSpan.FromMilliseconds(140);
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var opacity = new DoubleAnimation(0.0, 1.0, duration) { EasingFunction = ease };

        bool finished = false;
        opacity.Completed += (_, _) =>
        {
            if (finished) return;
            finished = true;
            element.BeginAnimation(UIElement.OpacityProperty, null);
            element.Opacity = 1.0;
            if (element.RenderTransform is TranslateTransform translate)
            {
                translate.BeginAnimation(TranslateTransform.YProperty, null);
                translate.Y = 0.0;
            }
        };
        element.BeginAnimation(UIElement.OpacityProperty, opacity);

        if (element.RenderTransform is null)
        {
            element.RenderTransform = new TranslateTransform();
        }

        if (element.RenderTransform is TranslateTransform shift)
        {
            shift.BeginAnimation(TranslateTransform.YProperty,
                new DoubleAnimation(3.0, 0.0, duration) { EasingFunction = ease });
        }
    }

    public static void AttachAmbientGlitch(
        Window window,
        TranslateTransform glitchShift,
        Panel hostPanel,
        double maxShiftX = 3.0)
    {
        var canvas = new Canvas
        {
            IsHitTestVisible = false,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            ClipToBounds = true
        };
        Panel.SetZIndex(canvas, 999);
        if (hostPanel is Grid grid)
        {
            Grid.SetRowSpan(canvas, Math.Max(1, grid.RowDefinitions.Count));
            Grid.SetColumnSpan(canvas, Math.Max(1, grid.ColumnDefinitions.Count));
        }
        hostPanel.Children.Add(canvas);

        var state = new AmbientGlitchState(window, glitchShift, hostPanel, canvas, new Random(), maxShiftX);
        AmbientStates.Add(window, state);

        window.IsVisibleChanged += (_, _) =>
        {
            if (window.IsVisible) state.ScheduleNextPause();
            else state.StopBurst();
        };
        window.Closed += (_, _) =>
        {
            state.StopTimers();
            hostPanel.Children.Remove(canvas);
            AmbientStates.Remove(window);
        };
        if (window.IsVisible) state.ScheduleNextPause();
    }

    private sealed class AmbientGlitchState
    {
        private readonly Window _window;
        private readonly TranslateTransform _shift;
        private readonly Panel _host;
        private readonly Canvas _canvas;
        private readonly Random _rand;
        private readonly double _maxShiftX;
        private readonly DispatcherTimer _pauseTimer = new();
        private readonly DispatcherTimer _burstTimer = new();
        private readonly Rectangle[] _rects = new Rectangle[4];
        private int _framesLeft;

        public AmbientGlitchState(Window window, TranslateTransform shift, Panel host, Canvas canvas, Random rand, double maxShiftX)
        {
            _window = window;
            _shift = shift;
            _host = host;
            _canvas = canvas;
            _rand = rand;
            _maxShiftX = maxShiftX;

            _pauseTimer.Tick += (_, _) =>
            {
                _pauseTimer.Stop();
                if (AreEffectsSuppressed || !_window.IsVisible || _window.WindowState == WindowState.Minimized)
                {
                    ScheduleNextPause();
                    return;
                }
                TriggerBurst();
            };

            _burstTimer.Tick += (_, _) =>
            {
                if (AreEffectsSuppressed || !_window.IsVisible || _window.WindowState == WindowState.Minimized || _framesLeft-- <= 0)
                {
                    StopBurst();
                    ScheduleNextPause();
                    return;
                }
                RenderFrame(_host.ActualWidth, _host.ActualHeight, _framesLeft == 1);
                _burstTimer.Interval = TimeSpan.FromMilliseconds(_rand.Next(45, 71));
            };

            for (int i = 0; i < _rects.Length; i++)
            {
                var rect = new Rectangle { Visibility = Visibility.Collapsed };
                _rects[i] = rect;
                _canvas.Children.Add(rect);
            }
        }

        public void ScheduleNextPause()
        {
            _pauseTimer.Stop();
            _pauseTimer.Interval = TimeSpan.FromMilliseconds(_rand.Next(4500, 9501));
            if (_window.IsVisible) _pauseTimer.Start();
        }

        public void TriggerBurst()
        {
            if (AreEffectsSuppressed || !_window.IsVisible) return;
            _framesLeft = _rand.Next(2, 5);
            _burstTimer.Interval = TimeSpan.FromMilliseconds(_rand.Next(45, 71));
            _burstTimer.Start();
        }

        public void StopBurst()
        {
            _burstTimer.Stop();
            foreach (var rect in _rects) rect.Visibility = Visibility.Collapsed;
            _shift.BeginAnimation(TranslateTransform.XProperty, null);
            _shift.X = 0.0;
        }

        public void StopTimers()
        {
            _pauseTimer.Stop();
            _burstTimer.Stop();
        }

        private void RenderFrame(double w, double h, bool applyShift)
        {
            foreach (var rect in _rects) rect.Visibility = Visibility.Collapsed;
            if (w <= 4 || h <= 4) return;

            _shift.BeginAnimation(TranslateTransform.XProperty, null);
            _shift.X = applyShift && _maxShiftX > 0
                ? (_rand.Next(0, 2) == 0 ? -1 : 1) * (1.0 + _rand.NextDouble() * (_maxShiftX - 1.0))
                : 0.0;

            double opacity = 0.25 + _rand.NextDouble() * 0.30;
            switch (_rand.Next(3))
            {
                case 0: // разрыв строки: тонкая линия во всю ширину + короткий сдвинутый дубль
                {
                    double y = _rand.NextDouble() * Math.Max(1, h - 2);
                    Show(0, 0.0, y, w, 1.0, GlitchBrushes[_rand.Next(GlitchBrushes.Length)], opacity);
                    Show(1, _rand.NextDouble() * w * 0.3, Math.Min(h - 2, y + 2),
                        w * (0.2 + _rand.NextDouble() * 0.4), 1.0, CapriPalette.Ultraviolet, opacity * 0.8);
                    break;
                }
                case 1: // выпадение цветового канала: красный и синий блоки со сдвигом
                {
                    double y = _rand.NextDouble() * Math.Max(1, h - 8);
                    double bh = 2.0 + _rand.NextDouble() * 8.0;
                    double bw = w * (0.2 + _rand.NextDouble() * 0.45);
                    double x = _rand.NextDouble() * Math.Max(1, w - bw);
                    Show(0, x, y, bw, bh, CapriPalette.HazardRed, opacity);
                    Show(1, x + 3.0, y + 1.0, bw * 0.8, bh, CapriPalette.ElectricBlue, opacity * 0.85);
                    break;
                }
                default: // шов у кромки: вертикальная линия + горизонтальный чип
                {
                    bool left = _rand.Next(0, 2) == 0;
                    double x = left ? _rand.NextDouble() * w * 0.12 : w * (0.88 + _rand.NextDouble() * 0.12);
                    Show(0, x, h * 0.1, 1.0, h * (0.4 + _rand.NextDouble() * 0.5), CapriPalette.Ultraviolet, opacity);
                    Show(1, x + (left ? 4.0 : -4.0), _rand.NextDouble() * h, w * 0.12, 1.0,
                        CapriPalette.GhostWhite, opacity * 0.7);
                    break;
                }
            }
        }

        private void Show(int index, double x, double y, double width, double height, Brush brush, double opacity)
        {
            var rect = _rects[index];
            rect.Fill = brush;
            rect.Width = Math.Max(1.0, width);
            rect.Height = Math.Max(1.0, height);
            rect.Opacity = opacity;
            Canvas.SetLeft(rect, x);
            Canvas.SetTop(rect, y);
            rect.Visibility = Visibility.Visible;
        }
    }

    private sealed class SeamOverlayAdorner : Adorner
    {
        private readonly Canvas _canvas;

        public SeamOverlayAdorner(UIElement adornedElement, double width, double height, int stripCount) : base(adornedElement)
        {
            _canvas = new Canvas
            {
                Width = width,
                Height = height,
                IsHitTestVisible = false,
                ClipToBounds = true,
                Background = null
            };
            Strips = new Rectangle[stripCount];
            for (int i = 0; i < stripCount; i++)
            {
                var strip = new Rectangle { Visibility = Visibility.Visible, Opacity = 0.0 };
                Strips[i] = strip;
                _canvas.Children.Add(strip);
            }
            AddVisualChild(_canvas);
        }

        public Rectangle[] Strips { get; }

        protected override int VisualChildrenCount => 1;

        protected override Visual GetVisualChild(int index) => index == 0 ? _canvas : base.GetVisualChild(index);

        protected override Size MeasureOverride(Size constraint) => new Size(_canvas.Width, _canvas.Height);

        protected override Size ArrangeOverride(Size finalSize)
        {
            _canvas.Arrange(new Rect(finalSize));
            return finalSize;
        }
    }
}
