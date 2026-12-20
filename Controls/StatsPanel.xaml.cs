using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Windows.Threading;

namespace Notch2027.Controls;

public partial class StatsPanel : System.Windows.Controls.UserControl
{
    private readonly DispatcherTimer _timer;
    private ulong _prevIdle, _prevKernel, _prevUser;

    [StructLayout(LayoutKind.Sequential)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll")]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

    [DllImport("kernel32.dll")]
    private static extern bool GetSystemTimes(out ulong idleTime, out ulong kernelTime, out ulong userTime);

    public StatsPanel()
    {
        InitializeComponent();
        GetSystemTimes(out _prevIdle, out _prevKernel, out _prevUser);

        // Only polls once per second while StatsPanel is loaded & visible!
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => Sample();

        Loaded += (_, _) => { Sample(); _timer.Start(); };
        Unloaded += (_, _) => _timer.Stop();
    }

    private void Sample()
    {
        // CPU %
        if (GetSystemTimes(out ulong idle, out ulong kernel, out ulong user))
        {
            ulong idleDiff = idle - _prevIdle;
            ulong totalDiff = (kernel - _prevKernel) + (user - _prevUser);
            _prevIdle = idle; _prevKernel = kernel; _prevUser = user;

            double cpuPct = totalDiff > 0 ? Math.Clamp((1.0 - (double)idleDiff / totalDiff) * 100.0, 0, 100) : 0;
            CpuText.Text = $"{(int)Math.Round(cpuPct)}%";
            CpuBar.Width = Math.Max(4, 130 * (cpuPct / 100.0));
        }

        // System RAM
        var mem = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        if (GlobalMemoryStatusEx(ref mem))
        {
            double totalGb = mem.ullTotalPhys / (1024.0 * 1024.0 * 1024.0);
            double usedGb = (mem.ullTotalPhys - mem.ullAvailPhys) / (1024.0 * 1024.0 * 1024.0);
            RamText.Text = $"{mem.dwMemoryLoad}%";
            RamSubText.Text = $"{usedGb:F1} / {totalGb:F0} GB";
            RamBar.Width = Math.Max(4, 130 * (mem.dwMemoryLoad / 100.0));
        }

        // Battery
        var power = SystemInformation.PowerStatus;
        int battPct = (int)Math.Round(power.BatteryLifePercent * 100);
        BatteryText.Text = battPct <= 100 ? $"{battPct}%" : "AC";
        BatterySubText.Text = power.PowerLineStatus == PowerLineStatus.Online ? "Plugged in" : "On battery";

        using var proc = Process.GetCurrentProcess();
        AppRamText.Text = $"Notch: {proc.PrivateMemorySize64 / (1024.0 * 1024.0):F0} MB";
    }
}
