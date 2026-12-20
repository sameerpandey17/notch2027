using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Notch2027.Services;

/// <summary>
/// Apple HIG GPU-composited motion helper.
/// Animates ONLY Transform (Scale/Translate) and Opacity — never layout-thrashing properties.
/// Automatically respects Windows Reduce Motion (ClientAreaAnimation).
/// </summary>
public static class MacMotion
{
    private static bool ReduceMotion => !SystemParameters.ClientAreaAnimation;

    /// <summary>
    /// Component transition (260ms): subtle 0.975 -> 1.0 scale + 10px -> 0 slide + 0 -> 1 opacity.
    /// </summary>
    public static void AnimateViewAppear(UIElement element)
    {
        if (ReduceMotion)
        {
            element.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140)));
            return;
        }

        var scale = new ScaleTransform(0.975, 0.975);
        var slide = new TranslateTransform(0, 10);
        var group = new TransformGroup();
        group.Children.Add(scale);
        group.Children.Add(slide);

        element.RenderTransformOrigin = new System.Windows.Point(0.5, 0.5);
        element.RenderTransform = group;

        var ease = new QuarticEase { EasingMode = EasingMode.EaseOut };
        var dur = TimeSpan.FromMilliseconds(260);

        element.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)) { EasingFunction = ease });
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.975, 1.0, dur) { EasingFunction = ease });
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.975, 1.0, dur) { EasingFunction = ease });
        slide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(10, 0, dur) { EasingFunction = ease });
    }

    /// <summary>
    /// Staggered entrance for widget collections (28ms per item, capped at 150ms total).
    /// </summary>
    public static void AnimateStagger(IEnumerable<UIElement> elements)
    {
        int idx = 0;
        foreach (var el in elements)
        {
            if (el.Visibility != Visibility.Visible) continue;

            if (ReduceMotion)
            {
                el.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140)));
                continue;
            }

            int delayMs = Math.Min(idx * 28, 150);
            idx++;

            var scale = new ScaleTransform(0.96, 0.96);
            var slide = new TranslateTransform(0, 8);
            var group = new TransformGroup();
            group.Children.Add(scale);
            group.Children.Add(slide);

            el.RenderTransformOrigin = new System.Windows.Point(0.5, 0.5);
            el.RenderTransform = group;
            el.Opacity = 0;

            var delay = TimeSpan.FromMilliseconds(delayMs);
            var dur = TimeSpan.FromMilliseconds(280);
            var ease = new QuarticEase { EasingMode = EasingMode.EaseOut };

            el.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, dur) { BeginTime = delay, EasingFunction = ease });
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.96, 1.0, dur) { BeginTime = delay, EasingFunction = ease });
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.96, 1.0, dur) { BeginTime = delay, EasingFunction = ease });
            slide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(8, 0, dur) { BeginTime = delay, EasingFunction = ease });
        }
    }

    /// <summary>
    /// Tactile 150ms micro-interaction pop when a metric updates (+water, +pages, +habit).
    /// </summary>
    public static void PulsePop(UIElement element)
    {
        if (ReduceMotion) return;

        var scale = new ScaleTransform(1.0, 1.0);
        element.RenderTransformOrigin = new System.Windows.Point(0.5, 0.5);
        element.RenderTransform = scale;

        var animX = new DoubleAnimation(1.08, 1.0, TimeSpan.FromMilliseconds(180))
        {
            EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.35 }
        };
        var animY = new DoubleAnimation(1.08, 1.0, TimeSpan.FromMilliseconds(180))
        {
            EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.35 }
        };

        scale.BeginAnimation(ScaleTransform.ScaleXProperty, animX);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, animY);
    }

    /// <summary>
    /// Attaches smooth GPU hover scale (1.0 -> hoverScale) to any interactive card or bubble.
    /// </summary>
    public static void AttachHoverScale(FrameworkElement element, double hoverScale = 1.05)
    {
        if (ReduceMotion) return;

        var scale = new ScaleTransform(1.0, 1.0);
        element.RenderTransformOrigin = new System.Windows.Point(0.5, 0.5);
        element.RenderTransform = scale;

        element.MouseEnter += (_, _) =>
        {
            var ease = new QuarticEase { EasingMode = EasingMode.EaseOut };
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(hoverScale, TimeSpan.FromMilliseconds(160)) { EasingFunction = ease });
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(hoverScale, TimeSpan.FromMilliseconds(160)) { EasingFunction = ease });
        };

        element.MouseLeave += (_, _) =>
        {
            var ease = new QuarticEase { EasingMode = EasingMode.EaseOut };
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(180)) { EasingFunction = ease });
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(180)) { EasingFunction = ease });
        };
    }
}
