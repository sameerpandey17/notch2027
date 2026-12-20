using System.Diagnostics;
using System.Runtime;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace Notch2027.Services;

/// <summary>
/// Keeps Notch2027's Private Working Set ultra-low (~10-20 MB while idle/backgrounded)
/// without impacting active 60fps UI interactions by compacting the managed heap and
/// trimming cold startup/XAML/codec pages only during idle windows.
/// </summary>
public static class MemoryOptimizerService
{
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetProcessWorkingSetSizeEx(
        IntPtr hProcess,
        IntPtr dwMinimumWorkingSetSize,
        IntPtr dwMaximumWorkingSetSize,
        uint flags);

    [DllImport("psapi.dll", SetLastError = true)]
    private static extern bool EmptyWorkingSet(IntPtr hProcess);

    private static DispatcherTimer? _debounceTimer;
    private static DispatcherTimer? _periodicTimer;
    private static DateTime _lastTrimUtc = DateTime.MinValue;
    private static Func<bool>? _isIdlePredicate;

    public static void Start(Func<bool> isIdlePredicate)
    {
        _isIdlePredicate = isIdlePredicate;

        if (_periodicTimer == null)
        {
            _periodicTimer = new DispatcherTimer(DispatcherPriority.Background)
            {
                Interval = TimeSpan.FromSeconds(30)
            };
            _periodicTimer.Tick += (_, _) =>
            {
                if (_isIdlePredicate == null || _isIdlePredicate())
                    TrimNow(compactLoh: true);
            };
            _periodicTimer.Start();
        }
    }

    public static void RequestTrim(int delayMs = 1200)
    {
        var app = System.Windows.Application.Current;
        if (app == null) return;

        app.Dispatcher.BeginInvoke(() =>
        {
            if (_debounceTimer == null)
            {
                _debounceTimer = new DispatcherTimer(DispatcherPriority.Background);
                _debounceTimer.Tick += (_, _) =>
                {
                    _debounceTimer.Stop();
                    TrimNow(compactLoh: true);
                };
            }
            _debounceTimer.Stop();
            _debounceTimer.Interval = TimeSpan.FromMilliseconds(Math.Max(250, delayMs));
            _debounceTimer.Start();
        });
    }

    public static void TrimNow(bool compactLoh = true)
    {
        if ((DateTime.UtcNow - _lastTrimUtc).TotalSeconds < 2.5) return;
        _lastTrimUtc = DateTime.UtcNow;

        try
        {
            if (compactLoh)
                GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;

            GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
            GC.WaitForPendingFinalizers();
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);

            using var proc = Process.GetCurrentProcess();
            IntPtr handle = proc.Handle;
            SetProcessWorkingSetSizeEx(handle, new IntPtr(-1), new IntPtr(-1), 0);
            EmptyWorkingSet(handle);
        }
        catch
        {
            // Ignore transient OS trim failures
        }
    }
}
