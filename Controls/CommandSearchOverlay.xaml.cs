using System.Windows;
using System.Windows.Input;
using Notch2027.Models;
using Notch2027.Services;

namespace Notch2027.Controls;

public record SearchResultItem(string Category, string Title, string Subtitle, Action Execute);

public partial class CommandSearchOverlay : System.Windows.Controls.UserControl
{
    private PlannerDbService? _db;
    private FocusTimerService? _focus;
    private SettingsService? _settings;
    private Action<string>? _navigate;
    private List<SearchResultItem> _currentItems = new();

    public CommandSearchOverlay()
    {
        InitializeComponent();
    }

    public void Initialize(PlannerDbService db, FocusTimerService focus, SettingsService settings, Action<string> navigate)
    {
        _db = db;
        _focus = focus;
        _settings = settings;
        _navigate = navigate;
    }

    public void Open()
    {
        Visibility = Visibility.Visible;
        SearchBox.Text = string.Empty;
        RefreshResults("");
        MacMotion.AnimateViewAppear(PaletteCard);
        SearchBox.Focus();
    }

    public void Close()
    {
        Visibility = Visibility.Collapsed;
    }

    private void RefreshResults(string query)
    {
        var q = query.Trim();
        var items = new List<SearchResultItem>();

        // 1. Quick Commands
        var commands = new List<SearchResultItem>
        {
            new("Command", "Switch Style → Frosted Grain", "Luminous grainy frosted glass preset", () => ApplyTheme(AppTheme.FrostedGrain)),
            new("Command", "Switch Style → Liquid Glass", "Airy cool-slate translucent glass", () => ApplyTheme(AppTheme.LiquidGlass)),
            new("Command", "Switch Style → Dark Smoked", "High-contrast deep obsidian glass", () => ApplyTheme(AppTheme.ReelDark)),
            new("Command", "Start / Pause Focus Timer", "Toggle active Pomodoro session", () => _focus?.ToggleStartPause()),
            new("Navigate", "Open Clean View", "Minimal desktop WidgetKit studio", () => _navigate?.Invoke("Clean")),
            new("Navigate", "Open Today Dashboard", "Bento daily command center", () => _navigate?.Invoke("Today")),
            new("Navigate", "Open Week Momentum", "7-day planner & analytics", () => _navigate?.Invoke("Week")),
            new("Navigate", "Open 2027 Vision Map", "5 big goals & mind maps", () => _navigate?.Invoke("2027")),
            new("Navigate", "Open Full Notes", "All personal notes & scratchpads", () => _navigate?.Invoke("Notes"))
        };

        if (_db != null)
        {
            foreach (var t in _db.GetAllTasks().Take(25))
            {
                var task = t;
                items.Add(new SearchResultItem("Task", task.Title, $"{task.Date} · {(task.IsDone ? "Completed" : "Open")} · Click to toggle", () =>
                {
                    task.IsDone = !task.IsDone;
                    _db.SaveTask(task);
                    _navigate?.Invoke("Today");
                }));
            }

            foreach (var ev in _db.GetEvents())
            {
                items.Add(new SearchResultItem("Event", ev.Title, $"{ev.DateLabel} · {ev.TimeLabel}", () => _navigate?.Invoke("Today")));
            }

            foreach (var n in _db.GetNotes())
            {
                var preview = (n.Body ?? "").Replace("\r", " ").Replace("\n", " ");
                if (preview.Length > 60) preview = preview[..60] + "…";
                items.Add(new SearchResultItem("Note", string.IsNullOrWhiteSpace(n.Title) ? "Untitled Note" : n.Title, preview, () => _navigate?.Invoke("Notes")));
            }

            foreach (var h in _db.GetHabits())
            {
                var habit = h;
                items.Add(new SearchResultItem("Habit", habit.Name, "Daily habit · Click to toggle today", () =>
                {
                    var today = DateTime.Today.ToString("yyyy-MM-dd");
                    if (habit.CompletedDates.Contains(today)) habit.CompletedDates.Remove(today);
                    else habit.CompletedDates.Add(today);
                    _db.SaveHabit(habit);
                    _navigate?.Invoke("Today");
                }));
            }
        }

        items.AddRange(commands);

        _currentItems = string.IsNullOrWhiteSpace(q)
            ? commands.Concat(items.Where(i => i.Category != "Command" && i.Category != "Navigate").Take(6)).ToList()
            : items.Where(i =>
                i.Title.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                i.Subtitle.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                i.Category.Contains(q, StringComparison.OrdinalIgnoreCase)).Take(12).ToList();

        ResultsList.ItemsSource = _currentItems;
        if (_currentItems.Count > 0) ResultsList.SelectedIndex = 0;

        EmptyStateText.Visibility = _currentItems.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ApplyTheme(AppTheme theme)
    {
        if (_settings == null) return;
        _settings.Current.Theme = theme;
        ThemeService.ApplyTheme(theme);
        _settings.Save();
    }

    private void SearchBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e) =>
        RefreshResults(SearchBox.Text);

    private void SearchBox_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { Close(); e.Handled = true; }
        else if (e.Key == Key.Down && ResultsList.SelectedIndex < _currentItems.Count - 1) { ResultsList.SelectedIndex++; e.Handled = true; }
        else if (e.Key == Key.Up && ResultsList.SelectedIndex > 0) { ResultsList.SelectedIndex--; e.Handled = true; }
        else if (e.Key == Key.Enter) { RunSelected(); e.Handled = true; }
    }

    private void ResultsList_Activate(object sender, MouseButtonEventArgs e) => RunSelected();

    private void RunSelected()
    {
        if (ResultsList.SelectedItem is SearchResultItem item)
        {
            Close();
            item.Execute();
        }
    }

    private void Backdrop_MouseDown(object sender, MouseButtonEventArgs e) => Close();
    private void Card_MouseDown(object sender, MouseButtonEventArgs e) => e.Handled = true;
}
