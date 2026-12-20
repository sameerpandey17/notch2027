using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Notch2027.Planner;
using Notch2027.Services;

namespace Notch2027;

public partial class DesktopWindow : Window
{
    private readonly SettingsService _settings;
    private readonly PlannerDbService _db;
    private readonly MediaService _media;
    private readonly WeatherService _weather;
    private readonly DispatcherTimer _occlusionTimer;

    private CleanDesktopView? _cleanView;
    private TodayBentoView? _todayView;
    private VisionMapView? _visionView;
    private WeekNotesView? _weekNotesView;

    private HwndSource? _hwndSource;
    private IntPtr _notchHwnd;
    private IntPtr _dockHwnd;
    private bool _isFrontMode;
    private bool _videoLoaded;
    private bool _videoPausedByOcclusion;

    public DesktopWindow(SettingsService settings, PlannerDbService db, MediaService media, WeatherService weather)
    {
        InitializeComponent();
        _settings = settings;
        _db = db;
        _media = media;
        _weather = weather;

        _occlusionTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1500) };
        _occlusionTimer.Tick += CheckOcclusion;

        SourceInitialized += (_, _) =>
        {
            Win32Helper.MakeToolWindow(this);
            FitToPrimaryMonitor();

            var hwnd = new WindowInteropHelper(this).Handle;
            _hwndSource = HwndSource.FromHwnd(hwnd);
            _hwndSource?.AddHook(WndProc);

            SendToDesktopLayer();
        };

        Closed += (_, _) => _hwndSource?.RemoveHook(WndProc);

        Loaded += (_, _) =>
        {
            SwitchTab("Today");
            LoadWallpaperFromSettings();
            _occlusionTimer.Start();
        };

        PickVideoBtn.MouseRightButtonUp += (_, _) => ClearWallpaper();
    }

    public void SetOverlayHandles(IntPtr notchHwnd, IntPtr dockHwnd)
    {
        _notchHwnd = notchHwnd;
        _dockHwnd = dockHwnd;
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        // Keep DesktopWindow permanently pinned at the bottom of the Z-order (never disappears when switching apps!)
        if (msg == Win32Helper.WM_WINDOWPOSCHANGING && !_isFrontMode)
        {
            Win32Helper.LockWindowAtBottom(lParam);
        }
        return IntPtr.Zero;
    }

    private void FitToPrimaryMonitor()
    {
        Left = 0;
        Top = 0;
        Width = SystemParameters.PrimaryScreenWidth;
        Height = SystemParameters.PrimaryScreenHeight;
    }

    public void SendToDesktopLayer()
    {
        _isFrontMode = false;
        Topmost = false;
        FitToPrimaryMonitor();
        Win32Helper.SendToBottom(this);
        ModeToggleBtn.Content = "Bring Front (Win+Alt+D)";
    }

    public void BringToInteractiveMode()
    {
        _isFrontMode = true;
        FitToPrimaryMonitor();
        Show();
        Activate();
        ModeToggleBtn.Content = "Send Back (Win+Alt+D)";
    }

    public void ToggleInteractiveMode()
    {
        if (_isFrontMode) SendToDesktopLayer();
        else BringToInteractiveMode();
    }

    public void LoadWallpaperFromSettings()
    {
        var path = _settings.Current.WallpaperVideoPath;
        if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
        {
            WallpaperVideo.Source = new Uri(path, UriKind.Absolute);
            WallpaperVideo.Visibility = Visibility.Visible;
            WallpaperVideo.Play();
            _videoLoaded = true;
            _videoPausedByOcclusion = false;
        }
        else
        {
            ClearWallpaper(save: false);
        }
    }

    private void ClearWallpaper(bool save = true)
    {
        WallpaperVideo.Stop();
        WallpaperVideo.Source = null;
        WallpaperVideo.Visibility = Visibility.Collapsed;
        _videoLoaded = false;
        if (save)
        {
            _settings.Current.WallpaperVideoPath = string.Empty;
            _settings.Save();
        }
    }

    private void CheckOcclusion(object? sender, EventArgs e)
    {
        if (!_videoLoaded || !_settings.Current.AutoPauseWallpaper) return;

        var ownHwnd = new WindowInteropHelper(this).Handle;
        bool covered = !_isFrontMode && Win32Helper.IsDesktopCovered(_notchHwnd, ownHwnd);

        if (covered && !_videoPausedByOcclusion)
        {
            WallpaperVideo.Pause();
            _videoPausedByOcclusion = true;
        }
        else if (!covered && _videoPausedByOcclusion)
        {
            WallpaperVideo.Play();
            _videoPausedByOcclusion = false;
        }
    }

    private void WallpaperVideo_MediaEnded(object sender, RoutedEventArgs e)
    {
        WallpaperVideo.Position = TimeSpan.Zero;
        WallpaperVideo.Play();
    }

    private void SwitchTab(string tab)
    {
        var activeBg = (System.Windows.Media.Brush)FindResource("NavActiveBackgroundBrush");
        var transparent = System.Windows.Media.Brushes.Transparent;
        var gold = (System.Windows.Media.Brush)FindResource("GoldBrush");
        var secondary = (System.Windows.Media.Brush)FindResource("TextSecondaryBrush");

        void StyleBtn(System.Windows.Controls.Button b, bool active)
        {
            b.Background = active ? activeBg : transparent;
            b.Foreground = active ? gold : secondary;
        }

        StyleBtn(TabCleanBtn, tab == "Clean");
        StyleBtn(TabTodayBtn, tab == "Today");
        StyleBtn(TabWeekBtn, tab == "Week");
        StyleBtn(Tab2027Btn, tab == "2027");
        StyleBtn(TabNotesBtn, tab == "Notes");

        ResetLayoutBtn.Visibility = tab == "Today" ? Visibility.Visible : Visibility.Collapsed;

        switch (tab)
        {
            case "Clean":
                _cleanView ??= new CleanDesktopView(_settings, _db, _media, _weather);
                PlannerHost.Content = _cleanView;
                break;
            case "Today":
                _todayView ??= new TodayBentoView(_db);
                _todayView.RefreshAll();
                PlannerHost.Content = _todayView;
                break;
            case "Week":
                _weekNotesView ??= new WeekNotesView(_db);
                _weekNotesView.ShowWeek();
                PlannerHost.Content = _weekNotesView;
                break;
            case "2027":
                _visionView ??= new VisionMapView(_db);
                _visionView.Reload();
                PlannerHost.Content = _visionView;
                break;
            case "Notes":
                _weekNotesView ??= new WeekNotesView(_db);
                _weekNotesView.ShowNotes();
                PlannerHost.Content = _weekNotesView;
                break;
        }
    }

    private void TabClean_Click(object sender, RoutedEventArgs e) => SwitchTab("Clean");
    private void TabToday_Click(object sender, RoutedEventArgs e) => SwitchTab("Today");
    private void TabWeek_Click(object sender, RoutedEventArgs e) => SwitchTab("Week");
    private void Tab2027_Click(object sender, RoutedEventArgs e) => SwitchTab("2027");
    private void TabNotes_Click(object sender, RoutedEventArgs e) => SwitchTab("Notes");
    private void ModeToggleBtn_Click(object sender, RoutedEventArgs e) => ToggleInteractiveMode();
    private void ResetLayoutBtn_Click(object sender, RoutedEventArgs e) => _todayView?.ResetLayout();

    private void PickVideoBtn_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Choose a live video wallpaper",
            Filter = "Video Files (*.mp4;*.webm;*.wmv;*.mov)|*.mp4;*.webm;*.wmv;*.mov|All Files (*.*)|*.*"
        };
        if (dlg.ShowDialog() == true)
        {
            _settings.Current.WallpaperVideoPath = dlg.FileName;
            _settings.Save();
            LoadWallpaperFromSettings();
        }
    }
}
