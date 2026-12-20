using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Notch2027.Models;
using Notch2027.Services;

namespace Notch2027.Planner;

public partial class WeekNotesView : System.Windows.Controls.UserControl
{
    private readonly PlannerDbService _db;
    private NoteItem? _activeNote;

    public WeekNotesView(PlannerDbService db)
    {
        InitializeComponent();
        _db = db;
    }

    public void ShowWeek()
    {
        WeekContainer.Visibility = Visibility.Visible;
        NotesContainer.Visibility = Visibility.Collapsed;
        RenderWeek();
    }

    public void ShowNotes()
    {
        WeekContainer.Visibility = Visibility.Collapsed;
        NotesContainer.Visibility = Visibility.Visible;
        RenderNotes();
    }

    private void RenderWeek()
    {
        var logs = _db.GetRecentLogs(7);
        WeekDaysGrid.Children.Clear();

        foreach (var log in logs)
        {
            var dt = DateTime.TryParse(log.Date, out var parsed) ? parsed : DateTime.Today;
            bool isToday = dt.Date == DateTime.Today;

            var card = new Border
            {
                Background = new SolidColorBrush(isToday ? System.Windows.Media.Color.FromArgb(75, 131, 148, 255) : System.Windows.Media.Color.FromArgb(30, 255, 255, 255)),
                BorderBrush = isToday ? (System.Windows.Media.Brush)FindResource("AccentBrush") : (System.Windows.Media.Brush)FindResource("CardBorderBrush"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(12),
                Margin = new Thickness(4)
            };

            var sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = dt.ToString("ddd").ToUpperInvariant(), Style = (Style)FindResource("MicroLabelStyle") });
            sp.Children.Add(new TextBlock { Text = dt.ToString("MMM dd"), Foreground = (System.Windows.Media.Brush)FindResource("GoldBrush"), FontSize = 18, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 2, 0, 12) });
            sp.Children.Add(MakeStat("💧 Water", $"{log.WaterCups}/8"));
            sp.Children.Add(MakeStat("☾ Sleep", $"{log.SleepHours:0.0}h"));
            sp.Children.Add(MakeStat("⚡ Move", $"{log.MoveMinutes}m"));
            sp.Children.Add(MakeStat("📖 Read", $"{log.ReadingPages}p"));

            if (!string.IsNullOrWhiteSpace(log.OneLine))
            {
                sp.Children.Add(new TextBlock
                {
                    Text = $"“{log.OneLine}”",
                    Foreground = (System.Windows.Media.Brush)FindResource("TextSecondaryBrush"),
                    FontSize = 10.5,
                    FontStyle = FontStyles.Italic,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 10, 0, 0)
                });
            }

            card.Child = sp;
            WeekDaysGrid.Children.Add(card);
        }
    }

    private UIElement MakeStat(string label, string value)
    {
        var g = new Grid { Margin = new Thickness(0, 0, 0, 6) };
        g.Children.Add(new TextBlock { Text = label, Foreground = (System.Windows.Media.Brush)FindResource("TextSecondaryBrush"), FontSize = 11.5 });
        g.Children.Add(new TextBlock { Text = value, Foreground = (System.Windows.Media.Brush)FindResource("TextPrimaryBrush"), FontSize = 12, FontWeight = FontWeights.SemiBold, HorizontalAlignment = System.Windows.HorizontalAlignment.Right });
        return g;
    }

    private void RenderNotes()
    {
        var notes = _db.GetNotes();
        NotesListStack.Children.Clear();

        if (_activeNote == null && notes.Count > 0)
            _activeNote = notes[0];

        foreach (var note in notes)
        {
            var n = note;
            bool active = _activeNote?.Id == n.Id;
            var btn = new System.Windows.Controls.Button
            {
                Style = (Style)FindResource("PillButtonStyle"),
                HorizontalContentAlignment = System.Windows.HorizontalAlignment.Left,
                Background = active ? (System.Windows.Media.Brush)FindResource("NavActiveBackgroundBrush") : new SolidColorBrush(System.Windows.Media.Color.FromArgb(24, 255, 255, 255)),
                Margin = new Thickness(0, 0, 0, 6),
                Padding = new Thickness(10, 8, 10, 8),
                Content = new StackPanel
                {
                    Children =
                    {
                        new TextBlock { Text = string.IsNullOrWhiteSpace(n.Title) ? "Untitled" : n.Title, Foreground = (System.Windows.Media.Brush)FindResource("TextPrimaryBrush"), FontSize = 12.5, FontWeight = FontWeights.SemiBold },
                        new TextBlock { Text = n.UpdatedAt, Foreground = (System.Windows.Media.Brush)FindResource("TextSecondaryBrush"), FontSize = 10 }
                    }
                }
            };
            btn.Click += (_, _) => { _activeNote = n; RenderNotes(); };
            NotesListStack.Children.Add(btn);
        }

        NoteTitleBox.Text = _activeNote?.Title ?? string.Empty;
        NoteBodyBox.Text = _activeNote?.Body ?? string.Empty;
    }

    private void NewNote_Click(object sender, RoutedEventArgs e)
    {
        var n = new NoteItem { Title = "New Note", Body = "" };
        _db.SaveNote(n);
        _activeNote = n;
        RenderNotes();
    }

    private void SaveNote_Click(object sender, RoutedEventArgs e)
    {
        _activeNote ??= new NoteItem();
        _activeNote.Title = string.IsNullOrWhiteSpace(NoteTitleBox.Text) ? "Untitled" : NoteTitleBox.Text.Trim();
        _activeNote.Body = NoteBodyBox.Text;
        _activeNote.UpdatedAt = DateTime.Now.ToString("MMM d, HH:mm");
        _db.SaveNote(_activeNote);
        RenderNotes();
    }

    private void DeleteNote_Click(object sender, RoutedEventArgs e)
    {
        if (_activeNote == null) return;
        _db.DeleteNote(_activeNote.Id);
        _activeNote = null;
        RenderNotes();
    }
}
