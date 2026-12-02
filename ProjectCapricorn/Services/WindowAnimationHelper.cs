using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace ProjectCapricorn.Services;

public static class WindowAnimationHelper
{
    public static bool IsLowResourceMode { get; set; }
    public static bool IsFullscreenSuppressed { get; set; }
    private static bool IsReducedMotion => !SystemParameters.ClientAreaAnimation;
    private static bool AreEffectsSuppressed => IsLowResourceMode || IsFullscreenSuppressed || IsReducedMotion;

    private static readonly SolidColorBrush[] GlitchBrushes =
    [
        CreateFrozenBrush(0xfe, 0x09, 0x2b), // Hazard Red
        CreateFrozenBrush(0x42, 0x80, 0xf1), // Electric Blue
        CreateFrozenBrush(0x0f, 0xff, 0x55), // Neon Green
        CreateFrozenBrush(0xf0, 0xf1, 0xf5), // Ghost White
        CreateFrozenBrush(0x04, 0x00, 0x14)  // Deep Void
    ];

    private static SolidColorBrush CreateFrozenBrush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    public static void AttachGlitchAnimations(
        Window window,
        TranslateTransform translate,
        ScaleTransform scale,
        ISoundPlayer? sound = null,
        Func<bool>? canCloseImmediately = null)
    {
        bool isClosing = false;

        window.Loaded += (_, _) => PlayGlitchOpen(window, translate, scale, sound);
        window.Closing += (_, e) =>
        {
            bool isAppShuttingDown = Application.Current?.Dispatcher.HasShutdownStarted == true;
            if (!isClosing && !isAppShuttingDown && canCloseImmediately?.Invoke() != true)
            {
                e.Cancel = true;
                isClosing = true;
                PlayGlitchClose(window, translate, scale, sound, () => window.Close());
            }
        };
    }

    public static void PlayGlitchOpen(
        Window window,
        TranslateTransform translate,
        ScaleTransform scale,
        ISoundPlayer? sound = null)
    {
        sound?.Play(SoundEffect.UiOpen);
        if (IsReducedMotion)
        {
            window.BeginAnimation(UIElement.OpacityProperty, null);
            translate.BeginAnimation(TranslateTransform.XProperty, null);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            window.Opacity = 1.0;
            translate.X = 0;
            scale.ScaleY = 1.0;
            return;
        }

        var opAnim = new DoubleAnimationUsingKeyFrames();
        opAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        opAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.9, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(40))));
        opAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(70))));
        opAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.8, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(110))));
        opAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.3, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(150))));
        opAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(220))));

        var xAnim = new DoubleAnimationUsingKeyFrames();
        xAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(-8, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(40))));
        xAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(6, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(80))));
        xAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(-4, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(130))));
        xAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(3, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(170))));
        xAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(220))));

        var yAnim = new DoubleAnimationUsingKeyFrames();
        yAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.1, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        yAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.8, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(70))));
        yAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(1.1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(140))));
        yAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(220))));

        window.BeginAnimation(UIElement.OpacityProperty, opAnim);
        translate.BeginAnimation(TranslateTransform.XProperty, xAnim);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, yAnim);
    }

    public static void PlayGlitchClose(
        Window window,
        TranslateTransform translate,
        ScaleTransform scale,
        ISoundPlayer? sound,
        Action onComplete)
    {
        sound?.Play(SoundEffect.UiClose);
        if (IsReducedMotion)
        {
            window.Opacity = 0.0;
            onComplete();
            return;
        }

        var opAnim = new DoubleAnimationUsingKeyFrames();
        opAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.3, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(40))));
        opAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.8, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(80))));
        opAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(160))));

        var xAnim = new DoubleAnimationUsingKeyFrames();
        xAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(7, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(40))));
        xAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(-5, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(80))));
        xAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(160))));

        var yAnim = new DoubleAnimationUsingKeyFrames();
        yAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.2, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(100))));
        yAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(160))));

        opAnim.Completed += (_, _) => onComplete();

        window.BeginAnimation(UIElement.OpacityProperty, opAnim);
        translate.BeginAnimation(TranslateTransform.XProperty, xAnim);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, yAnim);
    }

    public static void AttachAmbientGlitch(
        Window window,
        TranslateTransform translate,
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

        var rand = new Random();
        int burstFramesLeft = 0;
        var pauseTimer = new DispatcherTimer();
        var burstTimer = new DispatcherTimer();
        var rectPool = new Rectangle[3];
        for (int i = 0; i < rectPool.Length; i++)
        {
            var rect = new Rectangle { Visibility = Visibility.Collapsed };
            rectPool[i] = rect;
            canvas.Children.Add(rect);
        }

        void ScheduleNextPause()
        {
            pauseTimer.Stop();
            pauseTimer.Interval = TimeSpan.FromMilliseconds(rand.Next(4500, 9501));
            if (window.IsVisible) pauseTimer.Start();
        }

        void StopBurst()
        {
            burstTimer.Stop();
            for (int i = 0; i < rectPool.Length; i++)
            {
                rectPool[i].Visibility = Visibility.Collapsed;
            }
            translate.BeginAnimation(TranslateTransform.XProperty, null);
            translate.X = 0;
        }

        pauseTimer.Tick += (_, _) =>
        {
            pauseTimer.Stop();
            if (AreEffectsSuppressed || !window.IsVisible || window.WindowState == WindowState.Minimized)
            {
                ScheduleNextPause();
                return;
            }
            burstFramesLeft = rand.Next(2, 5);
            burstTimer.Interval = TimeSpan.FromMilliseconds(rand.Next(45, 71));
            burstTimer.Start();
        };

        burstTimer.Tick += (_, _) =>
        {
            if (AreEffectsSuppressed || !window.IsVisible || window.WindowState == WindowState.Minimized || burstFramesLeft-- <= 0)
            {
                StopBurst();
                ScheduleNextPause();
                return;
            }
            RenderWindowGlitchFrame(rectPool, hostPanel, translate, rand, maxShiftX, burstFramesLeft == 1);
            burstTimer.Interval = TimeSpan.FromMilliseconds(rand.Next(45, 71));
        };

        window.IsVisibleChanged += (_, _) =>
        {
            if (window.IsVisible) ScheduleNextPause();
            else { pauseTimer.Stop(); StopBurst(); }
        };
        window.Closed += (_, _) => { pauseTimer.Stop(); burstTimer.Stop(); canvas.Children.Clear(); };
        if (window.IsVisible) ScheduleNextPause();
    }

    private static void RenderWindowGlitchFrame(
        Rectangle[] rectPool,
        Panel hostPanel,
        TranslateTransform translate,
        Random rand,
        double maxShiftX,
        bool applyShift)
    {
        for (int i = 0; i < rectPool.Length; i++)
        {
            rectPool[i].Visibility = Visibility.Collapsed;
        }
        double w = hostPanel.ActualWidth;
        double h = hostPanel.ActualHeight;
        if (w <= 4 || h <= 4) return;

        translate.BeginAnimation(TranslateTransform.XProperty, null);
        translate.X = applyShift && maxShiftX > 0
            ? (rand.Next(0, 2) == 0 ? -1 : 1) * (1.0 + rand.NextDouble() * (maxShiftX - 1.0))
            : 0;

        int count = rand.Next(1, rectPool.Length + 1);
        for (int i = 0; i < count; i++)
        {
            double barWidth = Math.Max(12, w * (0.15 + rand.NextDouble() * 0.50));
            double barHeight = rand.Next(1, 4);
            double left = rand.NextDouble() * Math.Max(1, w - barWidth);
            double top = rand.NextDouble() * Math.Max(1, h - barHeight);

            var rect = rectPool[i];
            rect.Width = barWidth;
            rect.Height = barHeight;
            rect.Fill = GlitchBrushes[rand.Next(GlitchBrushes.Length)];
            rect.Opacity = 0.25 + rand.NextDouble() * 0.30;
            rect.Visibility = Visibility.Visible;
            Canvas.SetLeft(rect, left);
            Canvas.SetTop(rect, top);
        }
    }
}
