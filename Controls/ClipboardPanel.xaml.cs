using System.Windows;
using Notch2027.Services;

namespace Notch2027.Controls;

public partial class ClipboardPanel : System.Windows.Controls.UserControl
{
    private readonly ClipboardHistoryService _clipboard;

    public ClipboardPanel(ClipboardHistoryService clipboard)
    {
        InitializeComponent();
        _clipboard = clipboard;
        _clipboard.HistoryChanged += Refresh;
        Refresh();
        Unloaded += (_, _) => _clipboard.HistoryChanged -= Refresh;
    }

    private void Refresh()
    {
        var items = _clipboard.Entries.Select(e => new
        {
            e.Text,
            Preview = e.Text.Replace("\r", " ").Replace("\n", " "),
            Time = e.Timestamp.ToString("HH:mm")
        }).ToList();

        ClipsList.ItemsSource = items;
        EmptyHint.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ClipItem_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button btn && btn.Tag is string text)
        {
            _clipboard.CopyToClipboard(text);
        }
    }

    private void ClearBtn_Click(object sender, RoutedEventArgs e) => _clipboard.Clear();
}
