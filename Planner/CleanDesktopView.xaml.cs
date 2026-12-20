using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Media;
using System.Windows.Threading;
using Notch2027.Services;

namespace Notch2027.Planner;

public partial class CleanDesktopView : System.Windows.Controls.UserControl
{
    private readonly SettingsService _settings;
    private readonly PlannerDbService _db;
    private readonly MediaService _media;
    private readonly WeatherService _weather;
    private readonly DispatcherTimer _timer;
    private ulong _prevIdle, _prevKernel, _prevUser;

    [StructLayout(LayoutKind.Sequential)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength, dwMemoryLoad;
        public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll")] private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);
    [DllImport("kernel32.dll")] private static extern bool GetSystemTimes(out ulong idle, out ulong kernel, out ulong user);

    public CleanDesktopView(SettingsService settings, PlannerDbService db, MediaService media, WeatherService weather)
    {
        InitializeComponent();
        _settings = settings;
        _db = db;
        _media = media;
        _weather = weather;

        GetSystemTimes(out _prevIdle, out _prevKernel, out _prevUser);
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _timer.Tick += (_, _) => UpdateLiveMetrics();

        _media.StateChanged += UpdateMedia;

        Loaded += async (_, _) =>
        {
            ApplyWidgetVisibility();
            UpdateLiveMetrics();
            UpdateMedia(_media.CurrentState);
            UpdateWater();
            await UpdateWeatherAsync();
            _timer.Start();
        };
        Unloaded += (_, _) => _timer.Stop();
    }

    private void ApplyWidgetVisibility()
    {
        bool On(string k) => !_settings.Current.CleanWidgets.TryGetValue(k, out var v) || v;

        ClockDateWidget.Visibility = On("ClockDate") ? Visibility.Visible : Visibility.Collapsed;
        NowPlayingWidget.Visibility = On("NowPlaying") ? Visibility.Visible : Visibility.Collapsed;
        SystemRingsWidget.Visibility = On("SystemRings") ? Visibility.Visible : Visibility.Collapsed;
        HydrationWidget.Visibility = On("Hydration") ? Visibility.Visible : Visibility.Collapsed;
        WeatherWidget.Visibility = On("Weather") ? Visibility.Visible : Visibility.Collapsed;

        ChkClockDate.IsChecked = On("ClockDate");
        ChkNowPlaying.IsChecked = On("NowPlaying");
        ChkSystemRings.IsChecked = On("SystemRings");
        ChkHydration.IsChecked = On("Hydration");
        ChkWeather.IsChecked = On("Weather");
    }

    private void UpdateMedia(Notch2027.Services.MediaState s)
    {
        CleanTrackTitle.Text = s.Title;
        CleanTrackArtist.Text = s.Artist;
    }

    private void UpdateWater()
    {
        var log = _db.GetDailyLog(DateTime.Today.ToString("yyyy-MM-dd"));
        CleanWaterText.Text = $"{log.WaterCups} / 8";
        CleanWaterGlass.SetFillRatio(log.WaterCups / 8.0);
    }

    private async Task UpdateWeatherAsync()
    {
        var wx = await _weather.GetWeatherAsync(_settings.Current.WeatherCity);
        if (wx == null) return;
        CleanWxIcon.Text = wx.Icon;
        CleanWxTemp.Text = $"{Math.Round(wx.TempC)}°C";
        CleanWxCity.Text = $"{wx.City} · {wx.Condition}";
    }

    private void UpdateLiveMetrics()
    {
        var now = DateTime.Now;
        var day = now.ToString("dddd").ToUpperInvariant();
        BigDayText.Text = string.Join("  ", day.ToCharArray());
        BigDateText.Text = $"{now:dd MMMM, yyyy}.".ToUpperInvariant();
        BigTimeText.Text = $"- {now:HH:mm} -";

        const double ringCirc = 42.0; // 36px circle, 2.5px stroke

        // CPU
        if (GetSystemTimes(out ulong idle, out ulong kernel, out ulong user))
        {
            ulong idleDiff = idle - _prevIdle;
            ulong totalDiff = (kernel - _prevKernel) + (user - _prevUser);
            _prevIdle = idle; _prevKernel = kernel; _prevUser = user;
            double cpu = totalDiff > 0 ? Math.Clamp((1.0 - (double)idleDiff / totalDiff) * 100.0, 0, 100) : 0;
            CpuLabel.Text = $"cpu: {(int)Math.Round(cpu)}%";
            CpuRing.StrokeDashArray = new DoubleCollection { (cpu / 100.0) * ringCirc, ringCirc };
        }

        // RAM
        var mem = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        if (GlobalMemoryStatusEx(ref mem))
        {
            double tot = mem.ullTotalPhys / (1024.0 * 1024.0 * 1024.0);
            double used = (mem.ullTotalPhys - mem.ullAvailPhys) / (1024.0 * 1024.0 * 1024.0);
            RamLabel.Text = $"ram: {mem.dwMemoryLoad}%";
            RamSub.Text = $"{used:F1} / {tot:F0} GB";
            RamRing.StrokeDashArray = new DoubleCollection { (mem.dwMemoryLoad / 100.0) * ringCirc, ringCirc };
        }

        // Battery
        var pwr = SystemInformation.PowerStatus;
        int bp = Math.Min(100, (int)Math.Round(pwr.BatteryLifePercent * 100));
        BattLabel.Text = $"battery: {bp}%";
        BattSub.Text = pwr.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Online ? "plugged in" : "on battery";
        BattRing.StrokeDashArray = new DoubleCollection { (bp / 100.0) * ringCirc, ringCirc };

        // Year progress
        var start = new DateTime(now.Year, 1, 1);
        var next = new DateTime(now.Year + 1, 1, 1);
        double pct = Math.Clamp((now - start).TotalDays / (next - start).TotalDays, 0, 1);
        int left = Math.Max(0, (int)Math.Ceiling((next - now).TotalDays));
        YearLabel.Text = $"{now.Year}: {(int)Math.Round(pct * 100)}%";
        YearSub.Text = $"{left}d to {next.Year}";
        YearRing.StrokeDashArray = new DoubleCollection { pct * ringCirc, ringCirc };
    }

    private void CleanWaterPlus_Click(object sender, RoutedEventArgs e)
    {
        var log = _db.GetDailyLog(DateTime.Today.ToString("yyyy-MM-dd"));
        log.WaterCups = Math.Min(16, log.WaterCups + 1);
        _db.SaveDailyLog(log);
        UpdateWater();
    }

    private void CustomizeBtn_Click(object sender, RoutedEventArgs e)
    {
        CustomizePopup.Visibility = CustomizePopup.Visibility == Visibility.Visible
            ? Visibility.Collapsed
            : Visibility.Visible;
    }

    private void WidgetToggle_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.CheckBox cb && cb.Tag is string key)
        {
            _settings.Current.CleanWidgets[key] = cb.IsChecked == true;
            _settings.Save();
            ApplyWidgetVisibility();
        }
    }
}
