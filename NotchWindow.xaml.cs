using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using Notch2027.Controls;
using Notch2027.Models;
using Notch2027.Services;

namespace Notch2027;

public partial class NotchWindow : Window
{
    private const double CollapsedWidth = 206;
    private const double CollapsedHeight = 32;
    private const double TuckedWidth = 112;
    private const double TuckedHeight = 7;
    private const double ExpandedWidth = 576;
    private const double ExpandedHeight = 248;
    private const int HotkeyIdPlanner = 9001;

    private readonly SettingsService _settings;
    private readonly MediaService _media;
    private readonly FocusTimerService _focus;
    private readonly ClipboardHistoryService _clipboard;
    private readonly WeatherService _weather;
    private readonly Action _togglePlannerAction;
    private readonly Action _desktopVisibilityChanged;

    private readonly DispatcherTimer _collapseTimer;
    private readonly DispatcherTimer _panelReleaseTimer;
    private readonly DispatcherTimer _pillClockTimer;
    private readonly DispatcherTimer _fullscreenTimer;
    private readonly DispatcherTimer _topEdgeHoverTimer;

    private readonly Dictionary<string, System.Windows.Controls.UserControl> _panelCache = new();
    private List<(string Key, string IconKey, string Label)> _enabledTabs = new();

    private HwndSource? _hwndSource;
    private bool _isExpanded;
    public bool IsExpanded => _isExpanded;
    private bool _isPinned;
    private bool _hiddenByFullscreen;
    private string _activeTab = "Media";
    private DateTime _lastScrollSwitch = DateTime.MinValue;

    private static readonly (string Key, string IconKey, string Label)[] FeatureDefs =
    {
        ("Media", "IconMusic", "Now Playing"),
        ("Clock", "IconClock", "Clock & 2027"),
        ("Focus", "IconFocus", "Focus Timer"),
        ("Volume", "IconVolume", "Audio & Display"),
        ("Clipboard", "IconClipboard", "Clipboard"),
        ("Shelf", "IconShelf", "File Shelf"),
        ("Stats", "IconStats", "System Stats"),
        ("Launcher", "IconApps", "Quick Apps"),
        ("Notifs", "IconBell", "Notifications"),
        ("Weather", "IconSun", "Weather")
    };

    public NotchWindow(
        SettingsService settings,
        MediaService media,
        FocusTimerService focus,
        ClipboardHistoryService clipboard,
        WeatherService weather,
        Action togglePlannerAction,
        Action desktopVisibilityChanged)
    {
        InitializeComponent();
        _settings = settings;
        _media = media;
        _focus = focus;
        _clipboard = clipboard;
        _weather = weather;
        _togglePlannerAction = togglePlannerAction;
        _desktopVisibilityChanged = desktopVisibilityChanged;

        _collapseTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(380) };
        _collapseTimer.Tick += (_, _) =>
        {
            _collapseTimer.Stop();
            if (!_isPinned && !NotchShell.IsMouseOver) Collapse();
        };

        // Release Dynamic Island panel visual trees 3s after collapse to keep idle RAM tiny
        _panelReleaseTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(3) };
        _panelReleaseTimer.Tick += (_, _) =>
        {
            _panelReleaseTimer.Stop();
            if (!_isExpanded)
            {
                PanelHost.Content = null;
                _panelCache.Clear();
                MemoryOptimizerService.RequestTrim(500);
            }
        };

        _pillClockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _pillClockTimer.Tick += (_, _) => UpdatePillSummary();
        _pillClockTimer.Start();

        _fullscreenTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1500) };
        _fullscreenTimer.Tick += CheckFullscreen;
        _fullscreenTimer.Start();

        // Top-edge hover detector: reliably reveals the full Dynamic Island over Chrome & all apps
        _topEdgeHoverTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
        _topEdgeHoverTimer.Tick += CheckTopEdgeHover;
        _topEdgeHoverTimer.Start();

        _media.StateChanged += _ => UpdatePillSummary();
        _focus.Tick += UpdatePillSummary;
        _settings.SettingsChanged += OnSettingsChanged;

        SourceInitialized += (_, _) =>
        {
            Win32Helper.MakeToolWindow(this);
            PositionTopCenter();
            _clipboard.Attach(this);

            var hwnd = new WindowInteropHelper(this).Handle;
            _hwndSource = HwndSource.FromHwnd(hwnd);
            _hwndSource?.AddHook(WndProc);
            Win32Helper.RegisterHotKey(hwnd, HotkeyIdPlanner, Win32Helper.MOD_WIN | Win32Helper.MOD_ALT, Win32Helper.VK_D);
        };

        Closed += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero)
                Win32Helper.UnregisterHotKey(hwnd, HotkeyIdPlanner);
            _hwndSource?.RemoveHook(WndProc);
        };

        Loaded += (_, _) =>
        {
            _activeTab = _settings.Current.ActiveTab;
            RebuildNavDots();
            UpdatePillSummary();
            ApplyCollapsedVisualState(animate: false);
        };
    }

    private void CheckTopEdgeHover(object? sender, EventArgs e)
    {
        if (_isExpanded || _hiddenByFullscreen || !IsVisible) return;

        var pt = Win32Helper.GetCursorPosition();
        var source = PresentationSource.FromVisual(this);
        double dpiX = source?.CompositionTarget?.TransformToDevice.M11 ?? 1.0;
        double screenPxWidth = SystemParameters.PrimaryScreenWidth * dpiX;
        double center = screenPxWidth / 2.0;
        double halfBand = 160 * dpiX;

        if (pt.Y <= 12 && pt.X >= center - halfBand && pt.X <= center + halfBand)
        {
            Win32Helper.EnsureTopmost(this);
            Expand();
        }
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == Win32Helper.WM_HOTKEY && wParam.ToInt32() == HotkeyIdPlanner)
        {
            _togglePlannerAction();
            handled = true;
        }
        return IntPtr.Zero;
    }

    private void PositionTopCenter()
    {
        var screenWidth = SystemParameters.PrimaryScreenWidth;
        Left = (screenWidth - Width) / 2.0;
        Top = 0;
    }

    private void CheckFullscreen(object? sender, EventArgs e)
    {
        if (!_settings.Current.GameModeAutoHide)
        {
            if (_hiddenByFullscreen)
            {
                _hiddenByFullscreen = false;
                Show();
                Win32Helper.EnsureTopmost(this);
            }
            return;
        }

        var hwnd = new WindowInteropHelper(this).Handle;
        bool isFs = Win32Helper.IsFullscreenAppActive(hwnd);
        if (isFs && !_hiddenByFullscreen)
        {
            _hiddenByFullscreen = true;
            Collapse();
            Hide();
        }
        else if (!isFs && _hiddenByFullscreen)
        {
            _hiddenByFullscreen = false;
            Show();
            Win32Helper.EnsureTopmost(this);
        }
    }

    private void UpdatePillSummary()
    {
        // Skip all UI mutations when tucked or expanded (zero dirty D3D frames when idle!)
        if (_isExpanded || CollapsedView.Visibility != Visibility.Visible) return;

        var nowText = DateTime.Now.ToString("HH:mm");
        if (PillClockText.Text != nowText)
            PillClockText.Text = nowText;

        string status;
        string brushKey;
        if (_focus.IsRunning)
        {
            status = $"{_focus.ModeLabel} · {_focus.FormattedRemaining}";
            brushKey = "GoldBrush";
        }
        else if (_media.CurrentState.HasSession && _media.CurrentState.IsPlaying)
        {
            status = _media.CurrentState.Title;
            brushKey = "SuccessBrush";
        }
        else
        {
            status = "Notch";
            brushKey = "AccentBrush";
        }

        if (PillStatusText.Text != status)
        {
            PillStatusText.Text = status;
            PillDot.Fill = (System.Windows.Media.Brush)FindResource(brushKey);
        }
    }

    private void OnSettingsChanged()
    {
        foreach (var key in _panelCache.Keys.ToList())
        {
            if (key != "Settings" && !_settings.Current.IsFeatureEnabled(key))
                _panelCache.Remove(key);
        }

        RebuildNavDots();
        if (!_isExpanded) ApplyCollapsedVisualState(animate: true);
        _desktopVisibilityChanged();
    }

    private void RebuildNavDots()
    {
        _enabledTabs = FeatureDefs.Where(f => _settings.Current.IsFeatureEnabled(f.Key)).ToList();

        if (_activeTab != "Settings" && !_enabledTabs.Any(t => t.Key == _activeTab))
        {
            _activeTab = _enabledTabs.FirstOrDefault().Key ?? "Settings";
        }

        RenderDotsAndHeader();
        if (_isExpanded) LoadPanel(_activeTab);
    }

    private void RenderDotsAndHeader()
    {
        NavDotsPanel.Children.Clear();
        var accent = (System.Windows.Media.Brush)FindResource("AccentBrush");
        var gold = (System.Windows.Media.Brush)FindResource("GoldBrush");
        var muted = new SolidColorBrush(System.Windows.Media.Color.FromArgb(85, 255, 255, 255));

        foreach (var (key, iconKey, label) in _enabledTabs)
        {
            bool active = key == _activeTab;
            var dot = new Border
            {
                Width = active ? 20 : 6,
                Height = 6,
                CornerRadius = new CornerRadius(3),
                Margin = new Thickness(3, 0, 3, 0),
                Background = active ? accent : muted,
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = label
            };
            dot.MouseLeftButtonUp += (_, _) => SelectTab(key);
            NavDotsPanel.Children.Add(dot);
        }

        if (_activeTab == "Settings")
        {
            ActiveModuleTitle.Text = "Settings";
            ActiveModuleIcon.Data = (Geometry)FindResource("IconGear");
            ActiveModuleIcon.Stroke = gold;
        }
        else
        {
            var meta = FeatureDefs.FirstOrDefault(f => f.Key == _activeTab);
            ActiveModuleTitle.Text = string.IsNullOrEmpty(meta.Label) ? _activeTab : meta.Label;
            if (!string.IsNullOrEmpty(meta.IconKey))
                ActiveModuleIcon.Data = (Geometry)FindResource(meta.IconKey);
            ActiveModuleIcon.Stroke = accent;
        }

        var activeBg = (System.Windows.Media.Brush)FindResource("NavActiveBackgroundBrush");
        SettingsBtn.Background = _activeTab == "Settings" ? activeBg : System.Windows.Media.Brushes.Transparent;
    }

    private void SelectTab(string key)
    {
        _activeTab = key;
        if (key != "Settings")
            _settings.Current.ActiveTab = key;
        RenderDotsAndHeader();
        LoadPanel(key);
    }

    private void CycleTab(int delta)
    {
        if (_enabledTabs.Count <= 1) return;
        int idx = _enabledTabs.FindIndex(t => t.Key == _activeTab);
        if (idx < 0) idx = 0;
        int next = (idx + delta + _enabledTabs.Count) % _enabledTabs.Count;
        SelectTab(_enabledTabs[next].Key);
    }

    private void PrevTab_Click(object sender, RoutedEventArgs e) => CycleTab(-1);
    private void NextTab_Click(object sender, RoutedEventArgs e) => CycleTab(+1);

    private void NotchShell_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (!_isExpanded || _enabledTabs.Count <= 1) return;
        if ((DateTime.Now - _lastScrollSwitch).TotalMilliseconds < 140) return;

        if (_activeTab == "Settings") return;

        _lastScrollSwitch = DateTime.Now;
        CycleTab(e.Delta < 0 ? +1 : -1);
        e.Handled = true;
    }

    private void LoadPanel(string key)
    {
        if (!_panelCache.TryGetValue(key, out var panel))
        {
            panel = key switch
            {
                "Media" => new MediaPanel(_media),
                "Clock" => new ClockPanel(_settings),
                "Focus" => new FocusPanel(_focus),
                "Volume" => new VolumePanel(),
                "Clipboard" => new ClipboardPanel(_clipboard),
                "Shelf" => new ShelfPanel(_settings),
                "Stats" => new StatsPanel(),
                "Launcher" => new LauncherPanel(_settings),
                "Notifs" => new NotifsPanel(_settings, _focus),
                "Weather" => new WeatherPanel(_settings, _weather),
                "Settings" => new SettingsPanel(_settings),
                _ => new MediaPanel(_media)
            };
            _panelCache[key] = panel;
        }
        else if (key == "Settings")
        {
            panel = new SettingsPanel(_settings);
            _panelCache[key] = panel;
        }

        PanelHost.Content = panel;
    }

    public void ExpandToSettings()
    {
        Show();
        Win32Helper.EnsureTopmost(this);
        _isPinned = true;
        UpdatePinVisual();
        Expand();
        SelectTab("Settings");
    }

    public void ToggleVisibility()
    {
        if (IsVisible) Hide();
        else { Show(); Win32Helper.EnsureTopmost(this); }
    }

    private void Expand()
    {
        if (_isExpanded) return;
        _isExpanded = true;
        _collapseTimer.Stop();
        _panelReleaseTimer.Stop();

        Win32Helper.EnsureTopmost(this);
        LoadPanel(_activeTab);
        CollapsedView.Visibility = Visibility.Collapsed;
        TuckedIndicator.Visibility = Visibility.Collapsed;
        ExpandedView.Visibility = Visibility.Visible;
        NotchShell.CornerRadius = new CornerRadius(26);

        var springEase = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.24 };
        var smoothEase = new QuinticEase { EasingMode = EasingMode.EaseOut };
        var duration = TimeSpan.FromMilliseconds(260);

        NotchShell.BeginAnimation(WidthProperty, new DoubleAnimation(ExpandedWidth, duration) { EasingFunction = springEase });
        NotchShell.BeginAnimation(HeightProperty, new DoubleAnimation(ExpandedHeight, duration) { EasingFunction = springEase });
        ExpandedView.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200)) { EasingFunction = smoothEase });
        ExpandedSlide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-8, 0, TimeSpan.FromMilliseconds(220)) { EasingFunction = smoothEase });
    }

    private void Collapse()
    {
        if (!_isExpanded) return;
        _isExpanded = false;

        ExpandedView.Visibility = Visibility.Collapsed;
        ApplyCollapsedVisualState(animate: true);
        _panelReleaseTimer.Stop();
        _panelReleaseTimer.Start();
    }

    private void ApplyCollapsedVisualState(bool animate)
    {
        bool tuck = _settings.Current.AutoHideNotchPill;
        double targetW = tuck ? TuckedWidth : CollapsedWidth;
        double targetH = tuck ? TuckedHeight : CollapsedHeight;
        NotchShell.CornerRadius = new CornerRadius(tuck ? 4 : 17);

        CollapsedView.Visibility = tuck ? Visibility.Collapsed : Visibility.Visible;
        TuckedIndicator.Visibility = tuck ? Visibility.Visible : Visibility.Collapsed;

        if (!animate)
        {
            NotchShell.BeginAnimation(WidthProperty, null);
            NotchShell.BeginAnimation(HeightProperty, null);
            NotchShell.Width = targetW;
            NotchShell.Height = targetH;
            return;
        }

        var ease = new QuinticEase { EasingMode = EasingMode.EaseOut };
        var duration = TimeSpan.FromMilliseconds(220);
        NotchShell.BeginAnimation(WidthProperty, new DoubleAnimation(targetW, duration) { EasingFunction = ease });
        NotchShell.BeginAnimation(HeightProperty, new DoubleAnimation(targetH, duration) { EasingFunction = ease });
    }

    private void NotchShell_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
    {
        _collapseTimer.Stop();
        Expand();
    }

    private void NotchShell_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_isPinned)
        {
            _collapseTimer.Stop();
            _collapseTimer.Start();
        }
    }

    private void NotchShell_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (!_isExpanded) Expand();
    }

    private void PinBtn_Click(object sender, RoutedEventArgs e)
    {
        _isPinned = !_isPinned;
        UpdatePinVisual();
    }

    private void UpdatePinVisual()
    {
        PinIconPath.Stroke = _isPinned
            ? (System.Windows.Media.Brush)FindResource("GoldBrush")
            : (System.Windows.Media.Brush)FindResource("TextSecondaryBrush");
    }

    private void PlannerQuickBtn_Click(object sender, RoutedEventArgs e) => _togglePlannerAction();
    private void SettingsBtn_Click(object sender, RoutedEventArgs e) => SelectTab("Settings");

    private void ThemeQuickBtn_Click(object sender, RoutedEventArgs e)
    {
        var next = _settings.Current.Theme switch
        {
            AppTheme.FrostedGrain => AppTheme.LiquidGlass,
            AppTheme.LiquidGlass => AppTheme.ReelDark,
            _ => AppTheme.FrostedGrain
        };
        _settings.Current.Theme = next;
        ThemeService.ApplyTheme(next);
        _settings.Save();
    }
}
