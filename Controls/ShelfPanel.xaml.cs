using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Notch2027.Services;

namespace Notch2027.Controls;

public partial class ShelfPanel : System.Windows.Controls.UserControl
{
    private readonly SettingsService _settings;

    public ShelfPanel(SettingsService settings)
    {
        InitializeComponent();
        _settings = settings;
        Refresh();
    }

    private void Refresh()
    {
        FilesWrap.Children.Clear();
        _settings.Current.ShelfFiles.RemoveAll(f => !File.Exists(f) && !Directory.Exists(f));

        foreach (var path in _settings.Current.ShelfFiles)
        {
            var name = Path.GetFileName(path);
            var chip = new Border
            {
                Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(40, 255, 255, 255)),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(9, 5, 6, 5),
                Margin = new Thickness(0, 0, 6, 6),
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = $"{path}\nDrag out to drop elsewhere, double-click to open"
            };

            var row = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
            row.Children.Add(new TextBlock
            {
                Text = Directory.Exists(path) ? "📁 " : "📄 ",
                FontSize = 11.5,
                VerticalAlignment = VerticalAlignment.Center
            });
            row.Children.Add(new TextBlock
            {
                Text = name,
                Foreground = (System.Windows.Media.Brush)FindResource("TextPrimaryBrush"),
                FontSize = 11.5,
                MaxWidth = 120,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            });

            var removeBtn = new System.Windows.Controls.Button
            {
                Content = "×",
                Background = System.Windows.Media.Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = (System.Windows.Media.Brush)FindResource("TextSecondaryBrush"),
                Margin = new Thickness(6, 0, 0, 0),
                Padding = new Thickness(3, 0, 3, 0),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            removeBtn.Click += (_, _) =>
            {
                _settings.Current.ShelfFiles.Remove(path);
                _settings.Save();
                Refresh();
            };
            row.Children.Add(removeBtn);

            chip.Child = row;
            chip.MouseLeftButtonDown += (_, e) =>
            {
                if (e.ClickCount == 2)
                {
                    try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); } catch { }
                }
                else
                {
                    var data = new System.Windows.DataObject(System.Windows.DataFormats.FileDrop, new[] { path });
                    DragDrop.DoDragDrop(chip, data, System.Windows.DragDropEffects.Copy);
                }
            };

            FilesWrap.Children.Add(chip);
        }

        EmptyHint.Visibility = _settings.Current.ShelfFiles.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Shelf_DragOver(object sender, System.Windows.DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop)
            ? System.Windows.DragDropEffects.Copy
            : System.Windows.DragDropEffects.None;
        e.Handled = true;
    }

    private void Shelf_Drop(object sender, System.Windows.DragEventArgs e)
    {
        if (e.Data.GetData(System.Windows.DataFormats.FileDrop) is string[] files)
        {
            foreach (var f in files)
            {
                if (!_settings.Current.ShelfFiles.Contains(f))
                    _settings.Current.ShelfFiles.Add(f);
            }
            _settings.Save();
            Refresh();
        }
    }

    private void AddFile_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Multiselect = true, Title = "Add files to Notch Shelf" };
        if (dlg.ShowDialog() == true)
        {
            foreach (var f in dlg.FileNames)
            {
                if (!_settings.Current.ShelfFiles.Contains(f))
                    _settings.Current.ShelfFiles.Add(f);
            }
            _settings.Save();
            Refresh();
        }
    }

    private void Clear_Click(object sender, RoutedEventArgs e)
    {
        _settings.Current.ShelfFiles.Clear();
        _settings.Save();
        Refresh();
    }
}
