namespace Notch2027.Models;

public enum AppTheme
{
    ReelDark,
    LiquidGlass,
    FrostedGrain
}

public class QuickEvent
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Title { get; set; } = string.Empty;
    public string TimeLabel { get; set; } = string.Empty;
}

public class LauncherApp
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = string.Empty;
    public string Target { get; set; } = string.Empty;
    public string Icon { get; set; } = "◆";
}

public class AppSettings
{
    public AppTheme Theme { get; set; } = AppTheme.FrostedGrain;
    public bool GameModeAutoHide { get; set; } = true;
    public bool AutoHideNotchPill { get; set; } = false;
    public bool StartWithWindows { get; set; } = true;
    public string ActiveTab { get; set; } = "Media";
    public string WeatherCity { get; set; } = "New Delhi";
    public string WallpaperVideoPath { get; set; } = string.Empty;
    public double WallpaperOverlayOpacity { get; set; } = 0.22;
    public double WallpaperBlurRadius { get; set; } = 10.0;
    public bool SidebarCollapsed { get; set; } = false;
    public bool ShowDesktopLayer { get; set; } = true;
    public bool AutoPauseWallpaper { get; set; } = true;
    public bool ShowBottomDock { get; set; } = true;
    public bool HideWindowsTaskbar { get; set; } = true;

    // Crash-proof persistent focus timer state
    public DateTime? FocusEndUtc { get; set; }
    public int FocusRemainingSeconds { get; set; } = 1500;
    public int FocusTotalSeconds { get; set; } = 1500;
    public string FocusModeLabel { get; set; } = "DEEP WORK";

    // Clean Mode Apple WidgetKit visibility toggles
    public Dictionary<string, bool> CleanWidgets { get; set; } = new()
    {
        ["ClockDate"] = true,
        ["Weather"] = true,
        ["Calendar"] = true,
        ["FocusDial"] = true,
        ["Hydration"] = true,
        ["QuickNote"] = true,
        ["Reminders"] = true,
        ["NowPlaying"] = true,
        ["SystemRings"] = true
    };

    // Feature toggles for the notch navbar
    public Dictionary<string, bool> EnabledFeatures { get; set; } = new()
    {
        ["Media"] = true,
        ["Clock"] = true,
        ["Focus"] = true,
        ["Volume"] = true,
        ["Clipboard"] = true,
        ["Shelf"] = true,
        ["Stats"] = true,
        ["Launcher"] = true,
        ["Notifs"] = true,
        ["Weather"] = true
    };

    public List<QuickEvent> UpcomingEvents { get; set; } = new()
    {
        new QuickEvent { Title = "Deep work session", TimeLabel = "15:30" },
        new QuickEvent { Title = "Evening walk", TimeLabel = "18:00" }
    };

    public List<string> ShelfFiles { get; set; } = new();

    public List<LauncherApp> LauncherApps { get; set; } = new()
    {
        new LauncherApp { Name = "Explorer", Target = "explorer.exe", Icon = "📁" },
        new LauncherApp { Name = "Terminal", Target = "wt.exe", Icon = "⌨" },
        new LauncherApp { Name = "Chrome", Target = "chrome.exe", Icon = "🌐" },
        new LauncherApp { Name = "VS Code", Target = "code", Icon = "⚡" },
        new LauncherApp { Name = "Notepad", Target = "notepad.exe", Icon = "📝" },
        new LauncherApp { Name = "Calculator", Target = "calc.exe", Icon = "🔢" }
    };

    public bool IsFeatureEnabled(string key) =>
        EnabledFeatures.TryGetValue(key, out var enabled) && enabled;
}
