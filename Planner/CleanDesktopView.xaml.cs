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

public partial class CleanDesktopView : System.Windows.Controls.UserControl
{
    private const string QuickNoteId = "clean-desktop-quick-note";

    private readonly SettingsService _settings;
    private readonly PlannerDbService _db;
    private readonly MediaService _media;
    private readonly FocusTimerService _focus;
    private readonly WeatherService _weather;
    private readonly DispatcherTimer _timer;
    private ulong _prevIdle, _prevKernel, _prevUser;
    private DateTime _calMonth = new(DateTime.Today.Year, DateTime.Today.Month, 1);
    private List<(string Text, bool Done)> _quickNotes = new();

    [StructLayout(LayoutKind.Sequential)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength, dwMemoryLoad;
        public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll")] private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);
    [DllImport("kernel32.dll")] private static extern bool GetSystemTimes(out ulong idle, out ulong kernel, out ulong user);

    public CleanDesktopView(
        SettingsService settings,
        PlannerDbService db,
        MediaService media,
        FocusTimerService focus,
        WeatherService weather)
    {
        InitializeComponent();
        _settings = settings;
        _db = db;
        _media = media;
        _focus = focus;
        _weather = weather;

        GetSystemTimes(out _prevIdle, out _prevKernel, out _prevUser);
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _timer.Tick += (_, _) => UpdateLiveMetrics();

        Loaded += async (_, _) =>
        {
            _media.StateChanged -= UpdateMedia;
            _media.StateChanged += UpdateMedia;
            _focus.Tick -= UpdateFocusDial;
            _focus.Tick += UpdateFocusDial;

            ApplyWidgetVisibility();
            BuildCalendar();
            LoadQuickNotes();
            RenderReminders();
            UpdateLiveMetrics();
            UpdateMedia(_media.CurrentState);
            UpdateFocusDial();
            UpdateWater();
            await UpdateWeatherAsync();
            _timer.Start();

            MacMotion.AnimateStagger(new UIElement[]
            {
                ClockDateWidget, WeatherWidget, CalendarWidget, FocusDialWidget,
                HydrationWidget, QuickNoteWidget, RemindersWidget, NowPlayingWidget, SystemRingsWidget
            });
        };
        Unloaded += (_, _) =>
        {
            _timer.Stop();
            _media.StateChanged -= UpdateMedia;
            _focus.Tick -= UpdateFocusDial;
        };
    }

    public void SetPollingPaused(bool paused)
    {
        if (paused) _timer.Stop();
        else if (IsLoaded) { UpdateLiveMetrics(); _timer.Start(); }
    }

    private void ApplyWidgetVisibility()
    {
        bool On(string k) => !_settings.Current.CleanWidgets.TryGetValue(k, out var v) || v;

        ClockDateWidget.Visibility = On("ClockDate") ? Visibility.Visible : Visibility.Collapsed;
        WeatherWidget.Visibility = On("Weather") ? Visibility.Visible : Visibility.Collapsed;
        CalendarWidget.Visibility = On("Calendar") ? Visibility.Visible : Visibility.Collapsed;
        FocusDialWidget.Visibility = On("FocusDial") ? Visibility.Visible : Visibility.Collapsed;
        HydrationWidget.Visibility = On("Hydration") ? Visibility.Visible : Visibility.Collapsed;
        QuickNoteWidget.Visibility = On("QuickNote") ? Visibility.Visible : Visibility.Collapsed;
        RemindersWidget.Visibility = On("Reminders") ? Visibility.Visible : Visibility.Collapsed;
        NowPlayingWidget.Visibility = On("NowPlaying") ? Visibility.Visible : Visibility.Collapsed;
        SystemRingsWidget.Visibility = On("SystemRings") ? Visibility.Visible : Visibility.Collapsed;

        ChkClockDate.IsChecked = On("ClockDate");
        ChkWeather.IsChecked = On("Weather");
        ChkCalendar.IsChecked = On("Calendar");
        ChkFocusDial.IsChecked = On("FocusDial");
        ChkHydration.IsChecked = On("Hydration");
        ChkQuickNote.IsChecked = On("QuickNote");
        ChkReminders.IsChecked = On("Reminders");
        ChkNowPlaying.IsChecked = On("NowPlaying");
        ChkSystemRings.IsChecked = On("SystemRings");
    }

    private void BuildCalendar()
    {
        CalMonthText.Text = _calMonth.ToString("MMMM").ToUpperInvariant();
        CalDaysGrid.Children.Clear();

        int offset = (int)_calMonth.DayOfWeek;
        int days = DateTime.DaysInMonth(_calMonth.Year, _calMonth.Month);
        var today = DateTime.Today;

        for (int i = 0; i < offset; i++)
            CalDaysGrid.Children.Add(new TextBlock());

        var coral = (System.Windows.Media.Brush)FindResource("CoralBrush");
        var primary = (System.Windows.Media.Brush)FindResource("TextPrimaryBrush");

        for (int d = 1; d <= days; d++)
        {
            bool isToday = _calMonth.Year == today.Year && _calMonth.Month == today.Month && d == today.Day;
            var cell = new Border
            {
                Width = 22,
                Height = 20,
                CornerRadius = new CornerRadius(10),
                Background = isToday ? coral : System.Windows.Media.Brushes.Transparent,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            cell.Child = new TextBlock
            {
                Text = d.ToString(),
                FontSize = 10.5,
                FontWeight = isToday ? FontWeights.Bold : FontWeights.Medium,
                Foreground = isToday ? System.Windows.Media.Brushes.White : primary,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            CalDaysGrid.Children.Add(cell);
        }
    }

    private void CalPrev_Click(object sender, RoutedEventArgs e) { _calMonth = _calMonth.AddMonths(-1); BuildCalendar(); }
    private void CalNext_Click(object sender, RoutedEventArgs e) { _calMonth = _calMonth.AddMonths(1); BuildCalendar(); }

    private void RenderReminders()
    {
        var today = DateTime.Today.ToString("yyyy-MM-dd");
        var tasks = _db.GetTasksForDate(today);
        RemindersCountText.Text = tasks.Count(t => !t.IsDone).ToString();
        CleanRemindersStack.Children.Clear();

        var primary = (System.Windows.Media.Brush)FindResource("TextPrimaryBrush");
        var secondary = (System.Windows.Media.Brush)FindResource("TextSecondaryBrush");
        var success = (System.Windows.Media.Brush)FindResource("SuccessBrush");

        foreach (var task in tasks)
        {
            var t = task;
            var wrapper = new Border
            {
                BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(24, 255, 255, 255)),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(0, 7, 0, 7),
                Cursor = System.Windows.Input.Cursors.Hand
            };

            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var dot = new Ellipse
            {
                Width = 8, Height = 8,
                Fill = t.IsDone ? success : new SolidColorBrush(System.Windows.Media.Color.FromArgb(90, 255, 255, 255)),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0)
            };
            Grid.SetColumn(dot, 0);

            var title = new TextBlock
            {
                Text = t.Title,
                Foreground = t.IsDone ? secondary : primary,
                TextDecorations = t.IsDone ? TextDecorations.Strikethrough : null,
                FontSize = 12,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(title, 1);

            var time = new TextBlock
            {
                Text = t.TimeSlot,
                Foreground = secondary,
                FontSize = 10.5,
                Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(time, 2);

            row.Children.Add(dot); row.Children.Add(title); row.Children.Add(time);
            wrapper.Child = row;
            wrapper.MouseLeftButtonUp += (_, _) =>
            {
                t.IsDone = !t.IsDone;
                _db.SaveTask(t);
                RenderReminders();
                MacMotion.PulsePop(RemindersCountText);
            };
            CleanRemindersStack.Children.Add(wrapper);
        }
    }

    private void ToggleQuickAddReminder_Click(object sender, RoutedEventArgs e)
    {
        ReminderAddBar.Visibility = ReminderAddBar.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
        if (ReminderAddBar.Visibility == Visibility.Visible) ReminderAddInput.Focus();
    }

    private void ReminderAddInput_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            var parsed = BrainDumpParser.Parse(ReminderAddInput.Text);
            foreach (var t in parsed) _db.SaveTask(t);
            ReminderAddInput.Text = string.Empty;
            ReminderAddBar.Visibility = Visibility.Collapsed;
            RenderReminders();
        }
    }

    private void LoadQuickNotes()
    {
        var existing = _db.GetNotes().FirstOrDefault(n => n.Id == QuickNoteId);
        var raw = existing?.Body ?? "Focus on consistency\nHydrate & move\nBuild something great today";
        _quickNotes = raw.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(line =>
            {
                var trimmed = line.Trim().TrimStart('•', '-', ' ');
                bool done = trimmed.StartsWith("[x] ", StringComparison.OrdinalIgnoreCase);
                if (done) trimmed = trimmed[4..];
                return (trimmed, done);
            }).ToList();
        RenderQuickNotes();
    }

    private void SaveQuickNotes()
    {
        var body = string.Join("\n", _quickNotes.Select(n => n.Done ? $"[x] {n.Text}" : n.Text));
        _db.SaveNote(new NoteItem
        {
            Id = QuickNoteId,
            Title = "Desktop Quick Note",
            Body = body,
            UpdatedAt = DateTime.Now.ToString("MMM d, HH:mm")
        });
        QuickNoteStatus.Text = "Saved";
    }

    private void RenderQuickNotes()
    {
        QuickNoteListStack.Children.Clear();
        var primary = (System.Windows.Media.Brush)FindResource("TextPrimaryBrush");
        var secondary = (System.Windows.Media.Brush)FindResource("TextSecondaryBrush");
        var success = (System.Windows.Media.Brush)FindResource("SuccessBrush");

        for (int i = 0; i < _quickNotes.Count; i++)
        {
            int idx = i;
            var item = _quickNotes[i];
            var row = new Grid { Margin = new Thickness(0, 0, 0, 7), Cursor = System.Windows.Input.Cursors.Hand };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var circle = new Border
            {
                Width = 14, Height = 14, CornerRadius = new CornerRadius(7),
                BorderBrush = item.Done ? success : new SolidColorBrush(System.Windows.Media.Color.FromArgb(120, 255, 255, 255)),
                BorderThickness = new Thickness(1.3),
                Background = item.Done ? success : System.Windows.Media.Brushes.Transparent,
                Margin = new Thickness(0, 0, 9, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(circle, 0);

            var tb = new TextBlock
            {
                Text = item.Text,
                Foreground = item.Done ? secondary : primary,
                TextDecorations = item.Done ? TextDecorations.Strikethrough : null,
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            Grid.SetColumn(tb, 1);

            var del = new System.Windows.Controls.Button
            {
                Content = "×", Background = System.Windows.Media.Brushes.Transparent, BorderThickness = new Thickness(0),
                Foreground = secondary, FontSize = 12, Padding = new Thickness(4, 0, 0, 0), Cursor = System.Windows.Input.Cursors.Hand
            };
            del.Click += (_, e) => { e.Handled = true; _quickNotes.RemoveAt(idx); SaveQuickNotes(); RenderQuickNotes(); };
            Grid.SetColumn(del, 2);

            row.Children.Add(circle); row.Children.Add(tb); row.Children.Add(del);
            row.MouseLeftButtonUp += (_, _) =>
            {
                _quickNotes[idx] = (item.Text, !item.Done);
                SaveQuickNotes();
                RenderQuickNotes();
            };
            QuickNoteListStack.Children.Add(row);
        }
    }

    private void QuickNoteInput_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter && !string.IsNullOrWhiteSpace(QuickNoteInput.Text))
        {
            _quickNotes.Add((QuickNoteInput.Text.Trim(), false));
            QuickNoteInput.Text = string.Empty;
            SaveQuickNotes();
            RenderQuickNotes();
        }
    }

    private void UpdateFocusDial()
    {
        CleanFocusTime.Text = _focus.FormattedRemaining;
        CleanFocusIcon.Data = (Geometry)FindResource(_focus.IsRunning ? "IconPause" : "IconPlay");
        const double circ = 57.6; // 116px circle, 6px stroke
        double progress = Math.Max(0.18, _focus.Progress); // Subtle visible arc even at rest
        CleanFocusRing.StrokeDashArray = new DoubleCollection { Math.Clamp(progress, 0, 1) * circ, circ };
    }

    private void UpdateMedia(Notch2027.Services.MediaState s)
    {
        CleanTrackTitle.Text = s.Title;
        CleanTrackArtist.Text = s.Artist;
        CleanPlayIcon.Data = (Geometry)FindResource(s.IsPlaying ? "IconPause" : "IconPlay");

        if (s.Thumbnail != null)
        {
            CleanAlbumArt.Source = s.Thumbnail;
            CleanAlbumArt.Visibility = Visibility.Visible;
            CleanMediaFallback.Visibility = Visibility.Collapsed;
        }
        else
        {
            CleanAlbumArt.Source = null;
            CleanAlbumArt.Visibility = Visibility.Collapsed;
            CleanMediaFallback.Visibility = Visibility.Visible;
        }
    }

    private void UpdateWater()
    {
        var log = _db.GetDailyLog(DateTime.Today.ToString("yyyy-MM-dd"));
        CleanWaterText.Text = log.WaterCups.ToString();
        CleanWaterGlass.SetFillRatio(log.WaterCups / 8.0);
    }

    private async Task UpdateWeatherAsync()
    {
        var wx = await _weather.GetWeatherAsync(_settings.Current.WeatherCity);
        if (wx == null) return;
        CleanWxCity.Text = wx.City;
        CleanWxTemp.Text = $"{Math.Round(wx.TempC)}°";
        CleanWxCond.Text = wx.Condition;
        HeroWeatherText.Text = $"{Math.Round(wx.TempC)}°C · {wx.City}";
    }

    private void UpdateLiveMetrics()
    {
        var now = DateTime.Now;
        var day = now.ToString("dddd").ToUpperInvariant();
        BigDayText.Text = string.Join("  ", day.ToCharArray());
        BigDateText.Text = $"{now:dd MMMM, yyyy}".ToUpperInvariant();
        BigTimeText.Text = now.ToString("HH:mm");

        const double ringCirc = 26.8; // 38px circle, 4px stroke

        if (GetSystemTimes(out ulong idle, out ulong kernel, out ulong user))
        {
            ulong idleDiff = idle - _prevIdle;
            ulong totalDiff = (kernel - _prevKernel) + (user - _prevUser);
            _prevIdle = idle; _prevKernel = kernel; _prevUser = user;
            double cpu = totalDiff > 0 ? Math.Clamp((1.0 - (double)idleDiff / totalDiff) * 100.0, 0, 100) : 0;
            CpuLabel.Text = $"CPU {(int)Math.Round(cpu)}%";
            CpuRing.StrokeDashArray = new DoubleCollection { (cpu / 100.0) * ringCirc, ringCirc };
        }

        var mem = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        if (GlobalMemoryStatusEx(ref mem))
        {
            double tot = mem.ullTotalPhys / (1024.0 * 1024.0 * 1024.0);
            double used = (mem.ullTotalPhys - mem.ullAvailPhys) / (1024.0 * 1024.0 * 1024.0);
            RamLabel.Text = $"RAM {mem.dwMemoryLoad}%";
            RamSub.Text = $"{used:F1} / {tot:F0} GB";
            RamRing.StrokeDashArray = new DoubleCollection { (mem.dwMemoryLoad / 100.0) * ringCirc, ringCirc };
        }

        var (bp, plugged) = Win32Helper.GetBatteryStatus();
        BattLabel.Text = $"{bp}%";
        BattSub.Text = plugged ? "Plugged In" : "On Battery";
        BattRing.StrokeDashArray = new DoubleCollection { (bp / 100.0) * ringCirc, ringCirc };

        var start = new DateTime(now.Year, 1, 1);
        var next = new DateTime(now.Year + 1, 1, 1);
        double pct = Math.Clamp((now - start).TotalDays / (next - start).TotalDays, 0, 1);
        int left = Math.Max(0, (int)Math.Ceiling((next - now).TotalDays));
        YearLabel.Text = $"{now.Year} {(int)Math.Round(pct * 100)}%";
        YearSub.Text = $"{left}d to {next.Year}";
        YearRing.StrokeDashArray = new DoubleCollection { pct * ringCirc, ringCirc };
    }

    private void CleanFocusToggle_Click(object sender, RoutedEventArgs e) { _focus.ToggleStartPause(); MacMotion.PulsePop(CleanFocusToggleBtn); }
    private void CleanWaterPlus_Click(object sender, RoutedEventArgs e)
    {
        var log = _db.GetDailyLog(DateTime.Today.ToString("yyyy-MM-dd"));
        log.WaterCups = Math.Min(16, log.WaterCups + 1);
        _db.SaveDailyLog(log); UpdateWater(); MacMotion.PulsePop(CleanWaterText);
    }
    private void CleanWaterMinus_Click(object sender, RoutedEventArgs e)
    {
        var log = _db.GetDailyLog(DateTime.Today.ToString("yyyy-MM-dd"));
        log.WaterCups = Math.Max(0, log.WaterCups - 1);
        _db.SaveDailyLog(log); UpdateWater(); MacMotion.PulsePop(CleanWaterText);
    }

    private async void CleanPlayPause_Click(object sender, RoutedEventArgs e) => await _media.TogglePlayPauseAsync();
    private async void CleanPrev_Click(object sender, RoutedEventArgs e) => await _media.PreviousAsync();
    private async void CleanNext_Click(object sender, RoutedEventArgs e) => await _media.NextAsync();

    private void CustomizeBtn_Click(object sender, RoutedEventArgs e)
    {
        CustomizePopup.Visibility = CustomizePopup.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
        if (CustomizePopup.Visibility == Visibility.Visible) MacMotion.AnimateViewAppear(CustomizePopup);
    }

    private void WidgetToggle_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.CheckBox cb && cb.Tag is string key)
        {
            _settings.Current.CleanWidgets[key] = cb.IsChecked == true;
            _settings.Save();
            ApplyWidgetVisibility();
        }
    }
}
