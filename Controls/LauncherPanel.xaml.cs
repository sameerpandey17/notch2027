using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Notch2027.Models;
using Notch2027.Services;

namespace Notch2027.Controls;

public partial class LauncherPanel : System.Windows.Controls.UserControl
{
    private readonly SettingsService _settings;

    public LauncherPanel(SettingsService settings)
    {
        InitializeComponent();
        _settings = settings;
        Refresh();
    }

    private void Refresh()
    {
        AppsWrap.Children.Clear();
        foreach (var app in _settings.Current.LauncherApps)
        {
            var btn = new System.Windows.Controls.Button
            {
                Style = (Style)FindResource("PillButtonStyle"),
                Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(38, 255, 255, 255)),
                Padding = new Thickness(12, 8, 12, 8),
                Margin = new Thickness(0, 0, 8, 8),
                ToolTip = $"Click to launch {app.Name} (Right-click to remove)",
                Content = new StackPanel
                {
                    Orientation = System.Windows.Controls.Orientation.Horizontal,
                    Children =
                    {
                        new TextBlock { Text = app.Icon, FontSize = 13, Margin = new Thickness(0,0,6,0), VerticalAlignment = VerticalAlignment.Center },
                        new TextBlock { Text = app.Name, FontSize = 12, Foreground = (System.Windows.Media.Brush)FindResource("TextPrimaryBrush"), VerticalAlignment = VerticalAlignment.Center }
                    }
                }
            };

            btn.Click += (_, _) =>
            {
                try { Process.Start(new ProcessStartInfo(app.Target) { UseShellExecute = true }); } catch { }
            };

            btn.MouseRightButtonUp += (_, _) =>
            {
                _settings.Current.LauncherApps.Remove(app);
                _settings.Save();
                Refresh();
            };

            AppsWrap.Children.Add(btn);
        }
    }

    private void AddApp_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "Applications (*.exe;*.lnk)|*.exe;*.lnk|All Files (*.*)|*.*",
            Title = "Pin an app to Notch Launcher"
        };
        if (dlg.ShowDialog() == true)
        {
            var name = Path.GetFileNameWithoutExtension(dlg.FileName);
            _settings.Current.LauncherApps.Add(new LauncherApp
            {
                Name = name,
                Target = dlg.FileName,
                Icon = "◆"
            });
            _settings.Save();
            Refresh();
        }
    }
}
