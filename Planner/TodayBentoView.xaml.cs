using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Notch2027.Models;
using Notch2027.Services;

namespace Notch2027.Planner;

public partial class TodayBentoView : System.Windows.Controls.UserControl
{
    private const string TodayQuickNoteId = "today-dashboard-quick-note";

    private readonly SettingsService _settings;
    private readonly PlannerDbService _db;
    private readonly MediaService _media;
    private readonly FocusTimerService _focus;
    private readonly WeatherService _weather;
    private readonly Action _onOpenNotes;
    private readonly DispatcherTimer _sysTimer;
    private readonly DispatcherTimer _noteAutosaveTimer;
    private readonly string _today = DateTime.Today.ToString("yyyy-MM-dd");

    private DailyLog _log = new();
    private ulong _prevIdle, _prevKernel, _prevUser;
    private bool _loadingNote;

    [StructLayout(LayoutKind.Sequential)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength, dwMemoryLoad;
        public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll")] private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);
    [DllImport("kernel32.dll")] private static extern bool GetSystemTimes(out ulong idle, out ulong kernel, out ulong user);

    public TodayBentoView(
        SettingsService settings,
        PlannerDbService db,
        MediaService media,
        FocusTimerService focus,
        WeatherService weather,
        Action onOpenNotes)
    {
        InitializeComponent();
        _settings = settings;
        _db = db;
        _media = media;
        _focus = focus;
        _weather = weather;
        _onOpenNotes = onOpenNotes;

        GetSystemTimes(out _prevIdle, out _prevKernel, out _prevUser);
        _sysTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _sysTimer.Tick += (_, _) => UpdateSystemGauges();

        _noteAutosaveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
        _noteAutosaveTimer.Tick += (_, _) =>
        {
            _noteAutosaveTimer.Stop();
            PersistTodayNote();
        };

        Loaded += async (_, _) =>
        {
            _media.StateChanged -= UpdateMedia;
            _media.StateChanged += UpdateMedia;
            _focus.Tick -= UpdateFocus;
            _focus.Tick += UpdateFocus;

            RefreshAll();
            await UpdateWeatherAsync();
            _sysTimer.Start();
        };
        Unloaded += (_, _) =>
        {
            _sysTimer.Stop();
            _noteAutosaveTimer.Stop();
            _media.StateChanged -= UpdateMedia;
            _focus.Tick -= UpdateFocus;
        };
    }

    public void SetPollingPaused(bool paused)
    {
        if (paused) _sysTimer.Stop();
        else if (IsLoaded) { UpdateSystemGauges(); _sysTimer.Start(); }
    }

    public void ResetLayout()
    {
        RowTop.Height = new GridLength(1.05, GridUnitType.Star);
        RowMid.Height = new GridLength(1.75, GridUnitType.Star);
        RowBot.Height = new GridLength(1.55, GridUnitType.Star);

        TopCol0.Width = new GridLength(1.05, GridUnitType.Star);
        TopCol1.Width = new GridLength(2.15, GridUnitType.Star);

        MidCol0.Width = new GridLength(1.1, GridUnitType.Star);
        MidCol1.Width = new GridLength(1.15, GridUnitType.Star);
        MidCol2.Width = new GridLength(0.88, GridUnitType.Star);
        MidCol3.Width = new GridLength(1.05, GridUnitType.Star);

        BotCol0.Width = new GridLength(1.05, GridUnitType.Star);
        BotCol1.Width = new GridLength(1.35, GridUnitType.Star);
        BotCol2.Width = new GridLength(1.2, GridUnitType.Star);
    }

    public void RefreshAll()
    {
        _log = _db.GetDailyLog(_today);
        RenderDateHeader();
        RenderTasks();
        RenderWater();
        UpdateFocus();
        UpdateSystemGauges();
        RenderEvents();
        UpdateMedia(_media.CurrentState);
        LoadQuickNote();
        RenderHabits();
    }

    private void RenderDateHeader()
    {
        var now = DateTime.Now;
        MonthDayText.Text = now.ToString("MMM dd").ToUpperInvariant();
        DayNameText.Text = now.ToString("dddd");
        var nextYear = new DateTime(now.Year + 1, 1, 1);
        int daysLeft = Math.Max(0, (int)Math.Ceiling((nextYear - now).TotalDays));
        DaysTo2027Text.Text = $"{daysLeft} days to {nextYear.Year}";
    }

    private async Task UpdateWeatherAsync()
    {
        var wx = await _weather.GetWeatherAsync(_settings.Current.WeatherCity);
        if (wx == null) return;
        TodayWxTemp.Text = $"{Math.Round(wx.TempC)}°";
        TodayWxCond.Text = wx.Condition;
        TodayWxCity.Text = wx.City;
    }

    private void RenderTasks()
    {
        var tasks = _db.GetTasksForDate(_today);
        int done = tasks.Count(t => t.IsDone);
        PlanCounterText.Text = $"{done} / {tasks.Count}";
        PlanTasksStack.Children.Clear();

        var accent = BrushRes("AccentBrush");
        var primary = BrushRes("TextPrimaryBrush");
        var secondary = BrushRes("TextSecondaryBrush");

        foreach (var task in tasks)
        {
            var t = task;
            var row = new Grid { Margin = new Thickness(0, 0, 0, 9), Cursor = System.Windows.Input.Cursors.Hand };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // Rounded square macOS checkbox
            var box = new Border
            {
                Width = 18, Height = 18, CornerRadius = new CornerRadius(5),
                Background = t.IsDone ? accent : System.Windows.Media.Brushes.Transparent,
                BorderBrush = t.IsDone ? accent : new SolidColorBrush(System.Windows.Media.Color.FromArgb(110, 255, 255, 255)),
                BorderThickness = new Thickness(1.4),
                Margin = new Thickness(0, 0, 10, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            if (t.IsDone)
            {
                box.Child = new System.Windows.Shapes.Path
                {
                    Data = (Geometry)FindResource("IconCheck"),
                    Stroke = new SolidColorBrush(System.Windows.Media.Color.FromRgb(10, 14, 24)),
                    StrokeThickness = 2.4,
                    Width = 11, Height = 11, Stretch = Stretch.Uniform,
                    HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
            }
            Grid.SetColumn(box, 0);

            var title = new TextBlock
            {
                Text = t.Title,
                Foreground = t.IsDone ? secondary : primary,
                TextDecorations = t.IsDone ? TextDecorations.Strikethrough : null,
                FontSize = 13.5,
                FontWeight = FontWeights.Medium,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(title, 1);

            var del = new System.Windows.Controls.Button
            {
                Content = "×", Background = System.Windows.Media.Brushes.Transparent, BorderThickness = new Thickness(0),
                Foreground = secondary, FontSize = 12, Padding = new Thickness(6, 0, 0, 0), Cursor = System.Windows.Input.Cursors.Hand
            };
            del.Click += (_, e) => { e.Handled = true; _db.DeleteTask(t.Id); RenderTasks(); };
            Grid.SetColumn(del, 2);

            row.Children.Add(box); row.Children.Add(title); row.Children.Add(del);
            row.MouseLeftButtonUp += (_, _) => { t.IsDone = !t.IsDone; _db.SaveTask(t); RenderTasks(); };
            PlanTasksStack.Children.Add(row);
        }
    }

    private void RenderWater()
    {
        int ml = _log.WaterCups * 250;
        double ratio = Math.Clamp(ml / 2000.0, 0, 1);
        WaterMlText.Text = ml.ToString();
        WaterPctText.Text = $"{(int)Math.Round(ratio * 100)}%";
        WaterBarFill.Width = Math.Max(8, 160 * ratio);
        WaterGlass.SetFillRatio(ratio);
    }

    private void UpdateFocus()
    {
        TodayFocusText.Text = _focus.FormattedRemaining;
        TodayFocusIcon.Data = (Geometry)FindResource(_focus.IsRunning ? "IconPause" : "IconPlay");
    }

    private void UpdateSystemGauges()
    {
        const double circ = 32.5; // 68px circle, 6px stroke

        if (GetSystemTimes(out ulong idle, out ulong kernel, out ulong user))
        {
            ulong idleDiff = idle - _prevIdle;
            ulong totalDiff = (kernel - _prevKernel) + (user - _prevUser);
            _prevIdle = idle; _prevKernel = kernel; _prevUser = user;
            double cpu = totalDiff > 0 ? Math.Clamp((1.0 - (double)idleDiff / totalDiff) * 100.0, 0, 100) : 0;
            SysCpuPct.Text = $"{(int)Math.Round(cpu)}%";
            SysCpuRing.StrokeDashArray = new DoubleCollection { (cpu / 100.0) * circ, circ };
        }

        var mem = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        if (GlobalMemoryStatusEx(ref mem))
        {
            SysRamPct.Text = $"{mem.dwMemoryLoad}%";
            SysRamRing.StrokeDashArray = new DoubleCollection { (mem.dwMemoryLoad / 100.0) * circ, circ };
        }

        try
        {
            var cDrive = new DriveInfo("C");
            if (cDrive.IsReady && cDrive.TotalSize > 0)
            {
                double usedRatio = 1.0 - ((double)cDrive.AvailableFreeSpace / cDrive.TotalSize);
                SysDiskPct.Text = $"{(int)Math.Round(usedRatio * 100)}%";
                SysDiskRing.StrokeDashArray = new DoubleCollection { Math.Clamp(usedRatio, 0, 1) * circ, circ };
            }
        }
        catch { }
    }

    private void RenderEvents()
    {
        UpcomingEventsStack.Children.Clear();
        var events = _db.GetEvents();
        var primary = BrushRes("TextPrimaryBrush");
        var secondary = BrushRes("TextSecondaryBrush");

        if (events.Count == 0)
        {
            UpcomingEventsStack.Children.Add(new TextBlock
            {
                Text = "No upcoming events. Click '+ Add' to schedule one.",
                Foreground = secondary, FontSize = 12, Margin = new Thickness(0, 6, 0, 0)
            });
            return;
        }

        foreach (var ev in events.Take(5))
        {
            var item = ev;
            var row = new Grid { Margin = new Thickness(0, 0, 0, 9) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(56) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            System.Windows.Media.Brush dotBrush = BrushRes("AccentBrush");
            try { dotBrush = new SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(item.ColorHex)); } catch { }

            var dot = new Ellipse { Width = 8, Height = 8, Fill = dotBrush, Margin = new Thickness(0, 0, 9, 0), VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(dot, 0);

            var date = new TextBlock { Text = item.DateLabel, Foreground = secondary, FontSize = 12, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(date, 1);

            var title = new TextBlock { Text = item.Title, Foreground = primary, FontSize = 13, FontWeight = FontWeights.Medium, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(title, 2);

            var del = new System.Windows.Controls.Button
            {
                Content = "×", Background = System.Windows.Media.Brushes.Transparent, BorderThickness = new Thickness(0),
                Foreground = secondary, FontSize = 12, Padding = new Thickness(6, 0, 0, 0), Cursor = System.Windows.Input.Cursors.Hand
            };
            del.Click += (_, _) => { _db.DeleteEvent(item.Id); RenderEvents(); };
            Grid.SetColumn(del, 3);

            row.Children.Add(dot); row.Children.Add(date); row.Children.Add(title); row.Children.Add(del);
            UpcomingEventsStack.Children.Add(row);
        }
    }

    private void ToggleAddEvent_Click(object sender, RoutedEventArgs e)
    {
        AddEventBar.Visibility = AddEventBar.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
        if (AddEventBar.Visibility == Visibility.Visible) AddEventBox.Focus();
    }

    private void AddEventBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter && !string.IsNullOrWhiteSpace(AddEventBox.Text))
        {
            var raw = AddEventBox.Text.Trim();
            var parts = raw.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries);
            string dateLbl = DateTime.Today.AddDays(1).ToString("MMM dd");
            string title = raw;
            if (parts.Length >= 3 && parts[0].Length == 3 && int.TryParse(parts[1], out _))
            {
                dateLbl = $"{parts[0]} {parts[1]}";
                title = parts[2];
            }

            var colors = new[] { "#A58BFF", "#69B9FF", "#FF7185", "#54DDA0", "#FFC66D" };
            _db.SaveEvent(new CalendarEvent
            {
                DateLabel = dateLbl,
                Title = title,
                TimeLabel = "Scheduled",
                ColorHex = colors[Random.Shared.Next(colors.Length)]
            });
            AddEventBox.Text = string.Empty;
            AddEventBar.Visibility = Visibility.Collapsed;
            RenderEvents();
        }
    }

    private void UpdateMedia(Notch2027.Services.MediaState s)
    {
        TodayMediaTitle.Text = s.Title;
        TodayMediaArtist.Text = s.Artist;
        TodayPlayIcon.Data = (Geometry)FindResource(s.IsPlaying ? "IconPause" : "IconPlay");

        if (s.Thumbnail != null)
        {
            TodayAlbumArt.Source = s.Thumbnail;
            TodayAlbumArt.Visibility = Visibility.Visible;
            TodayMediaFallback.Visibility = Visibility.Collapsed;
        }
        else
        {
            TodayAlbumArt.Source = null;
            TodayAlbumArt.Visibility = Visibility.Collapsed;
            TodayMediaFallback.Visibility = Visibility.Visible;
        }
    }

    private void LoadQuickNote()
    {
        _loadingNote = true;
        var existing = _db.GetNotes().FirstOrDefault(n => n.Id == TodayQuickNoteId);
        TodayNotesBox.Text = existing?.Body ?? "Jot down your thoughts, ideas, or brain dump...";
        TodayNoteStatus.Text = "Saved";
        _loadingNote = false;
    }

    private void TodayNotesBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_loadingNote) return;
        TodayNoteStatus.Text = "Saving...";
        _noteAutosaveTimer.Stop();
        _noteAutosaveTimer.Start();
    }

    private void SaveTodayNote_Click(object sender, RoutedEventArgs e)
    {
        _noteAutosaveTimer.Stop();
        PersistTodayNote();
        MacMotion.PulsePop(TodayNoteStatus);
    }

    private void PersistTodayNote()
    {
        _db.SaveNote(new NoteItem
        {
            Id = TodayQuickNoteId,
            Title = "Today Quick Note",
            Body = TodayNotesBox.Text,
            UpdatedAt = DateTime.Now.ToString("MMM d, HH:mm")
        });
        TodayNoteStatus.Text = "Saved";
    }

    private void OpenFullNotes_Click(object sender, RoutedEventArgs e) => _onOpenNotes();

    private void InsertBullet_Click(object sender, RoutedEventArgs e)
    {
        TodayNotesBox.Text += (string.IsNullOrEmpty(TodayNotesBox.Text) ? "" : "\n") + "• ";
        TodayNotesBox.CaretIndex = TodayNotesBox.Text.Length;
        TodayNotesBox.Focus();
    }

    private void InsertCheckbox_Click(object sender, RoutedEventArgs e)
    {
        TodayNotesBox.Text += (string.IsNullOrEmpty(TodayNotesBox.Text) ? "" : "\n") + "☐ ";
        TodayNotesBox.CaretIndex = TodayNotesBox.Text.Length;
        TodayNotesBox.Focus();
    }

    private void RenderHabits()
    {
        var habits = _db.GetHabits();
        int doneToday = habits.Count(h => h.CompletedDates.Contains(_today));
        HabitsCounterText.Text = $"{doneToday}/{habits.Count}";
        HabitsStack.Children.Clear();

        var primary = BrushRes("TextPrimaryBrush");
        var secondary = BrushRes("TextSecondaryBrush");
        var success = BrushRes("SuccessBrush");
        var coral = BrushRes("CoralBrush");

        foreach (var h in habits)
        {
            var item = h;
            bool isDone = item.CompletedDates.Contains(_today);
            var wrapper = new Border
            {
                BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(24, 255, 255, 255)),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(0, 9, 0, 9),
                Cursor = System.Windows.Input.Cursors.Hand
            };

            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var circle = new Border
            {
                Width = 18, Height = 18, CornerRadius = new CornerRadius(9),
                BorderBrush = isDone ? success : new SolidColorBrush(System.Windows.Media.Color.FromArgb(120, 255, 255, 255)),
                BorderThickness = new Thickness(1.5),
                Background = isDone ? success : System.Windows.Media.Brushes.Transparent,
                Margin = new Thickness(0, 0, 10, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(circle, 0);

            var name = new TextBlock
            {
                Text = item.Name,
                Foreground = isDone ? secondary : primary,
                TextDecorations = isDone ? TextDecorations.Strikethrough : null,
                FontSize = 12.5,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            Grid.SetColumn(name, 1);

            var badge = new TextBlock
            {
                Text = isDone ? "Done ✓" : "Due · Today",
                Foreground = isDone ? success : coral,
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8, 0, 0, 0)
            };
            Grid.SetColumn(badge, 2);

            row.Children.Add(circle); row.Children.Add(name); row.Children.Add(badge);
            wrapper.Child = row;
            wrapper.MouseLeftButtonUp += (_, _) =>
            {
                if (item.CompletedDates.Contains(_today)) item.CompletedDates.Remove(_today);
                else item.CompletedDates.Add(_today);
                _db.SaveHabit(item);
                RenderHabits();
            };
            HabitsStack.Children.Add(wrapper);
        }
    }

    // Quick Action Handlers
    private void QaNewNote_Click(object sender, RoutedEventArgs e) => TodayNotesBox.Focus();
    private void QaFocus_Click(object sender, RoutedEventArgs e) { _focus.ToggleStartPause(); MacMotion.PulsePop(TodayFocusText); }
    private void QaTodo_Click(object sender, RoutedEventArgs e) => NewTaskBox.Focus();
    private void QaTimer_Click(object sender, RoutedEventArgs e) { _focus.SetPreset(25, "FOCUS"); _focus.ToggleStartPause(); }
    private void QaSearch_Click(object sender, RoutedEventArgs e) => OpenAppsService.SendWinKeyCombo(0x53); // Win+S Search

    private void AddTask_Click(object sender, RoutedEventArgs e) => AddSingleTask();
    private void NewTaskBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e) { if (e.Key == Key.Enter) AddSingleTask(); }
    private void AddSingleTask()
    {
        var parsed = BrainDumpParser.Parse(NewTaskBox.Text);
        foreach (var t in parsed) _db.SaveTask(t);
        NewTaskBox.Text = string.Empty;
        RenderTasks();
    }

    private void WaterGlass_Click(object sender, MouseButtonEventArgs e) => WaterPlus_Click(sender, e);
    private void WaterPlus_Click(object sender, RoutedEventArgs e) { _log.WaterCups = Math.Min(16, _log.WaterCups + 1); _db.SaveDailyLog(_log); RenderWater(); MacMotion.PulsePop(WaterMlText); }
    private void WaterMinus_Click(object sender, RoutedEventArgs e) { _log.WaterCups = Math.Max(0, _log.WaterCups - 1); _db.SaveDailyLog(_log); RenderWater(); MacMotion.PulsePop(WaterMlText); }

    private void TodayFocusToggle_Click(object sender, RoutedEventArgs e) { _focus.ToggleStartPause(); MacMotion.PulsePop(TodayFocusPlayBtn); }
    private void TodayFocusReset_Click(object sender, RoutedEventArgs e) => _focus.Reset();

    private async void TodayPlayPause_Click(object sender, RoutedEventArgs e) => await _media.TogglePlayPauseAsync();
    private async void TodayPrev_Click(object sender, RoutedEventArgs e) => await _media.PreviousAsync();
    private async void TodayNext_Click(object sender, RoutedEventArgs e) => await _media.NextAsync();

    private System.Windows.Media.Brush BrushRes(string key) => (System.Windows.Media.Brush)FindResource(key);
}
