using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Notch2027.Services;

public record OpenAppWindow(IntPtr Hwnd, string Title, string ExePath, ImageSource? Icon, bool IsActive);

public static class OpenAppsService
{
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int DWMWA_CLOAKED = 14;
    private const int SW_RESTORE = 9;
    private const int SW_MINIMIZE = 6;

    private static readonly Dictionary<string, ImageSource?> IconCache = new(StringComparer.OrdinalIgnoreCase);

    private static readonly HashSet<string> IgnoredProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        "TextInputHost", "SearchHost", "StartMenuExperienceHost", "ShellExperienceHost",
        "LockApp", "SystemSettings", "ApplicationFrameHost", "NVIDIA Overlay", "GameBar"
    };

    private delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);

    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hWnd, int nIndex);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
    [DllImport("user32.dll")] private static extern int GetWindowTextLength(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out int pvAttribute, int cbAttribute);
    [DllImport("user32.dll")] private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

    public static List<OpenAppWindow> GetOpenWindows()
    {
        var seenExes = new Dictionary<string, OpenAppWindow>(StringComparer.OrdinalIgnoreCase);
        var fg = GetForegroundWindow();
        var ownPid = (uint)Environment.ProcessId;

        EnumWindows((hwnd, _) =>
        {
            if (!IsWindowVisible(hwnd)) return true;

            int exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
            if ((exStyle & WS_EX_TOOLWINDOW) != 0) return true;

            if (DwmGetWindowAttribute(hwnd, DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0)
                return true;

            int len = GetWindowTextLength(hwnd);
            if (len <= 0) return true;

            var sb = new StringBuilder(len + 1);
            GetWindowText(hwnd, sb, sb.Capacity);
            var title = sb.ToString().Trim();
            if (string.IsNullOrWhiteSpace(title) || title == "Program Manager") return true;

            GetWindowThreadProcessId(hwnd, out uint pid);
            if (pid == ownPid) return true;

            string exePath = string.Empty;
            string procName = string.Empty;
            try
            {
                using var proc = Process.GetProcessById((int)pid);
                procName = proc.ProcessName;
                if (IgnoredProcesses.Contains(procName)) return true;
                exePath = proc.MainModule?.FileName ?? string.Empty;
            }
            catch
            {
                return true; // Skip inaccessible system/overlay windows (no ugly fallback letters!)
            }

            if (string.IsNullOrWhiteSpace(exePath)) return true;

            var icon = GetCachedIcon(exePath);
            if (icon == null) return true;

            bool isActive = hwnd == fg;
            var key = Path.GetFileName(exePath);

            // Deduplicate per app, preferring the active window
            if (!seenExes.TryGetValue(key, out var existing) || isActive)
            {
                seenExes[key] = new OpenAppWindow(hwnd, title, exePath, icon, isActive);
            }

            return seenExes.Count < 14;
        }, IntPtr.Zero);

        return seenExes.Values.ToList();
    }

    private static ImageSource? GetCachedIcon(string exePath)
    {
        if (IconCache.TryGetValue(exePath, out var cached)) return cached;

        try
        {
            using var ico = Icon.ExtractAssociatedIcon(exePath);
            if (ico != null)
            {
                var src = Imaging.CreateBitmapSourceFromHIcon(
                    ico.Handle,
                    Int32Rect.Empty,
                    BitmapSizeOptions.FromWidthAndHeight(36, 36));
                src.Freeze();
                IconCache[exePath] = src;
                return src;
            }
        }
        catch { }

        IconCache[exePath] = null;
        return null;
    }

    public static void ToggleFocusOrMinimize(IntPtr hwnd)
    {
        var fg = GetForegroundWindow();
        if (hwnd == fg && !IsIconic(hwnd))
        {
            ShowWindow(hwnd, SW_MINIMIZE);
            return;
        }

        if (IsIconic(hwnd)) ShowWindow(hwnd, SW_RESTORE);
        SetForegroundWindow(hwnd);
    }

    public static void SendWinKeyCombo(byte vk)
    {
        const byte VK_LWIN = 0x5B;
        const uint KEYEVENTF_KEYUP = 0x0002;
        keybd_event(VK_LWIN, 0, 0, UIntPtr.Zero);
        keybd_event(vk, 0, 0, UIntPtr.Zero);
        keybd_event(vk, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
        keybd_event(VK_LWIN, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
    }
}
