using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace Notch2027.Services;

/// <summary>
/// Zero-dependency native Win32 Shell_NotifyIcon tray service — avoids loading
/// System.Windows.Forms.dll and System.Drawing.Common.dll (~13+ MB RAM saved!).
/// </summary>
public class TrayService : IDisposable
{
    private const int WM_USER = 0x0400;
    private const int WM_TRAYICON = WM_USER + 2027;
    private const int WM_LBUTTONDBLCLK = 0x0203;
    private const int WM_RBUTTONUP = 0x0205;

    private const uint NIM_ADD = 0x00000000;
    private const uint NIM_DELETE = 0x00000002;
    private const uint NIF_MESSAGE = 0x00000001;
    private const uint NIF_ICON = 0x00000002;
    private const uint NIF_TIP = 0x00000004;

    private const uint MF_STRING = 0x00000000;
    private const uint MF_SEPARATOR = 0x00000800;
    private const uint TPM_RETURNCMD = 0x0100;
    private const uint TPM_RIGHTBUTTON = 0x0002;

    private const uint ID_PLANNER = 1001;
    private const uint ID_NOTCH = 1002;
    private const uint ID_THEME = 1003;
    private const uint ID_SETTINGS = 1004;
    private const uint ID_TASKBAR = 1005;
    private const uint ID_EXIT = 1006;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NOTIFYICONDATA
    {
        public uint cbSize;
        public IntPtr hWnd;
        public uint uID;
        public uint uFlags;
        public uint uCallbackMessage;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string szTip;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern bool Shell_NotifyIcon(uint dwMessage, ref NOTIFYICONDATA lpData);

    [DllImport("user32.dll")] private static extern IntPtr LoadIcon(IntPtr hInstance, IntPtr lpIconName);
    [DllImport("user32.dll")] private static extern IntPtr CreatePopupMenu();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool AppendMenu(IntPtr hMenu, uint uFlags, UIntPtr uIDNewItem, string? lpNewItem);
    [DllImport("user32.dll")] private static extern uint TrackPopupMenu(IntPtr hMenu, uint uFlags, int x, int y, int nReserved, IntPtr hWnd, IntPtr prcRect);
    [DllImport("user32.dll")] private static extern bool DestroyMenu(IntPtr hMenu);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

    private readonly HwndSource _messageWindow;
    private NOTIFYICONDATA _nid;
    private bool _disposed;

    public event Action? ToggleNotchRequested;
    public event Action? TogglePlannerRequested;
    public event Action? SwitchThemeRequested;
    public event Action? OpenSettingsRequested;
    public event Action? RestoreTaskbarRequested;
    public event Action? ExitRequested;

    public TrayService()
    {
        var parameters = new HwndSourceParameters("Notch2027TraySink")
        {
            Width = 0,
            Height = 0,
            WindowStyle = 0
        };
        _messageWindow = new HwndSource(parameters);
        _messageWindow.AddHook(WndProc);

        _nid = new NOTIFYICONDATA
        {
            cbSize = (uint)Marshal.SizeOf<NOTIFYICONDATA>(),
            hWnd = _messageWindow.Handle,
            uID = 1,
            uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP,
            uCallbackMessage = WM_TRAYICON,
            hIcon = LoadIcon(IntPtr.Zero, new IntPtr(32512)), // IDI_APPLICATION
            szTip = "Notch2027 · Win+Alt+D for Planner"
        };

        Shell_NotifyIcon(NIM_ADD, ref _nid);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_TRAYICON)
        {
            int mouseMsg = lParam.ToInt32() & 0xFFFF;
            if (mouseMsg == WM_LBUTTONDBLCLK)
            {
                TogglePlannerRequested?.Invoke();
                handled = true;
            }
            else if (mouseMsg == WM_RBUTTONUP)
            {
                ShowContextMenu();
                handled = true;
            }
        }
        return IntPtr.Zero;
    }

    private void ShowContextMenu()
    {
        IntPtr hMenu = CreatePopupMenu();
        if (hMenu == IntPtr.Zero) return;

        try
        {
            AppendMenu(hMenu, MF_STRING, new UIntPtr(ID_PLANNER), "Toggle 2027 Planner (Win+Alt+D)");
            AppendMenu(hMenu, MF_STRING, new UIntPtr(ID_NOTCH), "Show / Hide Dynamic Island");
            AppendMenu(hMenu, MF_STRING, new UIntPtr(ID_THEME), "Switch Glass Preset");
            AppendMenu(hMenu, MF_STRING, new UIntPtr(ID_SETTINGS), "Settings & Features");
            AppendMenu(hMenu, MF_STRING, new UIntPtr(ID_TASKBAR), "Restore Windows Taskbar");
            AppendMenu(hMenu, MF_SEPARATOR, UIntPtr.Zero, null);
            AppendMenu(hMenu, MF_STRING, new UIntPtr(ID_EXIT), "Exit Notch2027");

            var pt = Win32Helper.GetCursorPosition();
            SetForegroundWindow(_messageWindow.Handle);
            uint cmd = TrackPopupMenu(hMenu, TPM_RETURNCMD | TPM_RIGHTBUTTON, pt.X, pt.Y, 0, _messageWindow.Handle, IntPtr.Zero);
            PostMessage(_messageWindow.Handle, 0, IntPtr.Zero, IntPtr.Zero);

            switch (cmd)
            {
                case ID_PLANNER: TogglePlannerRequested?.Invoke(); break;
                case ID_NOTCH: ToggleNotchRequested?.Invoke(); break;
                case ID_THEME: SwitchThemeRequested?.Invoke(); break;
                case ID_SETTINGS: OpenSettingsRequested?.Invoke(); break;
                case ID_TASKBAR: RestoreTaskbarRequested?.Invoke(); break;
                case ID_EXIT: ExitRequested?.Invoke(); break;
            }
        }
        finally
        {
            DestroyMenu(hMenu);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Shell_NotifyIcon(NIM_DELETE, ref _nid);
        _messageWindow.RemoveHook(WndProc);
        _messageWindow.Dispose();
    }
}
