namespace Notch2027.Models;

public class DailyLog
{
    public string Date { get; set; } = DateTime.Today.ToString("yyyy-MM-dd");
    public int WaterCups { get; set; }
    public double SleepHours { get; set; } = 7.0;
    public int MoveMinutes { get; set; }
    public string ReadingBook { get; set; } = "Atomic Habits";
    public int ReadingPages { get; set; }
    public int Mood { get; set; } = 3;   // 1..5
    public int Energy { get; set; } = 3; // 1..5
    public string OneLine { get; set; } = string.Empty;
}

public class PlanTask
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Date { get; set; } = DateTime.Today.ToString("yyyy-MM-dd");
    public string TimeSlot { get; set; } = "Anytime";
    public string Title { get; set; } = string.Empty;
    public bool IsDone { get; set; }
}

public class HabitItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = string.Empty;
    public HashSet<string> CompletedDates { get; set; } = new();
}

public class StreakItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = string.Empty;
    public string StartDate { get; set; } = DateTime.Today.ToString("yyyy-MM-dd");
    public int BestDays { get; set; }
    public int GoalDays { get; set; } = 14;

    public int CurrentDays
    {
        get
        {
            if (DateTime.TryParse(StartDate, out var start))
                return Math.Max(0, (int)(DateTime.Today - start.Date).TotalDays);
            return 0;
        }
    }
}

public class MindNode
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Label { get; set; } = string.Empty;
    public bool IsDone { get; set; }
    public List<MindNode> Children { get; set; } = new();
}

public class VisionGoal
{
    public int SlotIndex { get; set; } // 1..5
    public string Title { get; set; } = string.Empty;
    public List<MindNode> Branches { get; set; } = new();

    public int TotalNodeCount => CountNodes(Branches);
    public int CompletedNodeCount => CountCompleted(Branches);
    public double ProgressRatio => TotalNodeCount > 0 ? (double)CompletedNodeCount / TotalNodeCount : 0;

    private static int CountNodes(List<MindNode> nodes) =>
        nodes.Sum(n => 1 + CountNodes(n.Children));

    private static int CountCompleted(List<MindNode> nodes) =>
        nodes.Sum(n => (n.IsDone ? 1 : 0) + CountCompleted(n.Children));
}

public class NoteItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public string UpdatedAt { get; set; } = DateTime.Now.ToString("MMM d, HH:mm");
}

public class CalendarEvent
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string DateLabel { get; set; } = DateTime.Today.ToString("MMM dd");
    public string Title { get; set; } = string.Empty;
    public string TimeLabel { get; set; } = string.Empty;
    public string ColorHex { get; set; } = "#A58BFF";
}
