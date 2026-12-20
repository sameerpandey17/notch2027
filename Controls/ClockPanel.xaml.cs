using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Notch2027.Models;
using Notch2027.Services;

namespace Notch2027.Controls;

public partial class ClockPanel : System.Windows.Controls.UserControl
{
    private readonly SettingsService _settings;
    private readonly DispatcherTimer _timer;

    public ClockPanel(SettingsService settings)
    {
        InitializeComponent();
        _settings = settings;

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => UpdateClock();

        Loaded += (_, _) =>
        {
            UpdateClock();
            RefreshEvents();
            _timer.Start();
        };
        Unloaded += (_, _) => _timer.Stop();
    }

    private void UpdateClock()
    {
        var now = DateTime.Now;
        TimeText.Text = now.ToString("HH:mm:ss");
        DateText.Text = now.ToString("dddd, MMM d, yyyy");

        var nextYear = new DateTime(now.Year + 1, 1, 1);
        var startOfYear = new DateTime(now.Year, 1, 1);
        var totalDays = (nextYear - startOfYear).TotalDays;
        var elapsedDays = (now - startOfYear).TotalDays;
        var daysLeft = Math.Max(0, (int)Math.Ceiling((nextYear - now).TotalDays));
        var pct = Math.Clamp(elapsedDays / totalDays, 0, 1);

        CountdownLabel.Text = $"{daysLeft} days to {nextYear.Year}";
        YearPercentText.Text = $"{(int)Math.Round(pct * 100)}%";
        YearProgressFill.Width = Math.Max(6, 220 * pct);
    }

    private void RefreshEvents()
    {
        EventsList.ItemsSource = null;
        EventsList.ItemsSource = _settings.Current.UpcomingEvents;
    }

    private void AddEvent_Click(object sender, RoutedEventArgs e) => AddFromInput();

    private void QuickEventInput_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter) AddFromInput();
    }

    private void AddFromInput()
    {
        var raw = QuickEventInput.Text.Trim();
        if (string.IsNullOrWhiteSpace(raw)) return;

        string time = DateTime.Now.AddHours(1).ToString("HH:mm");
        string title = raw;

        var parts = raw.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 2 && parts[0].Contains(':'))
        {
            time = parts[0];
            title = parts[1];
        }

        _settings.Current.UpcomingEvents.Add(new QuickEvent { TimeLabel = time, Title = title });
        _settings.Save();
        QuickEventInput.Text = string.Empty;
        RefreshEvents();
    }

    private void RemoveEvent_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button btn && btn.Tag is string id)
        {
            _settings.Current.UpcomingEvents.RemoveAll(ev => ev.Id == id);
            _settings.Save();
            RefreshEvents();
        }
    }
}
