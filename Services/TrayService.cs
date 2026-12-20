using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Notch2027.Services;

public class TrayService : IDisposable
{
    private readonly NotifyIcon _notifyIcon;
    private readonly Icon _icon;

    public event Action? ToggleNotchRequested;
    public event Action? TogglePlannerRequested;
    public event Action? SwitchThemeRequested;
    public event Action? OpenSettingsRequested;
    public event Action? RestoreTaskbarRequested;
    public event Action? ExitRequested;

    public TrayService()
    {
        _icon = CreateMinimalIcon();

        var menu = new ContextMenuStrip();
        menu.Items.Add("Toggle 2027 Planner (Win+Alt+D)", null, (_, _) => TogglePlannerRequested?.Invoke());
        menu.Items.Add("Show / Hide Notch", null, (_, _) => ToggleNotchRequested?.Invoke());
        menu.Items.Add("Switch Theme (Reel Dark / Liquid Glass)", null, (_, _) => SwitchThemeRequested?.Invoke());
        menu.Items.Add("Settings & Features", null, (_, _) => OpenSettingsRequested?.Invoke());
        menu.Items.Add("Restore Windows Taskbar", null, (_, _) => RestoreTaskbarRequested?.Invoke());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit Notch2027", null, (_, _) => ExitRequested?.Invoke());

        _notifyIcon = new NotifyIcon
        {
            Icon = _icon,
            Text = "Notch2027 · Win+Alt+D for Planner",
            Visible = true,
            ContextMenuStrip = menu
        };

        _notifyIcon.DoubleClick += (_, _) => TogglePlannerRequested?.Invoke();
    }

    private static Icon CreateMinimalIcon()
    {
        using var bmp = new Bitmap(32, 32);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);

        using var bgBrush = new SolidBrush(Color.FromArgb(255, 17, 24, 39));
        using var accentPen = new Pen(Color.FromArgb(255, 131, 148, 255), 2.5f);
        using var goldBrush = new SolidBrush(Color.FromArgb(255, 242, 210, 139));

        g.FillEllipse(bgBrush, 2, 2, 28, 28);
        g.DrawEllipse(accentPen, 3, 3, 26, 26);
        g.FillEllipse(goldBrush, 11, 11, 10, 10);

        return Icon.FromHandle(bmp.GetHicon());
    }

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _icon.Dispose();
    }
}
