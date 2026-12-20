using System.Windows.Threading;

namespace Notch2027.Services;

/// <summary>
/// Crash-proof, timestamp-driven Focus Timer.
/// Persists target UTC end timestamp to SettingsService and logs finished sessions to PlannerDbService.
/// </summary>
public class FocusTimerService
{
    private readonly DispatcherTimer _timer;
    private readonly SettingsService? _settings;
    private readonly PlannerDbService? _db;
    private DateTime? _targetEndUtc;

    public TimeSpan TotalDuration { get; private set; } = TimeSpan.FromMinutes(25);
    public TimeSpan Remaining { get; private set; } = TimeSpan.FromMinutes(25);
    public bool IsRunning { get; private set; }
    public string ModeLabel { get; private set; } = "DEEP WORK";
    public int CompletedSessions { get; private set; }

    public double Progress => TotalDuration.TotalSeconds <= 0
        ? 0
        : Math.Clamp(1.0 - (Remaining.TotalSeconds / TotalDuration.TotalSeconds), 0, 1);

    public string FormattedRemaining =>
        Remaining.TotalHours >= 1
            ? $"{(int)Remaining.TotalHours:D2}:{Remaining.Minutes:D2}:{Remaining.Seconds:D2}"
            : $"{Remaining.Minutes:D2}:{Remaining.Seconds:D2}";

    public event Action? Tick;

    public FocusTimerService(SettingsService? settings = null, PlannerDbService? db = null)
    {
        _settings = settings;
        _db = db;

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _timer.Tick += OnTimerTick;

        RestoreState();
    }

    private void RestoreState()
    {
        if (_settings == null) return;
        var s = _settings.Current;
        TotalDuration = TimeSpan.FromSeconds(Math.Max(60, s.FocusTotalSeconds));
        ModeLabel = string.IsNullOrWhiteSpace(s.FocusModeLabel) ? "DEEP WORK" : s.FocusModeLabel;

        if (s.FocusEndUtc.HasValue)
        {
            var left = s.FocusEndUtc.Value - DateTime.UtcNow;
            if (left > TimeSpan.Zero)
            {
                _targetEndUtc = s.FocusEndUtc.Value;
                Remaining = left;
                IsRunning = true;
                _timer.Start();
            }
            else
            {
                s.FocusEndUtc = null;
                Remaining = TotalDuration;
                IsRunning = false;
            }
        }
        else
        {
            Remaining = TimeSpan.FromSeconds(Math.Clamp(s.FocusRemainingSeconds, 0, (int)TotalDuration.TotalSeconds));
            if (Remaining <= TimeSpan.Zero) Remaining = TotalDuration;
        }
    }

    private void PersistState()
    {
        if (_settings == null) return;
        var s = _settings.Current;
        s.FocusEndUtc = IsRunning ? _targetEndUtc : null;
        s.FocusRemainingSeconds = (int)Math.Ceiling(Remaining.TotalSeconds);
        s.FocusTotalSeconds = (int)TotalDuration.TotalSeconds;
        s.FocusModeLabel = ModeLabel;
        _settings.Save();
    }

    private void OnTimerTick(object? sender, EventArgs e)
    {
        if (!IsRunning || !_targetEndUtc.HasValue) return;

        var left = _targetEndUtc.Value - DateTime.UtcNow;
        if (left > TimeSpan.Zero)
        {
            Remaining = left;
        }
        else
        {
            Remaining = TimeSpan.Zero;
            IsRunning = false;
            _targetEndUtc = null;
            _timer.Stop();

            if (ModeLabel is "FOCUS" or "DEEP WORK" or "STUDY")
            {
                CompletedSessions++;
                _db?.LogFocusSession(Math.Max(1, (int)Math.Round(TotalDuration.TotalMinutes)), ModeLabel);
            }
            PersistState();
            System.Media.SystemSounds.Asterisk.Play();
        }

        Tick?.Invoke();
    }

    public void SetPreset(int minutes, string label)
    {
        IsRunning = false;
        _targetEndUtc = null;
        _timer.Stop();
        TotalDuration = TimeSpan.FromMinutes(minutes);
        Remaining = TotalDuration;
        ModeLabel = label;
        PersistState();
        Tick?.Invoke();
    }

    public void ToggleStartPause()
    {
        if (Remaining <= TimeSpan.Zero)
            Remaining = TotalDuration;

        IsRunning = !IsRunning;
        if (IsRunning)
        {
            _targetEndUtc = DateTime.UtcNow.Add(Remaining);
            _timer.Start();
        }
        else
        {
            if (_targetEndUtc.HasValue)
                Remaining = TimeSpan.FromSeconds(Math.Max(0, (_targetEndUtc.Value - DateTime.UtcNow).TotalSeconds));
            _targetEndUtc = null;
            _timer.Stop();
        }

        PersistState();
        Tick?.Invoke();
    }

    public void Reset()
    {
        IsRunning = false;
        _targetEndUtc = null;
        _timer.Stop();
        Remaining = TotalDuration;
        PersistState();
        Tick?.Invoke();
    }
}
