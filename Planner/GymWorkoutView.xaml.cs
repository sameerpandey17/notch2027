using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Notch2027.Models;
using Notch2027.Services;

namespace Notch2027.Planner;

public partial class GymWorkoutView : System.Windows.Controls.UserControl
{
    private readonly FitnessDbService _fitnessDb;
    private readonly Action _onOpenMindMap;
    private readonly DispatcherTimer _restTimer;
    private readonly DispatcherTimer _sessionStopwatch;

    private int _restRemainingSec = 90;
    private bool _restRunning;
    private int _elapsedSec;

    private static readonly SolidColorBrush CoralBrush = new(System.Windows.Media.Color.FromRgb(255, 107, 139));
    private static readonly SolidColorBrush TealBrush = new(System.Windows.Media.Color.FromRgb(78, 205, 196));
    private static readonly SolidColorBrush GoldBrush = new(System.Windows.Media.Color.FromRgb(255, 198, 109));

    public GymWorkoutView(FitnessDbService fitnessDb, Action onOpenMindMap)
    {
        InitializeComponent();
        _fitnessDb = fitnessDb;
        _onOpenMindMap = onOpenMindMap;

        _restTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _restTimer.Tick += (_, _) =>
        {
            if (_restRemainingSec > 0) _restRemainingSec--;
            else
            {
                _restRunning = false;
                _restTimer.Stop();
                System.Media.SystemSounds.Asterisk.Play();
            }
            RenderRestTimer();
        };

        _sessionStopwatch = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _sessionStopwatch.Tick += (_, _) =>
        {
            _elapsedSec++;
            WorkoutElapsedText.Text = $"{_elapsedSec / 60:D2}:{_elapsedSec % 60:D2}";
        };

        Loaded += (_, _) =>
        {
            GymNotesBox.Text = _fitnessDb.Store.GymSessionNotes;
            RefreshAll();
            _sessionStopwatch.Start();
        };
        Unloaded += (_, _) => _sessionStopwatch.Stop();
    }

    private WorkoutSplit GetActiveSplit()
    {
        var s = _fitnessDb.Store.Splits.FirstOrDefault(x => x.Id == _fitnessDb.Store.ActiveSplitId)
                ?? _fitnessDb.Store.Splits.First();
        _fitnessDb.Store.ActiveSplitId = s.Id;
        return s;
    }

    public void RefreshAll()
    {
        RenderSplitTabs();
        RenderExercises();
        RenderSessionMetrics();
        RenderWeeklyConsistency();
        RenderPerformanceTrends();
        RenderRestTimer();
    }

    private void RenderSplitTabs()
    {
        SplitTabsPanel.Children.Clear();
        var active = GetActiveSplit();

        foreach (var split in _fitnessDb.Store.Splits)
        {
            var sp = split;
            bool isSelected = sp.Id == active.Id;
            var btn = new System.Windows.Controls.Button
            {
                Style = (Style)FindResource("PillButtonStyle"),
                Content = sp.Name,
                FontSize = 12,
                FontWeight = isSelected ? FontWeights.SemiBold : FontWeights.Medium,
                Padding = new Thickness(14, 6.5, 14, 6.5),
                Margin = new Thickness(0, 0, 8, 0),
                Background = isSelected ? CoralBrush : new SolidColorBrush(System.Windows.Media.Color.FromArgb(36, 255, 255, 255)),
                Foreground = isSelected ? System.Windows.Media.Brushes.White : (System.Windows.Media.Brush)FindResource("TextSecondaryBrush")
            };
            btn.Click += (_, _) =>
            {
                _fitnessDb.Store.ActiveSplitId = sp.Id;
                _fitnessDb.Save();
                RefreshAll();
            };
            SplitTabsPanel.Children.Add(btn);
        }

        var editBtn = new System.Windows.Controls.Button
        {
            Style = (Style)FindResource("PillButtonStyle"),
            Content = "+ Edit Split",
            FontSize = 11.5,
            Padding = new Thickness(12, 6, 12, 6),
            Background = System.Windows.Media.Brushes.Transparent,
            BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(75, 255, 255, 255)),
            BorderThickness = new Thickness(1),
            Foreground = (System.Windows.Media.Brush)FindResource("TextSecondaryBrush")
        };
        editBtn.Click += (_, _) =>
        {
            EditSplitDrawer.Visibility = EditSplitDrawer.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
            if (EditSplitDrawer.Visibility == Visibility.Visible) NewSplitNameBox.Focus();
        };
        SplitTabsPanel.Children.Add(editBtn);
    }

    private void RenderExercises()
    {
        var split = GetActiveSplit();
        int done = split.Exercises.Count(e => e.IsCompleted);
        GymSubtitleText.Text = $"Active split & routine planner · {done} / {split.Exercises.Count} exercises complete";
        ActiveSplitTitle.Text = split.IsRestDay ? "Rest & Recovery Day" : $"{split.Name} Split";
        ActiveSplitMeta.Text = $"Estimated: {split.EstimatedMinutes} min · Total Exercises: {split.Exercises.Count}";

        ExercisesStack.Children.Clear();
        var primary = (System.Windows.Media.Brush)FindResource("TextPrimaryBrush");
        var secondary = (System.Windows.Media.Brush)FindResource("TextSecondaryBrush");

        foreach (var exercise in split.Exercises)
        {
            var ex = exercise;
            var card = new Border
            {
                Background = new SolidColorBrush(ex.IsCompleted
                    ? System.Windows.Media.Color.FromArgb(46, 255, 107, 139)
                    : System.Windows.Media.Color.FromArgb(28, 255, 255, 255)),
                BorderBrush = new SolidColorBrush(ex.IsCompleted
                    ? System.Windows.Media.Color.FromArgb(115, 255, 107, 139)
                    : System.Windows.Media.Color.FromArgb(30, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(12, 10, 12, 10),
                Margin = new Thickness(0, 0, 0, 8)
            };

            var root = new Grid();
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(82) });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // Coral Checkbox
            var checkBox = new Border
            {
                Width = 18, Height = 18, CornerRadius = new CornerRadius(5),
                Background = ex.IsCompleted ? CoralBrush : System.Windows.Media.Brushes.Transparent,
                BorderBrush = ex.IsCompleted ? CoralBrush : new SolidColorBrush(System.Windows.Media.Color.FromArgb(115, 255, 255, 255)),
                BorderThickness = new Thickness(1.4),
                Margin = new Thickness(0, 0, 12, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Cursor = System.Windows.Input.Cursors.Hand
            };
            if (ex.IsCompleted)
            {
                checkBox.Child = new Path
                {
                    Data = (Geometry)FindResource("IconCheck"),
                    Stroke = System.Windows.Media.Brushes.White,
                    StrokeThickness = 2.3, Width = 10, Height = 10, Stretch = Stretch.Uniform,
                    HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
            }
            checkBox.MouseLeftButtonUp += (_, _) =>
            {
                ex.IsCompleted = !ex.IsCompleted;
                _fitnessDb.Save();
                RenderExercises();
                RenderSessionMetrics();
            };
            Grid.SetColumn(checkBox, 0);

            // Title + Inline Steppers (Sets, Reps, Weight)
            var mid = new StackPanel();
            mid.Children.Add(new TextBlock
            {
                Text = ex.Name,
                Foreground = primary,
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 6)
            });

            var steppers = new WrapPanel();
            steppers.Children.Add(MakeStepper($"{ex.Sets} Sets",
                () => { ex.Sets = Math.Max(1, ex.Sets - 1); SaveAndRecalc(); },
                () => { ex.Sets = Math.Min(12, ex.Sets + 1); SaveAndRecalc(); }));
            steppers.Children.Add(MakeStepper($"{ex.Reps} Reps",
                () => { ex.Reps = Math.Max(1, ex.Reps - 1); SaveAndRecalc(); },
                () => { ex.Reps = Math.Min(30, ex.Reps + 1); SaveAndRecalc(); }));
            steppers.Children.Add(MakeStepper($"{ex.WeightKg:0.#} kg",
                () => { ex.WeightKg = Math.Max(0, ex.WeightKg - 2.5); SaveAndRecalc(); },
                () => { ex.WeightKg = Math.Min(400, ex.WeightKg + 2.5); SaveAndRecalc(); }));
            mid.Children.Add(steppers);
            Grid.SetColumn(mid, 1);

            // Live Volume Readout
            double vol = FitnessCalculator.ExerciseVolume(ex);
            var volText = new TextBlock
            {
                Text = vol > 0 ? $"{vol:N0} kg" : "Bodywt",
                Foreground = System.Windows.Media.Brushes.White,
                FontSize = 13,
                FontWeight = FontWeights.Bold,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0)
            };
            Grid.SetColumn(volText, 2);

            // Quick + Set & Delete
            var actions = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var plusSet = new System.Windows.Controls.Button
            {
                Content = "+ Set",
                Style = (Style)FindResource("PillButtonStyle"),
                Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(28, 255, 255, 255)),
                Foreground = System.Windows.Media.Brushes.White,
                FontSize = 11,
                Padding = new Thickness(8, 4, 8, 4),
                Margin = new Thickness(0, 0, 4, 0)
            };
            plusSet.Click += (_, _) => { ex.Sets++; SaveAndRecalc(); };

            var delBtn = new System.Windows.Controls.Button
            {
                Content = "×",
                Background = System.Windows.Media.Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = secondary,
                FontSize = 13,
                Padding = new Thickness(4, 2, 2, 2),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            delBtn.Click += (_, _) => { split.Exercises.Remove(ex); SaveAndRecalc(); };

            actions.Children.Add(plusSet);
            actions.Children.Add(delBtn);
            Grid.SetColumn(actions, 3);

            root.Children.Add(checkBox);
            root.Children.Add(mid);
            root.Children.Add(volText);
            root.Children.Add(actions);
            card.Child = root;
            ExercisesStack.Children.Add(card);
        }
    }

    private UIElement MakeStepper(string label, Action onMinus, Action onPlus)
    {
        var wrap = new Border
        {
            Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(42, 10, 16, 30)),
            BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(35, 255, 255, 255)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(4, 2, 4, 2),
            Margin = new Thickness(0, 0, 7, 0)
        };
        var row = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var bMinus = new System.Windows.Controls.Button { Content = "−", Background = System.Windows.Media.Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = (System.Windows.Media.Brush)FindResource("TextSecondaryBrush"), FontSize = 11, Padding = new Thickness(4, 0, 4, 0), Cursor = System.Windows.Input.Cursors.Hand };
        bMinus.Click += (_, _) => onMinus();
        var tb = new TextBlock { Text = label, Foreground = System.Windows.Media.Brushes.White, FontSize = 11.5, FontWeight = FontWeights.SemiBold, Margin = new Thickness(4, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center };
        var bPlus = new System.Windows.Controls.Button { Content = "+", Background = System.Windows.Media.Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = CoralBrush, FontSize = 11, FontWeight = FontWeights.Bold, Padding = new Thickness(4, 0, 4, 0), Cursor = System.Windows.Input.Cursors.Hand };
        bPlus.Click += (_, _) => onPlus();
        row.Children.Add(bMinus); row.Children.Add(tb); row.Children.Add(bPlus);
        wrap.Child = row;
        return wrap;
    }

    private void SaveAndRecalc()
    {
        _fitnessDb.Save();
        RenderExercises();
        RenderSessionMetrics();
    }

    private void RenderSessionMetrics()
    {
        var split = GetActiveSplit();
        double totalVol = FitnessCalculator.TotalSessionVolume(split.Exercises, completedOnly: false);
        TotalVolumeText.Text = $"{totalVol:N0} kg";

        var (topEx, est1Rm) = FitnessCalculator.TopEstimated1Rm(split.Exercises);
        Est1RmLabel.Text = $"Estimated 1RM ({(topEx.Length > 18 ? topEx[..18] + "…" : topEx)})";
        Est1RmValue.Text = $"{est1Rm:N0} kg";
        OverloadTargetText.Text = FitnessCalculator.ProgressiveOverloadTarget(split.Exercises);

        // Muscle Group Breakdown
        MuscleBreakdownStack.Children.Clear();
        var breakdown = FitnessCalculator.MuscleGroupBreakdown(split.Exercises);
        var palette = new[] { CoralBrush, TealBrush, GoldBrush, (System.Windows.Media.Brush)FindResource("AccentBrush") };
        var secondary = (System.Windows.Media.Brush)FindResource("TextSecondaryBrush");

        for (int i = 0; i < breakdown.Count; i++)
        {
            var (muscle, pct) = breakdown[i];
            var barColor = palette[i % palette.Length];
            var block = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
            var hdr = new Grid { Margin = new Thickness(0, 0, 0, 4) };
            hdr.Children.Add(new TextBlock { Text = muscle, Foreground = secondary, FontSize = 11.5 });
            hdr.Children.Add(new TextBlock { Text = $"{pct:0}%", Foreground = System.Windows.Media.Brushes.White, FontSize = 11.5, FontWeight = FontWeights.SemiBold, HorizontalAlignment = System.Windows.HorizontalAlignment.Right });
            var track = new Border { Height = 6, CornerRadius = new CornerRadius(3), Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(36, 255, 255, 255)) };
            track.Child = new Border { HorizontalAlignment = System.Windows.HorizontalAlignment.Left, Width = Math.Max(8, 200 * (pct / 100.0)), CornerRadius = new CornerRadius(3), Background = barColor };
            block.Children.Add(hdr); block.Children.Add(track);
            MuscleBreakdownStack.Children.Add(block);
        }
    }

    private void RenderWeeklyConsistency()
    {
        WeeklyBarsGrid.Children.Clear();
        var hist = _fitnessDb.Store.WorkoutHistory;
        string[] days = { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" };
        var today = DateTime.Today;
        int loggedDays = 0;

        for (int i = 0; i < 7; i++)
        {
            var d = today.AddDays(i - 6).ToString("yyyy-MM-dd");
            var entry = hist.LastOrDefault(x => x.Date == d);
            double mins = entry?.DurationMinutes ?? 0;
            if (mins > 0) loggedDays++;

            var col = new Grid { Margin = new Thickness(2, 0, 2, 0) };
            col.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            col.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var track = new Border
            {
                Width = 14, Height = 68, CornerRadius = new CornerRadius(4),
                Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(30, 255, 255, 255)),
                VerticalAlignment = VerticalAlignment.Bottom,
                ToolTip = entry != null ? $"{entry.SplitName}: {entry.DurationMinutes} min" : "Rest / No log"
            };
            double fillH = Math.Clamp(mins / 65.0, 0, 1) * 68;
            if (fillH > 0)
            {
                track.Child = new Border
                {
                    Height = Math.Max(8, fillH),
                    VerticalAlignment = VerticalAlignment.Bottom,
                    CornerRadius = new CornerRadius(4),
                    Background = CoralBrush
                };
            }
            Grid.SetRow(track, 0);

            var lbl = new TextBlock
            {
                Text = days[i],
                Foreground = (System.Windows.Media.Brush)FindResource("TextSecondaryBrush"),
                FontSize = 9,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                Margin = new Thickness(0, 4, 0, 0)
            };
            Grid.SetRow(lbl, 1);

            col.Children.Add(track); col.Children.Add(lbl);
            WeeklyBarsGrid.Children.Add(col);
        }

        WeeklyConsistencySub.Text = $"Workout minutes · {(int)Math.Round((loggedDays / 7.0) * 100)}% weekly adherence";

        // Monthly Activity Heatmap (28 days)
        MonthlyHeatmapGrid.Children.Clear();
        for (int idx = 0; idx < 28; idx++)
        {
            var dateStr = today.AddDays(-(27 - idx)).ToString("yyyy-MM-dd");
            var log = hist.LastOrDefault(x => x.Date == dateStr);
            bool hasLog = log != null;

            System.Windows.Media.Brush cellBg;
            if (hasLog && log!.TotalVolumeKg >= 7000) cellBg = new SolidColorBrush(System.Windows.Media.Color.FromArgb(200, 255, 107, 139));
            else if (hasLog) cellBg = new SolidColorBrush(System.Windows.Media.Color.FromArgb(165, 78, 205, 196));
            else if (idx % 4 == 1 || idx % 5 == 0) cellBg = new SolidColorBrush(System.Windows.Media.Color.FromArgb(95, 78, 205, 196));
            else cellBg = new SolidColorBrush(System.Windows.Media.Color.FromArgb(30, 255, 255, 255));

            MonthlyHeatmapGrid.Children.Add(new Border
            {
                Width = 22, Height = 20, CornerRadius = new CornerRadius(5),
                Margin = new Thickness(2),
                Background = cellBg,
                ToolTip = hasLog ? $"{dateStr}: {log!.SplitName} ({log.TotalVolumeKg:N0} kg)" : dateStr
            });
        }
    }

    private void RenderPerformanceTrends()
    {
        TrendChartCanvas.Children.Clear();
        var hist = _fitnessDb.Store.WorkoutHistory.TakeLast(6).ToList();
        if (hist.Count < 2) return;

        double maxPr = Math.Max(1, hist.Max(h => h.TopEstimated1Rm));
        double maxVol = Math.Max(1, hist.Max(h => h.TotalVolumeKg));
        TrendPrText.Text = $"{maxPr:0} kg";

        var prLine = new Polyline { Stroke = CoralBrush, StrokeThickness = 2.2 };
        var volLine = new Polyline { Stroke = GoldBrush, StrokeThickness = 1.8 };

        double w = 192, h = 54;
        for (int i = 0; i < hist.Count; i++)
        {
            double x = 6 + i * ((w - 12) / Math.Max(1, hist.Count - 1));
            double yPr = h - 6 - ((hist[i].TopEstimated1Rm / maxPr) * (h - 14));
            double yVol = h - 6 - ((hist[i].TotalVolumeKg / maxVol) * (h - 18));

            prLine.Points.Add(new System.Windows.Point(x, yPr));
            volLine.Points.Add(new System.Windows.Point(x, yVol));

            var dot = new Ellipse { Width = 6, Height = 6, Fill = CoralBrush };
            Canvas.SetLeft(dot, x - 3);
            Canvas.SetTop(dot, yPr - 3);
            TrendChartCanvas.Children.Add(dot);
        }

        TrendChartCanvas.Children.Insert(0, volLine);
        TrendChartCanvas.Children.Insert(1, prLine);
    }

    private void RenderRestTimer()
    {
        RestTimerText.Text = $"{_restRemainingSec / 60}:{_restRemainingSec % 60:D2}";
        RestPlayIcon.Data = (Geometry)FindResource(_restRunning ? "IconPause" : "IconPlay");
    }

    private void RestToggle_Click(object sender, RoutedEventArgs e)
    {
        if (_restRemainingSec <= 0) _restRemainingSec = 90;
        _restRunning = !_restRunning;
        if (_restRunning) _restTimer.Start(); else _restTimer.Stop();
        RenderRestTimer();
    }

    private void RestReset_Click(object sender, RoutedEventArgs e)
    {
        _restRunning = false;
        _restTimer.Stop();
        _restRemainingSec = 90;
        RenderRestTimer();
    }

    private void ToggleAddExercise_Click(object sender, RoutedEventArgs e)
    {
        AddExerciseBar.Visibility = AddExerciseBar.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
        if (AddExerciseBar.Visibility == Visibility.Visible) AddExNameBox.Focus();
    }

    private void ConfirmAddExercise_Click(object sender, RoutedEventArgs e)
    {
        var name = AddExNameBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(name)) return;
        double.TryParse(AddExWeightBox.Text, out double wt);

        GetActiveSplit().Exercises.Add(new GymExercise
        {
            Name = name,
            PrimaryMuscle = string.IsNullOrWhiteSpace(AddExMuscleBox.Text) ? "General" : AddExMuscleBox.Text.Trim(),
            Sets = 3,
            Reps = 10,
            WeightKg = wt
        });
        AddExNameBox.Text = string.Empty;
        AddExerciseBar.Visibility = Visibility.Collapsed;
        SaveAndRecalc();
    }

    private void FinishWorkout_Click(object sender, RoutedEventArgs e)
    {
        var split = GetActiveSplit();
        double vol = FitnessCalculator.TotalSessionVolume(split.Exercises, completedOnly: false);
        var (_, est1Rm) = FitnessCalculator.TopEstimated1Rm(split.Exercises);
        int mins = Math.Max(15, _elapsedSec / 60);

        var todayStr = DateTime.Today.ToString("yyyy-MM-dd");
        _fitnessDb.Store.WorkoutHistory.RemoveAll(x => x.Date == todayStr);
        _fitnessDb.Store.WorkoutHistory.Add(new WorkoutLogEntry
        {
            Date = todayStr,
            SplitName = split.Name,
            DurationMinutes = mins,
            TotalVolumeKg = vol,
            TopEstimated1Rm = est1Rm
        });
        _fitnessDb.Save();
        LoggedToastText.Text = $"Logged {vol:N0} kg ✓";
        MacMotion.PulsePop(FinishWorkoutBtn);
        RenderWeeklyConsistency();
        RenderPerformanceTrends();
    }

    private void CreateSplit_Click(object sender, RoutedEventArgs e)
    {
        var name = NewSplitNameBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(name)) return;
        var sp = new WorkoutSplit { Name = name, EstimatedMinutes = 45 };
        _fitnessDb.Store.Splits.Add(sp);
        _fitnessDb.Store.ActiveSplitId = sp.Id;
        _fitnessDb.Save();
        NewSplitNameBox.Text = string.Empty;
        EditSplitDrawer.Visibility = Visibility.Collapsed;
        RefreshAll();
    }

    private void DeleteActiveSplit_Click(object sender, RoutedEventArgs e)
    {
        if (_fitnessDb.Store.Splits.Count <= 1) return;
        var active = GetActiveSplit();
        _fitnessDb.Store.Splits.Remove(active);
        _fitnessDb.Store.ActiveSplitId = _fitnessDb.Store.Splits[0].Id;
        _fitnessDb.Save();
        EditSplitDrawer.Visibility = Visibility.Collapsed;
        RefreshAll();
    }

    private void CloseSplitDrawer_Click(object sender, RoutedEventArgs e) => EditSplitDrawer.Visibility = Visibility.Collapsed;

    private void ResetSession_Click(object sender, RoutedEventArgs e)
    {
        foreach (var ex in GetActiveSplit().Exercises) ex.IsCompleted = false;
        _elapsedSec = 0;
        WorkoutElapsedText.Text = "00:00";
        LoggedToastText.Text = "Session reset";
        SaveAndRecalc();
    }

    private void GymNotesBox_LostFocus(object sender, RoutedEventArgs e)
    {
        _fitnessDb.Store.GymSessionNotes = GymNotesBox.Text;
        _fitnessDb.Save();
    }

    private void ExportJson_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.SaveFileDialog { Filter = "JSON Files (*.json)|*.json", FileName = "notch2027-fitness.json" };
        if (dlg.ShowDialog() == true)
        {
            _fitnessDb.ExportToJson(dlg.FileName);
            LoggedToastText.Text = "Exported JSON ✓";
        }
    }

    private void ImportJson_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "JSON Files (*.json)|*.json" };
        if (dlg.ShowDialog() == true && _fitnessDb.ImportFromJson(dlg.FileName))
        {
            LoggedToastText.Text = "Imported JSON ✓";
            RefreshAll();
        }
    }

    private void OpenMindMap_Click(object sender, RoutedEventArgs e) => _onOpenMindMap();
}
