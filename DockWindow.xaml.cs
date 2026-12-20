using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms;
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
    private bool _hiddenByFullscreen;

    public DockWindow(SettingsService settings)
    {
        InitializeComponent();
        _settings = settings;

        _refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1400) };
        _refreshTimer.Tick += (_, _) => RefreshDock();

        SourceInitialized += (_, _) =>
        {
            Win32Helper.MakeToolWindow(this);
            PositionBottomCenter();
        };

        Loaded += (_, _) =>
        {
            RefreshDock();
            _refreshTimer.Start();
        };
    }

    private void PositionBottomCenter()
    {
        double screenW = SystemParameters.PrimaryScreenWidth;
        double screenH = SystemParameters.PrimaryScreenHeight;
        Left = (screenW - ActualWidth) / 2.0;
        Top = screenH - Height - 10;
    }

    private void DockWindow_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        PositionBottomCenter();
    }

    private void RefreshDock()
    {
        if (!_settings.Current.ShowBottomDock)
        {
            if (IsVisible) Hide();
            return;
        }

        // Auto-hide in fullscreen games/videos
        if (_settings.Current.GameModeAutoHide)
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            bool isFs = Win32Helper.IsFullscreenAppActive(hwnd);
            if (isFs && !_hiddenByFullscreen)
            {
                _hiddenByFullscreen = true;
                Hide();
                return;
            }
            if (!isFs && _hiddenByFullscreen)
            {
                _hiddenByFullscreen = false;
                Show();
                Win32Helper.EnsureTopmost(this);
            }
        }

        DockClockText.Text = DateTime.Now.ToString("HH:mm");
        var pwr = SystemInformation.PowerStatus;
        int pct = Math.Min(100, (int)Math.Round(pwr.BatteryLifePercent * 100));
        DockBatteryText.Text = $"{pct}%";

        // Rebuild dynamic open app icons
        var apps = OpenAppsService.GetOpenWindows();
        OpenAppsPanel.Children.Clear();

        foreach (var app in apps)
        {
            var target = app;
            var stack = new StackPanel { HorizontalAlignment = System.Windows.HorizontalAlignment.Center };

            if (target.Icon != null)
            {
                stack.Children.Add(new System.Windows.Controls.Image
                {
                    Source = target.Icon,
                    Width = 22,
                    Height = 22
                });
            }
            else
            {
                stack.Children.Add(new TextBlock
                {
                    Text = target.Title.Length > 0 ? target.Title[..1].ToUpperInvariant() : "A",
                    Foreground = (System.Windows.Media.Brush)FindResource("TextPrimaryBrush"),
                    FontSize = 13,
                    FontWeight = FontWeights.Bold,
                    HorizontalAlignment = System.Windows.HorizontalAlignment.Center
                });
            }

            // macOS running/active indicator dot under icon
            stack.Children.Add(new Ellipse
            {
                Width = target.IsActive ? 10 : 4,
                Height = 3.5,
                Margin = new Thickness(0, 3, 0, 0),
                Fill = target.IsActive
                    ? (System.Windows.Media.Brush)FindResource("AccentBrush")
                    : new SolidColorBrush(System.Windows.Media.Color.FromArgb(140, 255, 255, 255))
            });

            var btn = new System.Windows.Controls.Button
            {
                Style = (Style)FindResource("PillButtonStyle"),
                Padding = new Thickness(7, 4, 7, 3),
                Margin = new Thickness(2, 0, 2, 0),
                ToolTip = target.Title,
                Content = stack
            };
            btn.Click += (_, _) => OpenAppsService.FocusWindow(target.Hwnd);
            OpenAppsPanel.Children.Add(btn);
        }
    }

    private void ShowDesktop_Click(object sender, RoutedEventArgs e)
    {
        OpenAppsService.SendWinKeyCombo(0x44); // Win+D
    }

    private void Wifi_Click(object sender, RoutedEventArgs e)
    {
        try { Process.Start(new ProcessStartInfo("ms-settings:network-wifi") { UseShellExecute = true }); } catch { }
    }

    private void Bluetooth_Click(object sender, RoutedEventArgs e)
    {
        try { Process.Start(new ProcessStartInfo("ms-settings:bluetooth") { UseShellExecute = true }); } catch { }
    }

    private void QuickSettings_Click(object sender, RoutedEventArgs e)
    {
        OpenAppsService.SendWinKeyCombo(0x41); // Win+A (Windows 11 Quick Settings Control Center!)
    }
}
