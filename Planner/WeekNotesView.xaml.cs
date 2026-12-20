using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Notch2027.Models;
using Notch2027.Services;

namespace Notch2027.Planner;

public partial class WeekNotesView : System.Windows.Controls.UserControl
{
    private const string WeekQuickNoteId = "week-quick-note";

    private readonly SettingsService _settings;
    private readonly PlannerDbService _db;
    private readonly FocusTimerService _focus;
    private readonly Action _onViewDay;
    private readonly DispatcherTimer _weekNoteAutosave;
    private NoteItem? _activeNote;
    private bool _loadingWeekNote;

    public WeekNotesView(SettingsService settings, PlannerDbService db, FocusTimerService focus, Action onViewDay)
    {
        InitializeComponent();
        _settings = settings;
        _db = db;
        _focus = focus;
        _onViewDay = onViewDay;

        _weekNoteAutosave = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
        _weekNoteAutosave.Tick += (_, _) => { _weekNoteAutosave.Stop(); PersistWeekNote(); };

        Loaded += (_, _) =>
        {
            _focus.Tick -= UpdateWeekFocus;
            _focus.Tick += UpdateWeekFocus;
        };
        Unloaded += (_, _) =>
        {
            _weekNoteAutosave.Stop();
            _focus.Tick -= UpdateWeekFocus;
        };
    }

    public void ShowWeek()
    {
        WeekContainer.Visibility = Visibility.Visible;
        NotesContainer.Visibility = Visibility.Collapsed;
        RenderWeek();
        RenderWeekEvents();
        LoadWeekNote();
        UpdateWeekFocus();
    }

    public void ShowNotes()
    {
        WeekContainer.Visibility = Visibility.Collapsed;
        NotesContainer.Visibility = Visibility.Visible;
        RenderNotes();
    }

    private void RenderWeek()
    {
        WeekDaysGrid.Children.Clear();
        var cards = new List<UIElement>();

        double totalPctSum = 0;
        int totalTasksDone = 0;
        int totalTasksCount = 0;

        var accent = (System.Windows.Media.Brush)FindResource("AccentBrush");
        var gold = (System.Windows.Media.Brush)FindResource("GoldBrush");
        var blue = (System.Windows.Media.Brush)FindResource("MacBlueBrush");
        var green = (System.Windows.Media.Brush)FindResource("SuccessBrush");
        var primary = (System.Windows.Media.Brush)FindResource("TextPrimaryBrush");
        var secondary = (System.Windows.Media.Brush)FindResource("TextSecondaryBrush");

        for (int offset = -6; offset <= 0; offset++)
        {
            var dt = DateTime.Today.AddDays(offset);
            var dateStr = dt.ToString("yyyy-MM-dd");
            bool isToday = offset == 0;

            var tasks = _db.GetTasksForDate(dateStr);
            int done = tasks.Count(t => t.IsDone);
            int total = tasks.Count;
            totalTasksDone += done;
            totalTasksCount += total;

            double ratio = total > 0 ? (double)done / total : 0;
            int scorePct = (int)Math.Round(ratio * 100);
            totalPctSum += ratio;

            var ringBrush = scorePct >= 88 ? green
                          : scorePct >= 75 ? accent
                          : scorePct >= 55 ? blue
                          : gold;

            var card = new Border
            {
                Background = isToday
                    ? new LinearGradientBrush(
                        System.Windows.Media.Color.FromArgb(170, 96, 102, 214),
                        System.Windows.Media.Color.FromArgb(195, 42, 48, 118), 90)
                    : (System.Windows.Media.Brush)FindResource("CardBackgroundBrush"),
                BorderBrush = isToday ? accent : (System.Windows.Media.Brush)FindResource("CardBorderBrush"),
                BorderThickness = new Thickness(isToday ? 1.5 : 1),
                CornerRadius = new CornerRadius(20),
                Padding = new Thickness(14, 13, 14, 13),
                Margin = new Thickness(4, 0, 4, 0)
            };

            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // Header: Day + Date + Today badge / + Add button
            var hdr = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            var leftHdr = new StackPanel();
            leftHdr.Children.Add(new TextBlock { Text = dt.ToString("ddd").ToUpperInvariant(), Foreground = secondary, FontSize = 10.5, FontWeight = FontWeights.SemiBold });
            leftHdr.Children.Add(new TextBlock { Text = dt.ToString("MMM dd"), Foreground = primary, FontSize = 17, FontWeight = FontWeights.Bold });
            hdr.Children.Add(leftHdr);

            if (isToday)
            {
                hdr.Children.Add(new Border
                {
                    Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(220, 165, 139, 255)),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(8, 3, 8, 3),
                    HorizontalAlignment = System.Windows.HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Top,
                    Child = new TextBlock { Text = "● Today", Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(12, 16, 28)), FontSize = 10, FontWeight = FontWeights.Bold }
                });
            }
            Grid.SetRow(hdr, 0);

            // Large 84px Completion Ring + task count
            var ringWrap = new StackPanel { HorizontalAlignment = System.Windows.HorizontalAlignment.Center, Margin = new Thickness(0, 2, 0, 14) };
            var ringHost = new Grid { Width = 84, Height = 84 };
            ringHost.Children.Add(new Ellipse { Stroke = new SolidColorBrush(System.Windows.Media.Color.FromArgb(42, 255, 255, 255)), StrokeThickness = 7.5 });
            const double circ = 32.0; // 84px circle, 7.5px stroke
            ringHost.Children.Add(new Ellipse
            {
                Stroke = ringBrush,
                StrokeThickness = 7.5,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeDashArray = new DoubleCollection { ratio * circ, circ },
                RenderTransformOrigin = new System.Windows.Point(0.5, 0.5),
                RenderTransform = new RotateTransform(-90)
            });
            ringHost.Children.Add(new TextBlock
            {
                Text = $"{scorePct}%",
                Foreground = primary,
                FontSize = 18.5,
                FontWeight = FontWeights.Bold,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            });
            ringWrap.Children.Add(ringHost);
            ringWrap.Children.Add(new TextBlock
            {
                Text = $"{done} / {total} tasks",
                Foreground = primary,
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                Margin = new Thickness(0, 8, 0, 0)
            });
            Grid.SetRow(ringWrap, 1);

            // Real Interactive Per-Day Task List (with right-click context menu!)
            var taskStack = new StackPanel();
            if (tasks.Count == 0)
            {
                taskStack.Children.Add(new TextBlock
                {
                    Text = "No tasks yet.",
                    Foreground = secondary,
                    FontSize = 12,
                    HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                    Margin = new Thickness(0, 12, 0, 0)
                });
            }
            else
            {
                foreach (var tItem in tasks.Take(6))
                {
                    var task = tItem;
                    var row = new Grid { Margin = new Thickness(0, 0, 0, 8), Cursor = System.Windows.Input.Cursors.Hand };
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                    var box = new Border
                    {
                        Width = 15, Height = 15, CornerRadius = new CornerRadius(4),
                        Background = task.IsDone ? accent : System.Windows.Media.Brushes.Transparent,
                        BorderBrush = task.IsDone ? accent : new SolidColorBrush(System.Windows.Media.Color.FromArgb(120, 255, 255, 255)),
                        BorderThickness = new Thickness(1.3),
                        Margin = new Thickness(0, 0, 8, 0),
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    if (task.IsDone)
                    {
                        box.Child = new Path
                        {
                            Data = (Geometry)FindResource("IconCheck"),
                            Stroke = new SolidColorBrush(System.Windows.Media.Color.FromRgb(10, 14, 24)),
                            StrokeThickness = 2.3, Width = 9, Height = 9, Stretch = Stretch.Uniform,
                            HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                            VerticalAlignment = VerticalAlignment.Center
                        };
                    }
                    Grid.SetColumn(box, 0);

                    var lbl = new TextBlock
                    {
                        Text = task.Title,
                        Foreground = task.IsDone ? secondary : primary,
                        TextDecorations = task.IsDone ? TextDecorations.Strikethrough : null,
                        FontSize = 12.5,
                        FontWeight = FontWeights.Medium,
                        TextTrimming = TextTrimming.CharacterEllipsis,
                        VerticalAlignment = VerticalAlignment.Center,
                        ToolTip = $"{task.Title} (Right-click for actions)"
                    };
                    Grid.SetColumn(lbl, 1);

                    // Contextual right-click menu per Master Prompt!
                    var ctx = new ContextMenu();
                    var moveNext = new MenuItem { Header = "Move to Next Day" };
                    moveNext.Click += (_, _) =>
                    {
                        task.Date = dt.AddDays(1).ToString("yyyy-MM-dd");
                        _db.DeleteTask(task.Id);
                        _db.SaveTask(task);
                        RenderWeek();
                    };
                    var dupItem = new MenuItem { Header = "Duplicate" };
                    dupItem.Click += (_, _) =>
                    {
                        _db.SaveTask(new PlanTask { Date = dateStr, TimeSlot = task.TimeSlot, Title = task.Title, IsDone = false });
                        RenderWeek();
                    };
                    var delItem = new MenuItem { Header = "Delete Task" };
                    delItem.Click += (_, _) => { _db.DeleteTask(task.Id); RenderWeek(); };
                    ctx.Items.Add(moveNext); ctx.Items.Add(dupItem); ctx.Items.Add(delItem);
                    row.ContextMenu = ctx;

                    row.Children.Add(box); row.Children.Add(lbl);
                    row.MouseLeftButtonUp += (_, _) => { task.IsDone = !task.IsDone; _db.SaveTask(task); RenderWeek(); };
                    taskStack.Children.Add(row);
                }
            }
            var scroller = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = taskStack };
            Grid.SetRow(scroller, 2);

            // Inline Quick-Add Task Box for each day
            var quickAddBorder = new Border
            {
                Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(26, 255, 255, 255)),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(8, 4, 8, 4),
                Margin = new Thickness(0, 6, 0, 8)
            };
            var quickAddBox = new System.Windows.Controls.TextBox
            {
                Background = System.Windows.Media.Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = primary,
                CaretBrush = accent,
                FontSize = 11.5,
                ToolTip = $"Add task for {dt:ddd MMM dd} & press Enter"
            };
            quickAddBox.KeyDown += (_, e) =>
            {
                if (e.Key == Key.Enter && !string.IsNullOrWhiteSpace(quickAddBox.Text))
                {
                    _db.SaveTask(new PlanTask { Date = dateStr, TimeSlot = "Anytime", Title = quickAddBox.Text.Trim(), IsDone = false });
                    RenderWeek();
                }
            };
            quickAddBorder.Child = quickAddBox;
            Grid.SetRow(quickAddBorder, 3);

            // View Day -> Button
            var viewBtn = new System.Windows.Controls.Button
            {
                Content = "View Day →",
                Style = (Style)FindResource(isToday ? "AccentButtonStyle" : "PillButtonStyle"),
                Background = isToday ? accent : new SolidColorBrush(System.Windows.Media.Color.FromArgb(34, 255, 255, 255)),
                Foreground = isToday ? new SolidColorBrush(System.Windows.Media.Color.FromRgb(12, 16, 28)) : primary,
                Padding = new Thickness(0, 7, 0, 7),
                FontSize = 12,
                FontWeight = FontWeights.SemiBold
            };
            viewBtn.Click += (_, _) => _onViewDay();
            Grid.SetRow(viewBtn, 4);

            root.Children.Add(hdr);
            root.Children.Add(ringWrap);
            root.Children.Add(scroller);
            root.Children.Add(quickAddBorder);
            root.Children.Add(viewBtn);
            card.Child = root;
            MacMotion.AttachHoverScale(card, 1.02);
            WeekDaysGrid.Children.Add(card);
            cards.Add(card);
        }

        int avgPct = (int)Math.Round((totalPctSum / 7.0) * 100);
        KpiAvgText.Text = $"{avgPct}%";
        GreetingSubText.Text = $"Your 7-day average is at {avgPct}% — {(avgPct >= 75 ? "great consistency!" : "keep building momentum!")}";
        KpiTasksText.Text = $"{totalTasksDone} / {totalTasksCount}";
        KpiTasksBar.Width = Math.Max(8, 120 * ((double)totalTasksDone / Math.Max(1, totalTasksCount)));

        int focusMins = _db.GetWeeklyFocusMinutes();
        KpiFocusText.Text = focusMins >= 60 ? $"{focusMins / 60.0:0.0}h" : $"{focusMins}m";

        var streaks = _db.GetStreaks();
        int maxStreak = streaks.Count > 0 ? streaks.Max(s => Math.Max(s.CurrentDays, s.BestDays)) : 0;
        KpiStreakText.Text = $"{maxStreak} days";

        MacMotion.AnimateStagger(cards);
    }

    private void RenderWeekEvents()
    {
        WeekEventsStack.Children.Clear();
        var events = _db.GetEvents();
        var primary = (System.Windows.Media.Brush)FindResource("TextPrimaryBrush");
        var secondary = (System.Windows.Media.Brush)FindResource("TextSecondaryBrush");

        foreach (var ev in events.Take(4))
        {
            var row = new Grid { Margin = new Thickness(0, 0, 0, 9) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(56) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            System.Windows.Media.Brush dotBrush = (System.Windows.Media.Brush)FindResource("AccentBrush");
            try { dotBrush = new SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(ev.ColorHex)); } catch { }

            var dot = new Ellipse { Width = 8, Height = 8, Fill = dotBrush, Margin = new Thickness(0, 0, 9, 0), VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(dot, 0);
            var date = new TextBlock { Text = ev.DateLabel, Foreground = secondary, FontSize = 12, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(date, 1);
            var title = new TextBlock { Text = ev.Title, Foreground = primary, FontSize = 13, FontWeight = FontWeights.Medium, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(title, 2);

            row.Children.Add(dot); row.Children.Add(date); row.Children.Add(title);
            WeekEventsStack.Children.Add(row);
        }
    }

    private void LoadWeekNote()
    {
        _loadingWeekNote = true;
        var existing = _db.GetNotes().FirstOrDefault(n => n.Id == WeekQuickNoteId);
        WeekNoteBox.Text = existing?.Body ?? "Jot down your thoughts for this week...";
        WeekNoteStatus.Text = "Saved";
        _loadingWeekNote = false;
    }

    private void WeekNoteBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_loadingWeekNote) return;
        WeekNoteStatus.Text = "Saving...";
        _weekNoteAutosave.Stop();
        _weekNoteAutosave.Start();
    }

    private void WeekSaveNote_Click(object sender, RoutedEventArgs e)
    {
        _weekNoteAutosave.Stop();
        PersistWeekNote();
        MacMotion.PulsePop(WeekNoteStatus);
    }

    private void PersistWeekNote()
    {
        _db.SaveNote(new NoteItem
        {
            Id = WeekQuickNoteId,
            Title = "Weekly Scratchpad",
            Body = WeekNoteBox.Text,
            UpdatedAt = DateTime.Now.ToString("MMM d, HH:mm")
        });
        WeekNoteStatus.Text = "Saved";
    }

    private void UpdateWeekFocus()
    {
        WeekFocusTime.Text = _focus.FormattedRemaining;
        WeekFocusIcon.Data = (Geometry)FindResource(_focus.IsRunning ? "IconPause" : "IconPlay");

        var activeBg = (System.Windows.Media.Brush)FindResource("NavActiveBackgroundBrush");
        ModeDeepBtn.Background = _focus.ModeLabel == "DEEP WORK" ? activeBg : System.Windows.Media.Brushes.Transparent;
        ModeStudyBtn.Background = _focus.ModeLabel == "FOCUS" ? activeBg : System.Windows.Media.Brushes.Transparent;
        ModeBreakBtn.Background = _focus.ModeLabel == "BREAK" ? activeBg : System.Windows.Media.Brushes.Transparent;
    }

    private void WeekFocusToggle_Click(object sender, RoutedEventArgs e) => _focus.ToggleStartPause();
    private void WeekFocusReset_Click(object sender, RoutedEventArgs e) => _focus.Reset();
    private void ModeDeep_Click(object sender, RoutedEventArgs e) { _focus.SetPreset(50, "DEEP WORK"); UpdateWeekFocus(); }
    private void ModeStudy_Click(object sender, RoutedEventArgs e) { _focus.SetPreset(25, "FOCUS"); UpdateWeekFocus(); }
    private void ModeBreak_Click(object sender, RoutedEventArgs e) { _focus.SetPreset(5, "BREAK"); UpdateWeekFocus(); }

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
            var snippet = (n.Body ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
            if (snippet.Length > 44) snippet = snippet[..44] + "…";

            var btn = new System.Windows.Controls.Button
            {
                Style = (Style)FindResource("PillButtonStyle"),
                HorizontalContentAlignment = System.Windows.HorizontalAlignment.Left,
                Background = active ? (System.Windows.Media.Brush)FindResource("NavActiveBackgroundBrush") : new SolidColorBrush(System.Windows.Media.Color.FromArgb(24, 255, 255, 255)),
                Margin = new Thickness(0, 0, 0, 6),
                Padding = new Thickness(12, 10, 12, 10),
                Content = new StackPanel
                {
                    Children =
                    {
                        new TextBlock { Text = string.IsNullOrWhiteSpace(n.Title) ? "Untitled" : n.Title, Foreground = (System.Windows.Media.Brush)FindResource("TextPrimaryBrush"), FontSize = 13.5, FontWeight = FontWeights.SemiBold },
                        new TextBlock { Text = string.IsNullOrWhiteSpace(snippet) ? "No additional text" : snippet, Foreground = (System.Windows.Media.Brush)FindResource("TextSecondaryBrush"), FontSize = 11, Margin = new Thickness(0, 2, 0, 2) },
                        new TextBlock { Text = n.UpdatedAt, Foreground = (System.Windows.Media.Brush)FindResource("AccentBrush"), FontSize = 10 }
                    }
                }
            };
            btn.Click += (_, _) => { _activeNote = n; RenderNotes(); };
            NotesListStack.Children.Add(btn);
        }

        NoteTitleBox.Text = _activeNote?.Title ?? string.Empty;
        NoteBodyBox.Text = _activeNote?.Body ?? string.Empty;
        UpdateNoteMeta();
    }

    private void UpdateNoteMeta()
    {
        var text = NoteBodyBox.Text ?? "";
        int words = text.Split(new[] { ' ', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries).Length;
        NoteMetaText.Text = $"{_activeNote?.UpdatedAt ?? "Draft"} · {words} words · {text.Length} chars";
    }

    private void NoteBodyBox_TextChanged(object sender, TextChangedEventArgs e) => UpdateNoteMeta();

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
