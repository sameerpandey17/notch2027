using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Notch2027.Services;

namespace Notch2027;

public partial class DockWindow : Window
{
    private readonly SettingsService _settings;
    private readonly DispatcherTimer _refreshTimer;
    private readonly DispatcherTimer _autoHideTimer;
    private DateTime _lastHoverOrEdgeUtc = DateTime.MinValue;
    private bool _autoHidden;
    private string _lastAppsSignature = string.Empty;

    public DockWindow(SettingsService settings)
    {
        InitializeComponent();
        _settings = settings;

        _refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(2000) };
        _refreshTimer.Tick += (_, _) =>
        {
            if (IsVisible) RefreshDock();
            else if (_settings.Current.ShowBottomDock && _settings.Current.HideWindowsTaskbar)
                Win32Helper.SetWindowsTaskbarVisible(false);
        };

        // Fast 80ms bottom-edge & active-app watcher for responsive macOS Dock auto-hide
        _autoHideTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(80) };
        _autoHideTimer.Tick += (_, _) => CheckResponsiveAutoHide();

        SourceInitialized += (_, _) =>
        {
            Win32Helper.MakeToolWindow(this);
            Win32Helper.EnableWin11Acrylic(this);
            PositionBottomCenter();
        };

        Loaded += (_, _) =>
        {
            RefreshDock();
            _refreshTimer.Start();
            _autoHideTimer.Start();
        };
    }

    private void PositionBottomCenter()
    {
        double screenW = SystemParameters.PrimaryScreenWidth;
        double screenH = SystemParameters.PrimaryScreenHeight;
        Left = Math.Round((screenW - ActualWidth) / 2.0);
        Top = Math.Round(screenH - Height - 2); // Hugs 2px above bottom edge!
    }

    private void DockWindow_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        PositionBottomCenter();
    }

    private void CheckResponsiveAutoHide()
    {
        if (!_settings.Current.ShowBottomDock)
        {
            if (IsVisible) Hide();
            return;
        }

        // Hide unconditionally during true borderless fullscreen games/videos
        if (_settings.Current.GameModeAutoHide)
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            if (Win32Helper.IsFullscreenAppActive(hwnd))
            {
                if (IsVisible) { _autoHidden = true; Hide(); }
                return;
            }
        }

        // Convert cursor Y to logical DIPs
        var pt = Win32Helper.GetCursorPosition();
        var src = PresentationSource.FromVisual(this);
        double dpiY = src?.CompositionTarget?.TransformToDevice.M22 ?? 1.0;
        double cursorDipY = pt.Y / dpiY;
        double screenH = SystemParameters.PrimaryScreenHeight;

        bool atBottomEdge = cursorDipY >= screenH - 5;
        bool hoveringDock = IsVisible && cursorDipY >= screenH - Height - 8 &&
                            (pt.X / (src?.CompositionTarget?.TransformToDevice.M11 ?? 1.0)) >= Left - 16 &&
                            (pt.X / (src?.CompositionTarget?.TransformToDevice.M11 ?? 1.0)) <= Left + ActualWidth + 16;

        if (atBottomEdge || hoveringDock)
        {
            _lastHoverOrEdgeUtc = DateTime.UtcNow;
        }

        bool anotherAppActive = Win32Helper.IsAnotherAppInForeground();

        if (!anotherAppActive)
        {
            // User is on Desktop / Notch2027 -> always show the Dock!
            if (!IsVisible || _autoHidden)
            {
                _autoHidden = false;
                RefreshDock();
                Show();
                PositionBottomCenter();
                Win32Helper.EnsureTopmost(this);
            }
        }
        else
        {
            // User is inside another app (Chrome, Task Manager, VS Code):
            // Reveal immediately when cursor hits bottom edge; auto-hide 420ms after cursor leaves!
            bool shouldShow = (DateTime.UtcNow - _lastHoverOrEdgeUtc).TotalMilliseconds < 420;
            if (shouldShow)
            {
                if (!IsVisible || _autoHidden)
                {
                    _autoHidden = false;
                    RefreshDock();
                    Show();
                    PositionBottomCenter();
                    Win32Helper.EnsureTopmost(this);
                }
            }
            else if (IsVisible)
            {
                _autoHidden = true;
                Hide();
            }
        }
    }

    private void RefreshDock()
    {
        if (!_settings.Current.ShowBottomDock) return;

        if (_settings.Current.HideWindowsTaskbar)
        {
            Win32Helper.SetWindowsTaskbarVisible(false);
        }

        DockClockText.Text = DateTime.Now.ToString("HH:mm");
        var (pct, _) = Win32Helper.GetBatteryStatus();
        DockBatteryText.Text = $"{pct}%";

        var apps = OpenAppsService.GetOpenWindows();
        var sig = string.Join("|", apps.Select(a => $"{a.Hwnd}:{a.IsActive}"));
        if (sig == _lastAppsSignature) return;
        _lastAppsSignature = sig;

        OpenAppsPanel.Children.Clear();
        var dockBtnStyle = (Style)FindResource("DockAppButtonStyle");

        foreach (var app in apps)
        {
            var target = app;
            var stack = new StackPanel { HorizontalAlignment = System.Windows.HorizontalAlignment.Center };

            var img = new System.Windows.Controls.Image
            {
                Source = target.Icon,
                Width = 22,
                Height = 22
            };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            stack.Children.Add(img);

            stack.Children.Add(new Ellipse
            {
                Width = target.IsActive ? 10 : 3.5,
                Height = 3,
                Margin = new Thickness(0, 2.5, 0, 0),
                Fill = target.IsActive
                    ? (System.Windows.Media.Brush)FindResource("AccentBrush")
                    : new SolidColorBrush(System.Windows.Media.Color.FromArgb(165, 255, 255, 255))
            });

            var btn = new System.Windows.Controls.Button
            {
                Style = dockBtnStyle,
                ToolTip = target.Title,
                Content = stack
            };
            btn.Click += (_, _) => OpenAppsService.ToggleFocusOrMinimize(target.Hwnd);
            OpenAppsPanel.Children.Add(btn);
        }
    }

    private void ShowDesktop_Click(object sender, RoutedEventArgs e) => OpenAppsService.SendWinKeyCombo(0x44);

    private void Wifi_Click(object sender, RoutedEventArgs e)
    {
        try { Process.Start(new ProcessStartInfo("ms-settings:network-wifi") { UseShellExecute = true }); } catch { }
    }

    private void Bluetooth_Click(object sender, RoutedEventArgs e)
    {
        try { Process.Start(new ProcessStartInfo("ms-settings:bluetooth") { UseShellExecute = true }); } catch { }
    }

    private void QuickSettings_Click(object sender, RoutedEventArgs e) => OpenAppsService.SendWinKeyCombo(0x41);
}
