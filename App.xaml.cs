using System.Diagnostics;
using System.Windows;
using System.Windows.Interop;
using Notch2027.Models;
using Notch2027.Services;

namespace Notch2027;

public partial class App : System.Windows.Application
{
    private SettingsService? _settings;
    private PlannerDbService? _plannerDb;
    private MediaService? _media;
    private FocusTimerService? _focus;
    private ClipboardHistoryService? _clipboard;
    private WeatherService? _weather;
    private TrayService? _tray;
    private DesktopWindow? _desktopWindow;
    private DockWindow? _dockWindow;
    private NotchWindow? _notchWindow;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += (_, args) =>
        {
            args.Handled = true;
        };

        _settings = new SettingsService();
        ThemeService.ApplyTheme(_settings.Current.Theme);
        StartupService.SetStartWithWindows(_settings.Current.StartWithWindows);

        _plannerDb = new PlannerDbService();
        _media = new MediaService();
        _focus = new FocusTimerService();
        _clipboard = new ClipboardHistoryService();
        _weather = new WeatherService();

        _desktopWindow = new DesktopWindow(_settings, _plannerDb, _media, _weather);
        if (_settings.Current.ShowDesktopLayer)
            _desktopWindow.Show();

        _dockWindow = new DockWindow(_settings);
        if (_settings.Current.ShowBottomDock)
            _dockWindow.Show();

        _notchWindow = new NotchWindow(
            _settings,
            _media,
            _focus,
            _clipboard,
            _weather,
            togglePlannerAction: () =>
            {
                if (_desktopWindow == null) return;
                if (!_desktopWindow.IsVisible) _desktopWindow.Show();
                _desktopWindow.ToggleInteractiveMode();
            },
            desktopVisibilityChanged: () =>
            {
                if (_settings == null) return;
                if (_desktopWindow != null)
                {
                    if (_settings.Current.ShowDesktopLayer)
                    {
                        if (!_desktopWindow.IsVisible)
                        {
                            _desktopWindow.Show();
                            _desktopWindow.SendToDesktopLayer();
                        }
                    }
                    else _desktopWindow.Hide();
                }

                if (_dockWindow != null)
                {
                    if (_settings.Current.ShowBottomDock)
                    {
                        if (!_dockWindow.IsVisible) _dockWindow.Show();
                    }
                    else _dockWindow.Hide();
                }
            });

        _notchWindow.Show();
        _desktopWindow.SetOverlayHandles(
            new WindowInteropHelper(_notchWindow).Handle,
            new WindowInteropHelper(_dockWindow).Handle);

        _tray = new TrayService();
        _tray.ToggleNotchRequested += () => _notchWindow.ToggleVisibility();
        _tray.TogglePlannerRequested += () => _desktopWindow.ToggleInteractiveMode();
        _tray.SwitchThemeRequested += () =>
        {
            var next = _settings.Current.Theme == AppTheme.ReelDark
                ? AppTheme.LiquidGlass
                : AppTheme.ReelDark;
            _settings.Current.Theme = next;
            ThemeService.ApplyTheme(next);
            _settings.Save();
        };
        _tray.OpenSettingsRequested += () => _notchWindow.ExpandToSettings();
        _tray.ExitRequested += () => Shutdown();

        await _media.InitializeAsync();

        await Task.Delay(1500);
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Optimized, blocking: false);
        Win32Helper.EmptyWorkingSet(Process.GetCurrentProcess().Handle);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        _clipboard?.Dispose();
        _media?.Dispose();
        base.OnExit(e);
    }
}
