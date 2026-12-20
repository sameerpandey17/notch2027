using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using Notch2027.Services;

namespace Notch2027.Controls;

public partial class NotifsPanel : System.Windows.Controls.UserControl
{
    [DllImport("user32.dll")]
    private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

    private const byte VK_LWIN = 0x5B;
    private const byte VK_N = 0x4E;
    private const uint KEYEVENTF_KEYUP = 0x0002;

    private readonly SettingsService _settings;
    private readonly FocusTimerService _focus;

    public NotifsPanel(SettingsService settings, FocusTimerService focus)
    {
        InitializeComponent();
        _settings = settings;
        _focus = focus;
        Loaded += (_, _) => RenderFeed();
    }

    private void RenderFeed()
    {
        FeedStack.Children.Clear();

        if (_focus.IsRunning)
        {
            AddCard("◎ Focus Active", $"{_focus.ModeLabel} · {_focus.FormattedRemaining} remaining");
        }
        else if (_focus.CompletedSessions > 0)
        {
            AddCard("✓ Focus Milestone", $"{_focus.CompletedSessions} focus session(s) completed today");
        }

        foreach (var ev in _settings.Current.UpcomingEvents.Take(3))
        {
            AddCard($"◷ Upcoming · {ev.TimeLabel}", ev.Title);
        }

        if (FeedStack.Children.Count == 0)
        {
            AddCard("All caught up", "No pending reminders. Click 'Open Windows Center' for OS alerts.");
        }
    }

    private void AddCard(string title, string body)
    {
        var border = new Border
        {
            Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(30, 255, 255, 255)),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(10, 6, 10, 6),
            Margin = new Thickness(0, 0, 0, 5)
        };
        var sp = new StackPanel();
        sp.Children.Add(new TextBlock
        {
            Text = title,
            Foreground = (System.Windows.Media.Brush)FindResource("GoldBrush"),
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold
        });
        sp.Children.Add(new TextBlock
        {
            Text = body,
            Foreground = (System.Windows.Media.Brush)FindResource("TextSecondaryBrush"),
            FontSize = 11,
            TextTrimming = TextTrimming.CharacterEllipsis
        });
        border.Child = sp;
        FeedStack.Children.Add(border);
    }

    private void OpenActionCenter_Click(object sender, RoutedEventArgs e)
    {
        // Trigger Win+N to open Windows 11 Notification Center
        keybd_event(VK_LWIN, 0, 0, UIntPtr.Zero);
        keybd_event(VK_N, 0, 0, UIntPtr.Zero);
        keybd_event(VK_N, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
        keybd_event(VK_LWIN, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
    }
}
