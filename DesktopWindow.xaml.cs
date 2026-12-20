using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Notch2027.Models;
using Notch2027.Planner;
using Notch2027.Services;

namespace Notch2027;

public partial class DesktopWindow : Window
{
    private readonly SettingsService _settings;
    private readonly PlannerDbService _db;
    private readonly MediaService _media;
    private readonly FocusTimerService _focus;
    private readonly WeatherService _weather;
    private readonly DispatcherTimer _occlusionTimer;

    private CleanDesktopView? _cleanView;
    private TodayBentoView? _todayView;
    private VisionMapView? _visionView;
    private WeekNotesView? _weekNotesView;
    private MediaElement? _wallpaperVideo;

    private HwndSource? _hwndSource;
    private IntPtr _notchHwnd;
    private IntPtr _dockHwnd;
    private bool _isFrontMode;
    private bool _lockZOrder;
    private bool _videoLoaded;
    private bool _videoPausedByOcclusion;
    private bool _videoUnloadedByOcclusion;
    private int _coveredTicks;
    private TimeSpan _savedVideoPosition = TimeSpan.Zero;
    private string _currentVideoPath = string.Empty;
    private bool _initializingSliders = true;
    private string _activeTab = "Today";

    public bool IsOccluded => !_isFrontMode && (_videoUnloadedByOcclusion || _coveredTicks > 0);

    public DesktopWindow(SettingsService settings, PlannerDbService db, MediaService media, FocusTimerService focus, WeatherService weather)
    {
        InitializeComponent();
        _settings = settings;
        _db = db;
        _media = media;
        _focus = focus;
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
            SearchOverlay.Initialize(_db, _focus, _settings, SwitchTab);
            ApplySidebarState();
            SyncStyleControls();
            SwitchTab("Today");
            _occlusionTimer.Start();
        };
    }

    public void InitializeWallpaper() => LoadWallpaperFromSettings();

    public void SetOverlayHandles(IntPtr notchHwnd, IntPtr dockHwnd)
    {
        _notchHwnd = notchHwnd;
        _dockHwnd = dockHwnd;
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == Win32Helper.WM_WINDOWPOSCHANGING && _lockZOrder)
        {
            Win32Helper.SuppressZOrderChange(lParam);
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
        _lockZOrder = false;
        Topmost = false;
        FitToPrimaryMonitor();
        Win32Helper.AttachToDesktopLayer(this);
        _lockZOrder = true;
        ModeToggleBtn.Content = "Bring Front (Win+Alt+D)";
    }

    public void BringToInteractiveMode()
    {
        _isFrontMode = true;
        _lockZOrder = false;
        _coveredTicks = 0;
        SetActiveViewTimersPaused(false);
        ResumeOccludedVideoIfNeeded();
        Win32Helper.DetachFromDesktopLayer(this);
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
            var ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext is ".jpg" or ".jpeg" or ".png" or ".webp" or ".bmp")
            {
                UnloadVideoDecoder();
                _videoLoaded = false;
                _videoUnloadedByOcclusion = false;
                _currentVideoPath = string.Empty;

                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.DecodePixelWidth = Math.Max(1280, (int)SystemParameters.PrimaryScreenWidth);
                bmp.UriSource = new Uri(path, UriKind.Absolute);
                bmp.EndInit();
                bmp.Freeze();

                WallpaperImage.Source = bmp;
                WallpaperImage.Visibility = Visibility.Visible;
                MemoryOptimizerService.RequestTrim(1000);
            }
            else
            {
                WallpaperImage.Source = null;
                WallpaperImage.Visibility = Visibility.Collapsed;

                _currentVideoPath = path;
                _savedVideoPosition = TimeSpan.Zero;
                _videoLoaded = true;
                _videoPausedByOcclusion = false;
                _videoUnloadedByOcclusion = false;
                _coveredTicks = 0;

                // If desktop is ALREADY covered at startup (user launched inside IDE/Chrome),
                // don't spin up the 80MB WMP/EVR decoder until the desktop is actually visible!
                var ownHwnd = new WindowInteropHelper(this).Handle;
                if (_settings.Current.AutoPauseWallpaper && !_isFrontMode && ownHwnd != IntPtr.Zero &&
                    Win32Helper.IsDesktopCovered(_notchHwnd, ownHwnd, _dockHwnd))
                {
                    _videoUnloadedByOcclusion = true;
                    _coveredTicks = 3;
                    SetActiveViewTimersPaused(true);
                    UnloadVideoDecoder();
                }
                else
                {
                    StartVideoPlayback(path, TimeSpan.Zero);
                }
            }
        }
        else
        {
            ClearWallpaper(save: false);
        }
    }

    private void StartVideoPlayback(string path, TimeSpan position)
    {
        if (_wallpaperVideo == null)
        {
            _wallpaperVideo = new MediaElement
            {
                LoadedBehavior = System.Windows.Controls.MediaState.Manual,
                UnloadedBehavior = System.Windows.Controls.MediaState.Manual,
                Stretch = Stretch.UniformToFill,
                IsMuted = true
            };
            _wallpaperVideo.MediaEnded += WallpaperVideo_MediaEnded;
            WallpaperContainer.Children.Add(_wallpaperVideo);
        }

        _wallpaperVideo.Source = new Uri(path, UriKind.Absolute);
        _wallpaperVideo.Visibility = Visibility.Visible;
        if (position > TimeSpan.Zero)
            _wallpaperVideo.Position = position;
        _wallpaperVideo.Play();
        _videoPausedByOcclusion = false;
        _videoUnloadedByOcclusion = false;
    }

    private void UnloadVideoDecoder()
    {
        if (_wallpaperVideo == null) return;
        try
        {
            _wallpaperVideo.MediaEnded -= WallpaperVideo_MediaEnded;
            _wallpaperVideo.Stop();
            _wallpaperVideo.Close();
            _wallpaperVideo.Source = null;
            WallpaperContainer.Children.Remove(_wallpaperVideo);
        }
        catch { }
        _wallpaperVideo = null;
    }

    private void ResumeOccludedVideoIfNeeded()
    {
        if (!_videoLoaded || string.IsNullOrEmpty(_currentVideoPath)) return;

        if (_videoUnloadedByOcclusion || _wallpaperVideo == null)
        {
            StartVideoPlayback(_currentVideoPath, _savedVideoPosition);
        }
        else if (_videoPausedByOcclusion)
        {
            _wallpaperVideo.Play();
            _videoPausedByOcclusion = false;
        }
    }

    private void SetActiveViewTimersPaused(bool paused)
    {
        _todayView?.SetPollingPaused(paused);
        _cleanView?.SetPollingPaused(paused);
    }

    private void ClearWallpaper(bool save = true)
    {
        UnloadVideoDecoder();
        WallpaperImage.Source = null;
        WallpaperImage.Visibility = Visibility.Collapsed;
        _videoLoaded = false;
        _videoPausedByOcclusion = false;
        _videoUnloadedByOcclusion = false;
        _currentVideoPath = string.Empty;
        if (save)
        {
            _settings.Current.WallpaperVideoPath = string.Empty;
            _settings.Save();
        }
        MemoryOptimizerService.RequestTrim(800);
    }

    private void CheckOcclusion(object? sender, EventArgs e)
    {
        var ownHwnd = new WindowInteropHelper(this).Handle;
        bool covered = !_isFrontMode && Win32Helper.IsDesktopCovered(_notchHwnd, ownHwnd, _dockHwnd);

        if (covered)
        {
            if (_coveredTicks == 0) SetActiveViewTimersPaused(true);
            _coveredTicks++;

            if (_videoLoaded && _settings.Current.AutoPauseWallpaper)
            {
                if (!_videoPausedByOcclusion && !_videoUnloadedByOcclusion && _wallpaperVideo != null)
                {
                    _wallpaperVideo.Pause();
                    _videoPausedByOcclusion = true;
                }

                // After 3 seconds covered by Chrome/VS Code/apps, destroy MediaElement completely
                if (!_videoUnloadedByOcclusion && _coveredTicks >= 2)
                {
                    try { if (_wallpaperVideo != null) _savedVideoPosition = _wallpaperVideo.Position; } catch { }
                    UnloadVideoDecoder();
                    _videoUnloadedByOcclusion = true;
                    MemoryOptimizerService.RequestTrim(600);
                }
            }
            else if (_coveredTicks == 2)
            {
                MemoryOptimizerService.RequestTrim(800);
            }
        }
        else
        {
            bool wasCovered = _coveredTicks > 0;
            _coveredTicks = 0;
            if (wasCovered) SetActiveViewTimersPaused(false);
            ResumeOccludedVideoIfNeeded();
        }
    }

    private void WallpaperVideo_MediaEnded(object sender, RoutedEventArgs e)
    {
        if (_wallpaperVideo == null) return;
        _wallpaperVideo.Position = TimeSpan.Zero;
        _wallpaperVideo.Play();
    }

    private void SyncStyleControls()
    {
        _initializingSliders = true;
        int dimPct = (int)Math.Round(_settings.Current.WallpaperOverlayOpacity * 100);
        DimmerSlider.Value = Math.Clamp(dimPct, 0, 75);
        DimmerValText.Text = $"{dimPct}%";
        ApplyDimmer(_settings.Current.WallpaperOverlayOpacity);

        double blur = _settings.Current.WallpaperBlurRadius;
        BlurSlider.Value = Math.Clamp(blur, 0, 24);
        BlurValText.Text = $"{(int)Math.Round(blur)}";
        ApplyBlur(blur);

        var activeBg = (System.Windows.Media.Brush)FindResource("NavActiveBackgroundBrush");
        var normalBg = new SolidColorBrush(System.Windows.Media.Color.FromArgb(30, 255, 255, 255));
        PresetGrainBtn.Background = _settings.Current.Theme == AppTheme.FrostedGrain ? activeBg : normalBg;
        PresetLiquidBtn.Background = _settings.Current.Theme == AppTheme.LiquidGlass ? activeBg : normalBg;
        PresetDarkBtn.Background = _settings.Current.Theme == AppTheme.ReelDark ? activeBg : normalBg;
        _initializingSliders = false;
    }

    private void ApplyDimmer(double opacity)
    {
        byte a = (byte)Math.Clamp((int)Math.Round(opacity * 255), 0, 220);
        WallpaperDimmer.Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(a, 9, 13, 24));
    }

    private void ApplyBlur(double radius)
    {
        // Zero-shader frosted veil: avoids loading D3DCompiler_47 + nvgpucomp64.dll (~110 MB!)
        // while delivering a crisp, smooth frosted depth backdrop at 60fps.
        double effective = _activeTab == "Clean" ? Math.Min(radius, 3) : radius;
        byte alpha = (byte)Math.Clamp((int)Math.Round((effective / 24.0) * 115.0), 0, 125);
        WallpaperFrostVeil.Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(alpha, 14, 22, 42));
    }

    private void ApplySidebarState()
    {
        LeftSidebar.Visibility = _settings.Current.SidebarCollapsed ? Visibility.Collapsed : Visibility.Visible;
    }

    public void SwitchTab(string tab)
    {
        _activeTab = tab;
        ApplyBlur(_settings.Current.WallpaperBlurRadius);

        var activeBg = (System.Windows.Media.Brush)FindResource("NavActiveBackgroundBrush");
        var transparent = System.Windows.Media.Brushes.Transparent;
        var primary = System.Windows.Media.Brushes.White;
        var secondary = (System.Windows.Media.Brush)FindResource("TextSecondaryBrush");

        void StyleNav(System.Windows.Controls.Button topBtn, System.Windows.Controls.Button sideBtn, bool active)
        {
            topBtn.Background = active ? activeBg : transparent;
            topBtn.Foreground = active ? primary : secondary;
            sideBtn.Background = active ? activeBg : transparent;
            sideBtn.Foreground = active ? primary : secondary;
        }

        StyleNav(TabCleanBtn, SideCleanBtn, tab == "Clean");
        StyleNav(TabTodayBtn, SideTodayBtn, tab == "Today");
        StyleNav(TabWeekBtn, SideWeekBtn, tab == "Week");
        StyleNav(Tab2027Btn, Side2027Btn, tab == "2027");
        StyleNav(TabNotesBtn, SideNotesBtn, tab == "Notes");

        ResetLayoutBtn.Visibility = tab == "Today" ? Visibility.Visible : Visibility.Collapsed;

        // Release inactive tab visual trees so only 1 workspace lives in RAM at a time
        if (tab != "Clean") _cleanView = null;
        if (tab != "Today") _todayView = null;
        if (tab != "Week" && tab != "Notes") _weekNotesView = null;
        if (tab != "2027") _visionView = null;

        UIElement activeView;
        switch (tab)
        {
            case "Clean":
                _cleanView ??= new CleanDesktopView(_settings, _db, _media, _focus, _weather);
                activeView = _cleanView;
                break;
            case "Today":
                _todayView ??= new TodayBentoView(_settings, _db, _media, _focus, _weather, () => SwitchTab("Notes"));
                _todayView.RefreshAll();
                activeView = _todayView;
                break;
            case "Week":
                _weekNotesView ??= new WeekNotesView(_settings, _db, _focus, () => SwitchTab("Today"));
                _weekNotesView.ShowWeek();
                activeView = _weekNotesView;
                break;
            case "2027":
                _visionView ??= new VisionMapView(_db);
                _visionView.Reload();
                activeView = _visionView;
                break;
            default:
                _weekNotesView ??= new WeekNotesView(_settings, _db, _focus, () => SwitchTab("Today"));
                _weekNotesView.ShowNotes();
                activeView = _weekNotesView;
                break;
        }

        PlannerHost.Content = activeView;
        MacMotion.AnimateViewAppear(activeView);
        MemoryOptimizerService.RequestTrim(1800);
    }

    private void DesktopWindow_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.K && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
        {
            SearchOverlay.Open();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            if (SearchOverlay.Visibility == Visibility.Visible) SearchOverlay.Close();
            if (StylePopover.Visibility == Visibility.Visible) StylePopover.Visibility = Visibility.Collapsed;
        }
    }

    private void SidebarToggle_Click(object sender, RoutedEventArgs e)
    {
        _settings.Current.SidebarCollapsed = !_settings.Current.SidebarCollapsed;
        _settings.Save();
        ApplySidebarState();
    }

    private void OpenSearch_Click(object sender, RoutedEventArgs e) => SearchOverlay.Open();

    private void ToggleStylePopover_Click(object sender, RoutedEventArgs e)
    {
        StylePopover.Visibility = StylePopover.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
        if (StylePopover.Visibility == Visibility.Visible)
        {
            SyncStyleControls();
            MacMotion.AnimateViewAppear(StylePopover);
        }
    }

    private void CloseStylePopover_Click(object sender, RoutedEventArgs e) => StylePopover.Visibility = Visibility.Collapsed;

    private void ApplyPreset(AppTheme theme, double defaultBlur)
    {
        _settings.Current.Theme = theme;
        _settings.Current.WallpaperBlurRadius = defaultBlur;
        ThemeService.ApplyTheme(theme);
        _settings.Save();
        SyncStyleControls();
    }

    private void PresetGrain_Click(object sender, RoutedEventArgs e) => ApplyPreset(AppTheme.FrostedGrain, 10);
    private void PresetLiquid_Click(object sender, RoutedEventArgs e) => ApplyPreset(AppTheme.LiquidGlass, 4);
    private void PresetDark_Click(object sender, RoutedEventArgs e) => ApplyPreset(AppTheme.ReelDark, 0);

    private void DimmerSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_initializingSliders) return;
        double op = Math.Round(e.NewValue) / 100.0;
        _settings.Current.WallpaperOverlayOpacity = op;
        DimmerValText.Text = $"{(int)Math.Round(e.NewValue)}%";
        ApplyDimmer(op);
        _settings.Save();
    }

    private void BlurSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_initializingSliders) return;
        double r = Math.Round(e.NewValue);
        _settings.Current.WallpaperBlurRadius = r;
        BlurValText.Text = $"{(int)r}";
        ApplyBlur(r);
        _settings.Save();
    }

    private void TabClean_Click(object sender, RoutedEventArgs e) => SwitchTab("Clean");
    private void TabToday_Click(object sender, RoutedEventArgs e) => SwitchTab("Today");
    private void TabWeek_Click(object sender, RoutedEventArgs e) => SwitchTab("Week");
    private void Tab2027_Click(object sender, RoutedEventArgs e) => SwitchTab("2027");
    private void TabNotes_Click(object sender, RoutedEventArgs e) => SwitchTab("Notes");
    private void ModeToggleBtn_Click(object sender, RoutedEventArgs e) => ToggleInteractiveMode();
    private void ResetLayoutBtn_Click(object sender, RoutedEventArgs e) => _todayView?.ResetLayout();
    private void ClearWallpaperBtn_Click(object sender, RoutedEventArgs e) => ClearWallpaper(save: true);

    private void PickVideoBtn_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Choose a live video or image wallpaper",
            Filter = "Wallpapers (*.mp4;*.webm;*.wmv;*.mov;*.jpg;*.jpeg;*.png)|*.mp4;*.webm;*.wmv;*.mov;*.jpg;*.jpeg;*.png|All Files (*.*)|*.*"
        };
        if (dlg.ShowDialog() == true)
        {
            _settings.Current.WallpaperVideoPath = dlg.FileName;
            _settings.Save();
            LoadWallpaperFromSettings();
        }
    }
}
