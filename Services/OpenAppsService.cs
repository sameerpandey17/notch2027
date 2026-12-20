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
    private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

    private static readonly Dictionary<string, ImageSource?> IconCache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<uint, string> PidPathCache = new();
    private static DateTime _lastPidCacheClear = DateTime.UtcNow;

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
    [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, uint dwProcessId);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern bool QueryFullProcessImageName(IntPtr hProcess, uint dwFlags, StringBuilder lpExeName, ref int lpdwSize);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool CloseHandle(IntPtr hObject);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr SHGetFileInfo(string pszPath, uint dwFileAttributes, ref SHFILEINFO psfi, uint cbFileInfo, uint uFlags);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool DestroyIcon(IntPtr hIcon);

    private const uint SHGFI_ICON = 0x000000100;
    private const uint SHGFI_LARGEICON = 0x000000000;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SHFILEINFO
    {
        public IntPtr hIcon;
        public int iIcon;
        public uint dwAttributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szDisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
        public string szTypeName;
    }

    public static List<OpenAppWindow> GetOpenWindows()
    {
        if ((DateTime.UtcNow - _lastPidCacheClear).TotalMinutes > 3)
        {
            PidPathCache.Clear();
            _lastPidCacheClear = DateTime.UtcNow;
        }

        var seenExes = new Dictionary<string, OpenAppWindow>(StringComparer.OrdinalIgnoreCase);
        var fg = GetForegroundWindow();
        var ownPid = (uint)Environment.ProcessId;
        var titleBuf = new StringBuilder(128);

        EnumWindows((hwnd, _) =>
        {
            if (!IsWindowVisible(hwnd)) return true;

            int exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
            if ((exStyle & WS_EX_TOOLWINDOW) != 0) return true;

            if (DwmGetWindowAttribute(hwnd, DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0)
                return true;

            int len = GetWindowTextLength(hwnd);
            if (len <= 0) return true;

            titleBuf.Clear();
            if (titleBuf.Capacity < len + 1) titleBuf.EnsureCapacity(len + 1);
            GetWindowText(hwnd, titleBuf, titleBuf.Capacity);
            var title = titleBuf.ToString().Trim();
            if (string.IsNullOrWhiteSpace(title) || title == "Program Manager") return true;

            GetWindowThreadProcessId(hwnd, out uint pid);
            if (pid == ownPid) return true;

            string exePath = GetProcessExePathFast(pid);
            if (string.IsNullOrWhiteSpace(exePath)) return true;

            string procName = Path.GetFileNameWithoutExtension(exePath);
            if (IgnoredProcesses.Contains(procName)) return true;

            var icon = GetCachedIcon(exePath);
            if (icon == null) return true;

            bool isActive = hwnd == fg;
            var key = Path.GetFileName(exePath);

            if (!seenExes.ContainsKey(key) || isActive)
            {
                seenExes[key] = new OpenAppWindow(hwnd, title, exePath, icon, isActive);
            }

            return seenExes.Count < 14;
        }, IntPtr.Zero);

        return seenExes.Values.ToList();
    }

    /// <summary>
    /// Zero-allocation Win32 process path lookup — avoids Process.GetProcessById().MainModule
    /// which enumerates every loaded DLL and allocates ProcessModuleCollection every tick.
    /// </summary>
    private static string GetProcessExePathFast(uint pid)
    {
        if (PidPathCache.TryGetValue(pid, out var cached)) return cached;

        string path = string.Empty;
        IntPtr hProc = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (hProc != IntPtr.Zero)
        {
            try
            {
                var sb = new StringBuilder(260);
                int size = sb.Capacity;
                if (QueryFullProcessImageName(hProc, 0, sb, ref size))
                    path = sb.ToString();
            }
            finally
            {
                CloseHandle(hProc);
            }
        }

        if (PidPathCache.Count > 128) PidPathCache.Clear();
        PidPathCache[pid] = path;
        return path;
    }

    private static ImageSource? GetCachedIcon(string exePath)
    {
        if (IconCache.TryGetValue(exePath, out var cached)) return cached;

        if (IconCache.Count > 40) IconCache.Clear();

        try
        {
            var shfi = new SHFILEINFO();
            SHGetFileInfo(exePath, 0, ref shfi, (uint)Marshal.SizeOf<SHFILEINFO>(), SHGFI_ICON | SHGFI_LARGEICON);
            if (shfi.hIcon != IntPtr.Zero)
            {
                try
                {
                    var src = Imaging.CreateBitmapSourceFromHIcon(
                        shfi.hIcon,
                        Int32Rect.Empty,
                        BitmapSizeOptions.FromWidthAndHeight(24, 24));
                    src.Freeze();
                    IconCache[exePath] = src;
                    return src;
                }
                finally
                {
                    DestroyIcon(shfi.hIcon);
                }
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
