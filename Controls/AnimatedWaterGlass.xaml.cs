using System.Windows;
using System.Windows.Media.Animation;

namespace Notch2027.Controls;

public partial class AnimatedWaterGlass : System.Windows.Controls.UserControl
{
    private Storyboard? _waveStoryboard;

    public AnimatedWaterGlass()
    {
        InitializeComponent();
        Loaded += (_, _) => StartWaves();
        Unloaded += (_, _) => StopWaves();
    }

    public void SetFillRatio(double ratio)
    {
        double clamped = Math.Clamp(ratio, 0.0, 1.0);
        double targetHeight = clamped <= 0.001 ? 0 : Math.Max(14, clamped * 72.0);

        var anim = new DoubleAnimation(targetHeight, TimeSpan.FromMilliseconds(460))
        {
            EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.25 }
        };
        LiquidContainer.BeginAnimation(HeightProperty, anim);
    }

    private void StartWaves()
    {
        if (_waveStoryboard != null) return;

        var frontAnim = new DoubleAnimation(0, -56, TimeSpan.FromSeconds(2.6))
        {
            RepeatBehavior = RepeatBehavior.Forever
        };
        Storyboard.SetTarget(frontAnim, FrontWave);
        Storyboard.SetTargetProperty(frontAnim, new PropertyPath("(UIElement.RenderTransform).(TranslateTransform.X)"));

        var backAnim = new DoubleAnimation(-56, 0, TimeSpan.FromSeconds(3.8))
        {
            RepeatBehavior = RepeatBehavior.Forever
        };
        Storyboard.SetTarget(backAnim, BackWave);
        Storyboard.SetTargetProperty(backAnim, new PropertyPath("(UIElement.RenderTransform).(TranslateTransform.X)"));

        _waveStoryboard = new Storyboard();
        _waveStoryboard.Children.Add(frontAnim);
        _waveStoryboard.Children.Add(backAnim);
        _waveStoryboard.Begin();
    }

    private void StopWaves()
    {
        _waveStoryboard?.Stop();
        _waveStoryboard = null;
    }
}
