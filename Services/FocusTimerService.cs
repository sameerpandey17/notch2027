using System.Windows.Threading;

namespace Notch2027.Services;

public class FocusTimerService
{
    private readonly DispatcherTimer _timer;

    public TimeSpan TotalDuration { get; private set; } = TimeSpan.FromMinutes(25);
    public TimeSpan Remaining { get; private set; } = TimeSpan.FromMinutes(25);
    public bool IsRunning { get; private set; }
    public string ModeLabel { get; private set; } = "FOCUS";
    public int CompletedSessions { get; private set; }

    public double Progress => TotalDuration.TotalSeconds <= 0
        ? 0
        : 1.0 - (Remaining.TotalSeconds / TotalDuration.TotalSeconds);

    public string FormattedRemaining =>
        Remaining.TotalHours >= 1
            ? $"{(int)Remaining.TotalHours:D2}:{Remaining.Minutes:D2}:{Remaining.Seconds:D2}"
            : $"{Remaining.Minutes:D2}:{Remaining.Seconds:D2}";

    public event Action? Tick;

    public FocusTimerService()
    {
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += OnTimerTick;
    }

    private void OnTimerTick(object? sender, EventArgs e)
    {
        if (Remaining > TimeSpan.Zero)
        {
            Remaining = Remaining.Subtract(TimeSpan.FromSeconds(1));
        }

        if (Remaining <= TimeSpan.Zero)
        {
            Remaining = TimeSpan.Zero;
            IsRunning = false;
            _timer.Stop();
            if (ModeLabel is "FOCUS" or "DEEP WORK")
            {
                CompletedSessions++;
            }
            System.Media.SystemSounds.Asterisk.Play();
        }

        Tick?.Invoke();
    }

    public void SetPreset(int minutes, string label)
    {
        IsRunning = false;
        _timer.Stop();
        TotalDuration = TimeSpan.FromMinutes(minutes);
        Remaining = TotalDuration;
        ModeLabel = label;
        Tick?.Invoke();
    }

    public void ToggleStartPause()
    {
        if (Remaining <= TimeSpan.Zero)
        {
            Remaining = TotalDuration;
        }

        IsRunning = !IsRunning;
        if (IsRunning) _timer.Start();
        else _timer.Stop();
        Tick?.Invoke();
    }

    public void Reset()
    {
        IsRunning = false;
        _timer.Stop();
        Remaining = TotalDuration;
        Tick?.Invoke();
    }
}
