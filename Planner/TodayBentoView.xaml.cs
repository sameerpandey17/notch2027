using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Notch2027.Models;
using Notch2027.Services;

namespace Notch2027.Planner;

public partial class TodayBentoView : System.Windows.Controls.UserControl
{
    private readonly PlannerDbService _db;
    private readonly string _today = DateTime.Today.ToString("yyyy-MM-dd");
    private DailyLog _log = new();

    private static readonly string[] MoodLabels = { "Rough", "Low", "Okay", "Good", "Great" };
    private static readonly string[] EnergyLabels = { "Empty", "Low", "Steady", "High", "Full" };

    public TodayBentoView(PlannerDbService db)
    {
        InitializeComponent();
        _db = db;
        Loaded += (_, _) => RefreshAll();
    }

    public void ResetLayout()
    {
        RowTop.Height = new GridLength(1.05, GridUnitType.Star);
        RowMid.Height = new GridLength(2.2, GridUnitType.Star);
        RowBot.Height = new GridLength(1.35, GridUnitType.Star);

        TopCol0.Width = new GridLength(1.05, GridUnitType.Star);
        TopCol1.Width = new GridLength(1.95, GridUnitType.Star);

        MidCol0.Width = new GridLength(1.1, GridUnitType.Star);
        MidCol1.Width = new GridLength(1.25, GridUnitType.Star);
        MidCol2.Width = new GridLength(1.05, GridUnitType.Star);

        CenterTop.Height = new GridLength(1.15, GridUnitType.Star);
        CenterBot.Height = new GridLength(1.0, GridUnitType.Star);
        WaterCol.Width = new GridLength(1, GridUnitType.Star);
        SleepCol.Width = new GridLength(1, GridUnitType.Star);

        BotCol0.Width = new GridLength(0.95, GridUnitType.Star);
        BotCol1.Width = new GridLength(1.05, GridUnitType.Star);
        BotCol2.Width = new GridLength(1.05, GridUnitType.Star);
        BotCol3.Width = new GridLength(1.15, GridUnitType.Star);
    }

    public void RefreshAll()
    {
        _log = _db.GetDailyLog(_today);
        RenderHeader();
        RenderTasks();
        RenderWater();
        RenderSleep();
        RenderMove();
        RenderHabits();
        RenderReading();
        RenderCheckIn();
        RenderStreaks();
        RenderOneLine();
    }

    private void RenderHeader()
    {
        var now = DateTime.Now;
        MonthDayText.Text = now.ToString("MMM dd").ToUpperInvariant();
        GreetingText.Text = now.Hour < 12 ? "Good morning." : now.Hour < 18 ? "Good afternoon." : "Good evening.";

        var nextYear = new DateTime(now.Year + 1, 1, 1);
        var startOfYear = new DateTime(now.Year, 1, 1);
        double pct = Math.Clamp((now - startOfYear).TotalDays / (nextYear - startOfYear).TotalDays, 0, 1);
        int daysLeft = Math.Max(0, (int)Math.Ceiling((nextYear - now).TotalDays));

        DaysTo2027Text.Text = $"{daysLeft} days to {nextYear.Year}";
        YearPctText.Text = $"{(int)Math.Round(pct * 100)}%";
        YearBarFill.Width = Math.Max(8, 190 * pct);

        double circ = 33.5;
        YearRing.StrokeDashArray = new DoubleCollection { pct * circ, circ };
    }

    private void RenderTasks()
    {
        var tasks = _db.GetTasksForDate(_today);
        int done = tasks.Count(t => t.IsDone);
        PlanCounterText.Text = $"{done} of {tasks.Count}";
        PlanTasksStack.Children.Clear();

        foreach (var task in tasks)
        {
            var row = new Grid { Margin = new Thickness(0, 0, 0, 7) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(56) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var time = new TextBlock { Text = task.TimeSlot, Foreground = BrushRes("AccentBrush"), FontSize = 11, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(time, 0);

            var title = new TextBlock { Text = task.Title, Foreground = BrushRes(task.IsDone ? "TextSecondaryBrush" : "TextPrimaryBrush"), TextDecorations = task.IsDone ? TextDecorations.Strikethrough : null, FontSize = 12.5, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(title, 1);

            var checkBtn = new System.Windows.Controls.Button { Content = task.IsDone ? "●" : "○", Background = System.Windows.Media.Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = BrushRes(task.IsDone ? "SuccessBrush" : "TextSecondaryBrush"), FontSize = 15, Cursor = System.Windows.Input.Cursors.Hand, Padding = new Thickness(6, 0, 4, 0) };
            checkBtn.Click += (_, _) => { task.IsDone = !task.IsDone; _db.SaveTask(task); RenderTasks(); };
            Grid.SetColumn(checkBtn, 2);

            var delBtn = new System.Windows.Controls.Button { Content = "×", Background = System.Windows.Media.Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = BrushRes("TextSecondaryBrush"), FontSize = 12, Cursor = System.Windows.Input.Cursors.Hand, Padding = new Thickness(3, 0, 0, 0) };
            delBtn.Click += (_, _) => { _db.DeleteTask(task.Id); RenderTasks(); };
            Grid.SetColumn(delBtn, 3);

            row.Children.Add(time); row.Children.Add(title); row.Children.Add(checkBtn); row.Children.Add(delBtn);
            PlanTasksStack.Children.Add(row);
        }
    }

    private void RenderWater()
    {
        WaterCountText.Text = _log.WaterCups.ToString();
        WaterGlass.SetFillRatio(_log.WaterCups / 8.0);

        WaterDotsPanel.Children.Clear();
        for (int i = 0; i < 8; i++)
        {
            WaterDotsPanel.Children.Add(new Ellipse
            {
                Width = 6, Height = 6, Margin = new Thickness(0, 0, 3, 0),
                Fill = i < _log.WaterCups ? BrushRes("MacBlueBrush") : new SolidColorBrush(System.Windows.Media.Color.FromArgb(45, 255, 255, 255))
            });
        }
    }

    private void RenderSleep()
    {
        SleepHoursText.Text = $"{_log.SleepHours:0.0}h";
        var logs = _db.GetRecentLogs(7);
        double avg = logs.Average(l => l.SleepHours);
        SleepAvgText.Text = $"7d avg {avg:0.0}h";

        SleepBarsGrid.Children.Clear();
        for (int i = 0; i < logs.Count; i++)
        {
            bool isToday = i == logs.Count - 1;
            double h = Math.Clamp(logs[i].SleepHours / 10.0, 0.14, 1.0) * 34;
            SleepBarsGrid.Children.Add(new Border
            {
                Width = 10, Height = h, CornerRadius = new CornerRadius(3.5),
                VerticalAlignment = VerticalAlignment.Bottom,
                Background = isToday ? BrushRes("AccentBrush") : new SolidColorBrush(System.Windows.Media.Color.FromArgb(65, 255, 255, 255)),
                ToolTip = $"{logs[i].Date}: {logs[i].SleepHours:0.0}h"
            });
        }
    }

    private void RenderMove()
    {
        MoveMinText.Text = _log.MoveMinutes.ToString();
        double pct = Math.Clamp(_log.MoveMinutes / 30.0, 0, 1);
        double circ = 39.8;
        MoveRing.StrokeDashArray = new DoubleCollection { pct * circ, circ };
    }

    private void RenderHabits()
    {
        var habits = _db.GetHabits();
        int doneToday = habits.Count(h => h.CompletedDates.Contains(_today));
        HabitsCounterText.Text = $"{doneToday}/{habits.Count} today";
        HabitsStack.Children.Clear();

        foreach (var h in habits)
        {
            bool isDone = h.CompletedDates.Contains(_today);
            var row = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var toggle = new System.Windows.Controls.Button { Content = isDone ? "●" : "○", Background = System.Windows.Media.Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = BrushRes(isDone ? "GoldBrush" : "TextSecondaryBrush"), FontSize = 16, Cursor = System.Windows.Input.Cursors.Hand, Margin = new Thickness(0, 0, 8, 0) };
            toggle.Click += (_, _) =>
            {
                if (h.CompletedDates.Contains(_today)) h.CompletedDates.Remove(_today);
                else h.CompletedDates.Add(_today);
                _db.SaveHabit(h);
                RenderHabits();
            };
            Grid.SetColumn(toggle, 0);

            var name = new TextBlock { Text = h.Name, Foreground = BrushRes("TextPrimaryBrush"), FontSize = 12, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            Grid.SetColumn(name, 1);

            var dots = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            for (int d = 6; d >= 0; d--)
            {
                var dateKey = DateTime.Today.AddDays(-d).ToString("yyyy-MM-dd");
                bool hit = h.CompletedDates.Contains(dateKey);
                dots.Children.Add(new Ellipse
                {
                    Width = d == 0 ? 8 : 6, Height = d == 0 ? 8 : 6, Margin = new Thickness(2.5, 0, 0, 0),
                    Fill = hit ? BrushRes("AccentBrush") : new SolidColorBrush(System.Windows.Media.Color.FromArgb(40, 255, 255, 255))
                });
            }
            Grid.SetColumn(dots, 2);

            row.Children.Add(toggle); row.Children.Add(name); row.Children.Add(dots);
            HabitsStack.Children.Add(row);
        }
    }

    private void RenderReading()
    {
        BookTitleText.Text = _log.ReadingBook;
        PagesText.Text = _log.ReadingPages.ToString();
        double pct = Math.Clamp(_log.ReadingPages / 20.0, 0, 1);
        ReadingBarFill.Width = Math.Max(6, 175 * pct);
    }

    private void RenderCheckIn()
    {
        BuildRatingRow(MoodGrid, MoodLabels, _log.Mood, val => { _log.Mood = val; _db.SaveDailyLog(_log); RenderCheckIn(); });
        BuildRatingRow(EnergyGrid, EnergyLabels, _log.Energy, val => { _log.Energy = val; _db.SaveDailyLog(_log); RenderCheckIn(); });
    }

    private void BuildRatingRow(UniformGrid grid, string[] labels, int selected, Action<int> onPick)
    {
        grid.Children.Clear();
        for (int i = 1; i <= 5; i++)
        {
            int level = i;
            bool active = level == selected;
            var btn = new System.Windows.Controls.Button
            {
                Style = (Style)FindResource("PillButtonStyle"),
                Content = labels[i - 1],
                FontSize = 9.5,
                Padding = new Thickness(2, 6, 2, 6),
                Margin = new Thickness(1.5, 0, 1.5, 0),
                Background = active ? BrushRes("NavActiveBackgroundBrush") : new SolidColorBrush(System.Windows.Media.Color.FromArgb(26, 255, 255, 255)),
                Foreground = active ? BrushRes("GoldBrush") : BrushRes("TextSecondaryBrush")
            };
            btn.Click += (_, _) => onPick(level);
            grid.Children.Add(btn);
        }
    }

    private void RenderStreaks()
    {
        var streaks = _db.GetStreaks();
        StreaksStack.Children.Clear();

        foreach (var s in streaks)
        {
            var card = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            card.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });
            card.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            card.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var num = new TextBlock { Text = s.CurrentDays.ToString(), Foreground = BrushRes("GoldBrush"), FontFamily = (System.Windows.Media.FontFamily)FindResource("MacFont"), FontSize = 22, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(num, 0);

            var mid = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 8, 0) };
            mid.Children.Add(new TextBlock { Text = s.Name, Foreground = BrushRes("TextPrimaryBrush"), FontSize = 11.5, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
            var barBg = new Border { Height = 4, CornerRadius = new CornerRadius(2), Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(35, 255, 255, 255)), Margin = new Thickness(0, 4, 0, 0) };
            double pct = Math.Clamp((double)s.CurrentDays / Math.Max(1, s.GoalDays), 0, 1);
            barBg.Child = new Border { HorizontalAlignment = System.Windows.HorizontalAlignment.Left, Width = Math.Max(4, 100 * pct), CornerRadius = new CornerRadius(2), Background = BrushRes("AccentBrush") };
            mid.Children.Add(barBg);
            Grid.SetColumn(mid, 1);

            var slipBtn = new System.Windows.Controls.Button { Content = "Slipped", Style = (Style)FindResource("PillButtonStyle"), Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(30, 255, 255, 255)), FontSize = 10, Padding = new Thickness(8, 3, 8, 3), VerticalAlignment = VerticalAlignment.Center };
            slipBtn.Click += (_, _) => { s.BestDays = Math.Max(s.BestDays, s.CurrentDays); s.StartDate = _today; _db.SaveStreak(s); RenderStreaks(); };
            Grid.SetColumn(slipBtn, 2);

            card.Children.Add(num); card.Children.Add(mid); card.Children.Add(slipBtn);
            StreaksStack.Children.Add(card);
        }
    }

    private void RenderOneLine()
    {
        OneLineBox.Text = _log.OneLine;
        PastLinesStack.Children.Clear();
        foreach (var (date, line) in _db.GetPastOneLines(6))
        {
            var shortDate = DateTime.TryParse(date, out var dt) ? dt.ToString("ddd dd") : date;
            PastLinesStack.Children.Add(new TextBlock
            {
                Text = $"{shortDate}  {line}",
                Foreground = BrushRes("TextSecondaryBrush"),
                FontSize = 11,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 4)
            });
        }
    }

    private void SortBrainDump_Click(object sender, RoutedEventArgs e) => SortBrainDump();
    private void BrainDumpBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e) { if (e.Key == Key.Enter) SortBrainDump(); }
    private void SortBrainDump()
    {
        var parsed = BrainDumpParser.Parse(BrainDumpBox.Text);
        if (parsed.Count == 0) return;
        foreach (var t in parsed) _db.SaveTask(t);
        BrainDumpBox.Text = string.Empty;
        RenderTasks();
    }

    private void ChipExample_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button btn && btn.Content is string text)
            BrainDumpBox.Text = string.IsNullOrWhiteSpace(BrainDumpBox.Text) ? text : $"{BrainDumpBox.Text}, {text}";
    }

    private void AddTask_Click(object sender, RoutedEventArgs e) => AddSingleTask();
    private void NewTaskBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e) { if (e.Key == Key.Enter) AddSingleTask(); }
    private void AddSingleTask()
    {
        var parsed = BrainDumpParser.Parse(NewTaskBox.Text);
        foreach (var t in parsed) _db.SaveTask(t);
        NewTaskBox.Text = string.Empty;
        RenderTasks();
    }

    private void WaterPlus_Click(object sender, RoutedEventArgs e) { _log.WaterCups = Math.Min(16, _log.WaterCups + 1); _db.SaveDailyLog(_log); RenderWater(); }
    private void WaterMinus_Click(object sender, RoutedEventArgs e) { _log.WaterCups = Math.Max(0, _log.WaterCups - 1); _db.SaveDailyLog(_log); RenderWater(); }
    private void SleepPlus_Click(object sender, RoutedEventArgs e) { _log.SleepHours = Math.Min(14, _log.SleepHours + 0.5); _db.SaveDailyLog(_log); RenderSleep(); }
    private void SleepMinus_Click(object sender, RoutedEventArgs e) { _log.SleepHours = Math.Max(0, _log.SleepHours - 0.5); _db.SaveDailyLog(_log); RenderSleep(); }
    private void MoveAdd10_Click(object sender, RoutedEventArgs e) { _log.MoveMinutes += 10; _db.SaveDailyLog(_log); RenderMove(); }
    private void MoveAdd5_Click(object sender, RoutedEventArgs e) { _log.MoveMinutes += 5; _db.SaveDailyLog(_log); RenderMove(); }
    private void MoveSub5_Click(object sender, RoutedEventArgs e) { _log.MoveMinutes = Math.Max(0, _log.MoveMinutes - 5); _db.SaveDailyLog(_log); RenderMove(); }
    private void MoveSub10_Click(object sender, RoutedEventArgs e) { _log.MoveMinutes = Math.Max(0, _log.MoveMinutes - 10); _db.SaveDailyLog(_log); RenderMove(); }
    private void ReadAdd5_Click(object sender, RoutedEventArgs e) { _log.ReadingPages += 5; _db.SaveDailyLog(_log); RenderReading(); }
    private void ReadAdd1_Click(object sender, RoutedEventArgs e) { _log.ReadingPages += 1; _db.SaveDailyLog(_log); RenderReading(); }
    private void ReadSub1_Click(object sender, RoutedEventArgs e) { _log.ReadingPages = Math.Max(0, _log.ReadingPages - 1); _db.SaveDailyLog(_log); RenderReading(); }

    private void OneLineBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            _log.OneLine = OneLineBox.Text.Trim();
            _db.SaveDailyLog(_log);
            RenderOneLine();
        }
    }

    private System.Windows.Media.Brush BrushRes(string key) => (System.Windows.Media.Brush)FindResource(key);
}
