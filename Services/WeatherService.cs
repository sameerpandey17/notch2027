using System.Net.Http;
using System.Text.Json;

namespace Notch2027.Services;

public record WeatherSnapshot(
    string City,
    double TempC,
    string Condition,
    string Icon,
    double WindKmh,
    DateTime FetchedAt);

public class WeatherService
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(8) };

    public WeatherSnapshot? LastSnapshot { get; private set; }

    public async Task<WeatherSnapshot?> GetWeatherAsync(string city)
    {
        if (LastSnapshot != null &&
            string.Equals(LastSnapshot.City, city, StringComparison.OrdinalIgnoreCase) &&
            (DateTime.Now - LastSnapshot.FetchedAt).TotalMinutes < 15)
        {
            return LastSnapshot;
        }

        try
        {
            double lat = 28.6139;
            double lon = 77.2090;
            string resolvedName = string.IsNullOrWhiteSpace(city) ? "New Delhi" : city.Trim();

            var geoUrl = $"https://geocoding-api.open-meteo.com/v1/search?name={Uri.EscapeDataString(resolvedName)}&count=1&language=en&format=json";
            var geoJson = await Http.GetStringAsync(geoUrl);
            using (var geoDoc = JsonDocument.Parse(geoJson))
            {
                if (geoDoc.RootElement.TryGetProperty("results", out var results) && results.GetArrayLength() > 0)
                {
                    var first = results[0];
                    lat = first.GetProperty("latitude").GetDouble();
                    lon = first.GetProperty("longitude").GetDouble();
                    resolvedName = first.GetProperty("name").GetString() ?? resolvedName;
                }
            }

            var wxUrl = $"https://api.open-meteo.com/v1/forecast?latitude={lat.ToString(System.Globalization.CultureInfo.InvariantCulture)}&longitude={lon.ToString(System.Globalization.CultureInfo.InvariantCulture)}&current=temperature_2m,weather_code,wind_speed_10m";
            var wxJson = await Http.GetStringAsync(wxUrl);
            using var wxDoc = JsonDocument.Parse(wxJson);
            var current = wxDoc.RootElement.GetProperty("current");
            double temp = current.GetProperty("temperature_2m").GetDouble();
            int code = current.GetProperty("weather_code").GetInt32();
            double wind = current.GetProperty("wind_speed_10m").GetDouble();

            var (cond, icon) = DecodeWmoCode(code);
            LastSnapshot = new WeatherSnapshot(resolvedName, temp, cond, icon, wind, DateTime.Now);
            return LastSnapshot;
        }
        catch
        {
            return LastSnapshot;
        }
    }

    private static (string Condition, string Icon) DecodeWmoCode(int code) => code switch
    {
        0 => ("Clear sky", "☀"),
        1 or 2 => ("Partly cloudy", "⛅"),
        3 => ("Overcast", "☁"),
        45 or 48 => ("Foggy", "🌫"),
        51 or 53 or 55 => ("Drizzle", "🌦"),
        61 or 63 or 65 => ("Rain", "🌧"),
        71 or 73 or 75 => ("Snow", "❄"),
        80 or 81 or 82 => ("Showers", "🌧"),
        95 or 96 or 99 => ("Thunderstorm", "⛈"),
        _ => ("Fair", "🌤")
    };
}
