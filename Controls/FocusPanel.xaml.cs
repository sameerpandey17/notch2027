using System.Windows;
using System.Windows.Media;
using Notch2027.Services;

namespace Notch2027.Controls;

public partial class FocusPanel : System.Windows.Controls.UserControl
{
    private readonly FocusTimerService _focus;

    // For a 108px circle with 6px stroke: diameter = 102, circumference = pi * 102 / 6 ≈ 53.407 dash units
    private const double RingCircumferenceUnits = 53.407;

    public FocusPanel(FocusTimerService focus)
    {
        InitializeComponent();
        _focus = focus;
        _focus.Tick += RenderState;
        RenderState();
        Unloaded += (_, _) => _focus.Tick -= RenderState;
    }

    private void RenderState()
    {
        TimerText.Text = _focus.FormattedRemaining;
        ModeText.Text = _focus.ModeLabel;
        StartPauseLabel.Text = _focus.IsRunning ? "⏸ Pause" : "▶ Start";
        SessionsText.Text = _focus.CompletedSessions == 1
            ? "1 session today"
            : $"{_focus.CompletedSessions} sessions today";

        var filled = Math.Clamp(_focus.Progress, 0, 1) * RingCircumferenceUnits;
        ProgressRing.StrokeDashArray = new DoubleCollection { filled, RingCircumferenceUnits };
    }

    private void StartPauseBtn_Click(object sender, RoutedEventArgs e) => _focus.ToggleStartPause();
    private void ResetBtn_Click(object sender, RoutedEventArgs e) => _focus.Reset();
    private void Preset25_Click(object sender, RoutedEventArgs e) => _focus.SetPreset(25, "FOCUS");
    private void Preset50_Click(object sender, RoutedEventArgs e) => _focus.SetPreset(50, "DEEP WORK");
    private void Preset5_Click(object sender, RoutedEventArgs e) => _focus.SetPreset(5, "BREAK");
    private void Preset15_Click(object sender, RoutedEventArgs e) => _focus.SetPreset(15, "LONG BREAK");
}
