using System.Diagnostics;
using System.Windows;
using Notch2027.Models;
using Notch2027.Services;

namespace Notch2027.Controls;

public partial class SettingsPanel : System.Windows.Controls.UserControl
{
    private readonly SettingsService _settings;

    private static readonly (string Key, string Label)[] AllFeatures =
    {
        ("Media", "Media"),
        ("Clock", "Clock"),
        ("Focus", "Focus"),
        ("Volume", "Audio/Bright"),
        ("Clipboard", "Clipboard"),
        ("Shelf", "File Shelf"),
        ("Stats", "Sys Stats"),
        ("Launcher", "Launcher"),
        ("Notifs", "Notifs"),
        ("Weather", "Weather")
    };

    public SettingsPanel(SettingsService settings)
    {
        InitializeComponent();
        _settings = settings;
        BuildFeatureToggles();
        SyncUI();
    }

    private void BuildFeatureToggles()
    {
        FeatureTogglesGrid.Children.Clear();
        foreach (var (key, label) in AllFeatures)
        {
            var cb = new System.Windows.Controls.CheckBox
            {
                Content = label,
                Style = (Style)FindResource("ToggleSwitchStyle"),
                FontSize = 11,
                Margin = new Thickness(0, 0, 10, 6),
                IsChecked = _settings.Current.IsFeatureEnabled(key),
                Tag = key
            };
            cb.Click += FeatureToggle_Click;
            FeatureTogglesGrid.Children.Add(cb);
        }
    }

    private void SyncUI()
    {
        DesktopLayerCheck.IsChecked = _settings.Current.ShowDesktopLayer;
        BottomDockCheck.IsChecked = _settings.Current.ShowBottomDock;
        HideTaskbarCheck.IsChecked = _settings.Current.HideWindowsTaskbar;
        AutoPauseCheck.IsChecked = _settings.Current.AutoPauseWallpaper;
        AutoHidePillCheck.IsChecked = _settings.Current.AutoHideNotchPill;
        GameModeCheck.IsChecked = _settings.Current.GameModeAutoHide;
        StartupCheck.IsChecked = _settings.Current.StartWithWindows;

        var activeBg = (System.Windows.Media.Brush)FindResource("NavActiveBackgroundBrush");
        var normalBg = (System.Windows.Media.Brush)FindResource("HoverBackgroundBrush");

        FrostedGrainBtn.Background = _settings.Current.Theme == AppTheme.FrostedGrain ? activeBg : normalBg;
        ReelDarkBtn.Background = _settings.Current.Theme == AppTheme.ReelDark ? activeBg : normalBg;
        LiquidGlassBtn.Background = _settings.Current.Theme == AppTheme.LiquidGlass ? activeBg : normalBg;

        using var proc = Process.GetCurrentProcess();
        var mb = proc.PrivateMemorySize64 / (1024.0 * 1024.0);
        RamText.Text = $"{mb:F1} MB";
    }

    private void FrostedGrainBtn_Click(object sender, RoutedEventArgs e)
    {
        _settings.Current.Theme = AppTheme.FrostedGrain;
        ThemeService.ApplyTheme(AppTheme.FrostedGrain);
        _settings.Save();
        SyncUI();
    }

    private void ReelDarkBtn_Click(object sender, RoutedEventArgs e)
    {
        _settings.Current.Theme = AppTheme.ReelDark;
        ThemeService.ApplyTheme(AppTheme.ReelDark);
        _settings.Save();
        SyncUI();
    }

    private void LiquidGlassBtn_Click(object sender, RoutedEventArgs e)
    {
        _settings.Current.Theme = AppTheme.LiquidGlass;
        ThemeService.ApplyTheme(AppTheme.LiquidGlass);
        _settings.Save();
        SyncUI();
    }

    private void DesktopLayerCheck_Click(object sender, RoutedEventArgs e)
    {
        _settings.Current.ShowDesktopLayer = DesktopLayerCheck.IsChecked == true;
        _settings.Save();
    }

    private void BottomDockCheck_Click(object sender, RoutedEventArgs e)
    {
        _settings.Current.ShowBottomDock = BottomDockCheck.IsChecked == true;
        _settings.Save();
    }

    private void HideTaskbarCheck_Click(object sender, RoutedEventArgs e)
    {
        _settings.Current.HideWindowsTaskbar = HideTaskbarCheck.IsChecked == true;
        _settings.Save();
    }

    private void AutoPauseCheck_Click(object sender, RoutedEventArgs e)
    {
        _settings.Current.AutoPauseWallpaper = AutoPauseCheck.IsChecked == true;
        _settings.Save();
    }

    private void AutoHidePillCheck_Click(object sender, RoutedEventArgs e)
    {
        _settings.Current.AutoHideNotchPill = AutoHidePillCheck.IsChecked == true;
        _settings.Save();
    }

    private void GameModeCheck_Click(object sender, RoutedEventArgs e)
    {
        _settings.Current.GameModeAutoHide = GameModeCheck.IsChecked == true;
        _settings.Save();
    }

    private void StartupCheck_Click(object sender, RoutedEventArgs e)
    {
        bool enabled = StartupCheck.IsChecked == true;
        _settings.Current.StartWithWindows = enabled;
        StartupService.SetStartWithWindows(enabled);
        _settings.Save();
    }

    private void FeatureToggle_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.CheckBox cb && cb.Tag is string key)
        {
            _settings.Current.EnabledFeatures[key] = cb.IsChecked == true;
            _settings.Save();
        }
    }
}
