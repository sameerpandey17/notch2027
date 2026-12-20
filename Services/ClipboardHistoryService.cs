using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Notch2027.Services;

public record ClipboardEntry(string Text, DateTime Timestamp);

public class ClipboardHistoryService : IDisposable
{
    private const int WM_CLIPBOARDUPDATE = 0x031D;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool AddClipboardFormatListener(IntPtr hwnd);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RemoveClipboardFormatListener(IntPtr hwnd);

    private HwndSource? _source;
    private IntPtr _hwnd;
    private bool _suppressNext;

    public List<ClipboardEntry> Entries { get; } = new();
    public event Action? HistoryChanged;

    public void Attach(Window window)
    {
        _hwnd = new WindowInteropHelper(window).Handle;
        if (_hwnd == IntPtr.Zero) return;

        _source = HwndSource.FromHwnd(_hwnd);
        _source?.AddHook(WndProc);
        AddClipboardFormatListener(_hwnd);

        TryCaptureCurrent();
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_CLIPBOARDUPDATE)
        {
            if (_suppressNext)
            {
                _suppressNext = false;
                return IntPtr.Zero;
            }
            TryCaptureCurrent();
        }
        return IntPtr.Zero;
    }

    private void TryCaptureCurrent()
    {
        try
        {
            if (!System.Windows.Clipboard.ContainsText()) return;
            var text = System.Windows.Clipboard.GetText()?.Trim();
            if (string.IsNullOrWhiteSpace(text)) return;

            Entries.RemoveAll(e => e.Text == text);
            Entries.Insert(0, new ClipboardEntry(text, DateTime.Now));
            if (Entries.Count > 25)
                Entries.RemoveRange(25, Entries.Count - 25);

            HistoryChanged?.Invoke();
        }
        catch
        {
            // Clipboard can be briefly locked by another process
        }
    }

    public void CopyToClipboard(string text)
    {
        try
        {
            _suppressNext = true;
            System.Windows.Clipboard.SetText(text);
        }
        catch { }
    }

    public void Clear()
    {
        Entries.Clear();
        HistoryChanged?.Invoke();
    }

    public void Dispose()
    {
        if (_hwnd != IntPtr.Zero)
        {
            RemoveClipboardFormatListener(_hwnd);
            _hwnd = IntPtr.Zero;
        }
        _source?.RemoveHook(WndProc);
    }
}
