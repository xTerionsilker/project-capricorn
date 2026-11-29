using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace ProjectCapricorn.Services;

public static class WindowAnimationHelper
{
    public static void AttachGlitchAnimations(
        Window window,
        TranslateTransform translate,
        ScaleTransform scale,
        SoundService? sound = null,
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
        SoundService? sound = null)
    {
        sound?.Play(SoundEffect.UiOpen);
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
        SoundService? sound,
        Action onComplete)
    {
        sound?.Play(SoundEffect.UiClose);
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
}
