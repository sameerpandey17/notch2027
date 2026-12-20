using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Notch2027.Services;

namespace Notch2027.Controls;

public partial class WeatherPanel : System.Windows.Controls.UserControl
{
    private readonly SettingsService _settings;
    private readonly WeatherService _weather;

    public WeatherPanel(SettingsService settings, WeatherService weather)
    {
        InitializeComponent();
        _settings = settings;
        _weather = weather;

        CityInput.Text = _settings.Current.WeatherCity;
        BuildMiniCalendar();
        Loaded += async (_, _) => await LoadWeatherAsync();
    }

    private void BuildMiniCalendar()
    {
        var now = DateTime.Now;
        MonthHeader.Text = now.ToString("MMMM yyyy").ToUpperInvariant();
        CalendarGrid.Children.Clear();

        var first = new DateTime(now.Year, now.Month, 1);
        int offset = (int)first.DayOfWeek;
        int days = DateTime.DaysInMonth(now.Year, now.Month);

        for (int i = 0; i < offset; i++)
            CalendarGrid.Children.Add(new TextBlock());

        for (int d = 1; d <= days; d++)
        {
            bool isToday = d == now.Day;
            var cell = new Border
            {
                CornerRadius = new CornerRadius(6),
                Background = isToday ? (System.Windows.Media.Brush)FindResource("AccentBrush") : System.Windows.Media.Brushes.Transparent,
                Margin = new Thickness(1)
            };
            cell.Child = new TextBlock
            {
                Text = d.ToString(),
                FontSize = 9.5,
                FontWeight = isToday ? FontWeights.Bold : FontWeights.Normal,
                Foreground = isToday
                    ? new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(11, 15, 26))
                    : (System.Windows.Media.Brush)FindResource("TextPrimaryBrush"),
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            CalendarGrid.Children.Add(cell);
        }
    }

    private async Task LoadWeatherAsync()
    {
        var snap = await _weather.GetWeatherAsync(_settings.Current.WeatherCity);
        if (snap == null)
        {
            CondText.Text = "Offline / unavailable";
            return;
        }

        IconText.Text = snap.Icon;
        TempText.Text = $"{Math.Round(snap.TempC)}°C";
        CondText.Text = $"{snap.City} · {snap.Condition}";
        WindText.Text = $"Wind {Math.Round(snap.WindKmh)} km/h";
    }

    private async void SetCity_Click(object sender, RoutedEventArgs e) => await UpdateCityAsync();

    private async void CityInput_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter) await UpdateCityAsync();
    }

    private async Task UpdateCityAsync()
    {
        var city = CityInput.Text.Trim();
        if (string.IsNullOrWhiteSpace(city)) return;
        _settings.Current.WeatherCity = city;
        _settings.Save();
        CondText.Text = "Updating...";
        await LoadWeatherAsync();
    }
}
