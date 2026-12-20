using System.IO;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Notch2027.Models;

namespace Notch2027.Services;

public class PlannerDbService
{
    private readonly string _connString;

    public PlannerDbService()
    {
        var appData = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Notch2027");
        Directory.CreateDirectory(appData);
        var dbPath = Path.Combine(appData, "planner.db");
        _connString = $"Data Source={dbPath}";
        InitializeSchema();
        SeedDefaultsIfEmpty();
    }

    private SqliteConnection Open()
    {
        var conn = new SqliteConnection(_connString);
        conn.Open();
        return conn;
    }

    private void InitializeSchema()
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS DailyLogs (
                Date TEXT PRIMARY KEY,
                WaterCups INTEGER NOT NULL,
                SleepHours REAL NOT NULL,
                MoveMinutes INTEGER NOT NULL,
                ReadingBook TEXT NOT NULL,
                ReadingPages INTEGER NOT NULL,
                Mood INTEGER NOT NULL,
                Energy INTEGER NOT NULL,
                OneLine TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS PlanTasks (
                Id TEXT PRIMARY KEY,
                Date TEXT NOT NULL,
                TimeSlot TEXT NOT NULL,
                Title TEXT NOT NULL,
                IsDone INTEGER NOT NULL
            );
            CREATE TABLE IF NOT EXISTS Habits (
                Id TEXT PRIMARY KEY,
                Name TEXT NOT NULL,
                CompletedDatesJson TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS Streaks (
                Id TEXT PRIMARY KEY,
                Name TEXT NOT NULL,
                StartDate TEXT NOT NULL,
                BestDays INTEGER NOT NULL,
                GoalDays INTEGER NOT NULL
            );
            CREATE TABLE IF NOT EXISTS VisionGoals (
                SlotIndex INTEGER PRIMARY KEY,
                Title TEXT NOT NULL,
                BranchesJson TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS Notes (
                Id TEXT PRIMARY KEY,
                Title TEXT NOT NULL,
                Body TEXT NOT NULL,
                UpdatedAt TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS Events (
                Id TEXT PRIMARY KEY,
                DateLabel TEXT NOT NULL,
                Title TEXT NOT NULL,
                TimeLabel TEXT NOT NULL,
                ColorHex TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS FocusSessions (
                Id TEXT PRIMARY KEY,
                Date TEXT NOT NULL,
                Minutes INTEGER NOT NULL,
                Mode TEXT NOT NULL
            );
            """;
        cmd.ExecuteNonQuery();
        SeedEventsAndWeekTasksIfNeeded();
    }

    private void SeedEventsAndWeekTasksIfNeeded()
    {
        using var conn = Open();

        using (var checkEv = conn.CreateCommand())
        {
            checkEv.CommandText = "SELECT COUNT(*) FROM Events";
            if (Convert.ToInt32(checkEv.ExecuteScalar()) == 0)
            {
                SaveEvent(new CalendarEvent { DateLabel = "Dec 21", Title = "Project Milestone", TimeLabel = "11:59 PM", ColorHex = "#A58BFF" });
                SaveEvent(new CalendarEvent { DateLabel = "Dec 24", Title = "Christmas Eve", TimeLabel = "All day", ColorHex = "#69B9FF" });
                SaveEvent(new CalendarEvent { DateLabel = "Dec 25", Title = "Christmas Day", TimeLabel = "All day", ColorHex = "#FF7185" });
            }
        }

        // Ensure multi-day week tasks exist so Week day cards feel alive on first launch
        using (var checkTasks = conn.CreateCommand())
        {
            checkTasks.CommandText = "SELECT COUNT(DISTINCT Date) FROM PlanTasks";
            if (Convert.ToInt32(checkTasks.ExecuteScalar()) <= 1)
            {
                var today = DateTime.Today;
                var templates = new (int Offset, (string Title, bool Done)[] Items)[]
                {
                    (-6, new[] { ("Hydrate 2L", true), ("Deep work block", true), ("Workout (gym)", false), ("Read 20 pages", true) }),
                    (-5, new[] { ("Clean desk", true), ("Coding practice", true), ("Evening walk", true), ("Plan next day", true) }),
                    (-4, new[] { ("Review notes", true), ("Gym session", true), ("Ship UI polish", true), ("Read before bed", false) }),
                    (-3, new[] { ("Study algorithms", true), ("Project sprint", false), ("Walk 6k steps", true), ("Journal entry", true) }),
                    (-2, new[] { ("System design review", true), ("Gym workout", true), ("Build feature", true), ("Cook healthy meal", true) }),
                    (-1, new[] { ("Weekly review", true), ("UI refinements", true), ("Read 20 pages", true), ("Rest & recharge", false) })
                };

                foreach (var (offset, items) in templates)
                {
                    var d = today.AddDays(offset).ToString("yyyy-MM-dd");
                    foreach (var (title, done) in items)
                    {
                        SaveTask(new PlanTask { Date = d, TimeSlot = "Anytime", Title = title, IsDone = done });
                    }
                }
            }
        }
    }

    private void SeedDefaultsIfEmpty()
    {
        using var conn = Open();

        // Seed today's tasks if empty
        using (var check = conn.CreateCommand())
        {
            check.CommandText = "SELECT COUNT(*) FROM Habits";
            if (Convert.ToInt32(check.ExecuteScalar()) == 0)
            {
                var today = DateTime.Today;
                var defaults = new[]
                {
                    "Move for 30 minutes",
                    "Read before bed",
                    "Phone down by 10",
                    "Plan tomorrow"
                };
                foreach (var h in defaults)
                {
                    var item = new HabitItem
                    {
                        Name = h,
                        CompletedDates = new HashSet<string>
                        {
                            today.AddDays(-2).ToString("yyyy-MM-dd"),
                            today.AddDays(-1).ToString("yyyy-MM-dd")
                        }
                    };
                    SaveHabit(item);
                }

                // Seed 7 days of sample sleep logs
                double[] sampleSleep = { 7.5, 6.5, 8.0, 7.0, 6.0, 7.5, 7.0 };
                for (int i = 6; i >= 1; i--)
                {
                    var d = today.AddDays(-i).ToString("yyyy-MM-dd");
                    SaveDailyLog(new DailyLog
                    {
                        Date = d,
                        WaterCups = 5 + (i % 3),
                        SleepHours = sampleSleep[6 - i],
                        MoveMinutes = 20 + (i % 3) * 10,
                        ReadingPages = 10 + (i % 3) * 5,
                        OneLine = i == 1 ? "Good day. Got the hard thing done before lunch." :
                                  i == 3 ? "Slept badly, still moved. That counts." : ""
                    });
                }

                // Seed today's plan tasks
                var todayStr = today.ToString("yyyy-MM-dd");
                SaveTask(new PlanTask { Date = todayStr, TimeSlot = "7:30am", Title = "Morning pages" });
                SaveTask(new PlanTask { Date = todayStr, TimeSlot = "10:00am", Title = "Deep work block" });
                SaveTask(new PlanTask { Date = todayStr, TimeSlot = "6:00pm", Title = "Evening walk" });

                // Seed streaks
                SaveStreak(new StreakItem
                {
                    Name = "No scrolling in bed",
                    StartDate = today.AddDays(-6).ToString("yyyy-MM-dd"),
                    BestDays = 9,
                    GoalDays = 7
                });
                SaveStreak(new StreakItem
                {
                    Name = "No sugar on weekdays",
                    StartDate = today.AddDays(-13).ToString("yyyy-MM-dd"),
                    BestDays = 14,
                    GoalDays = 14
                });

                // Seed 5 2027 Vision Goals
                SaveVisionGoal(new VisionGoal
                {
                    SlotIndex = 1,
                    Title = "GYM / WORKOUTS",
                    Branches = new List<MindNode>
                    {
                        new() { Label = "Chest" },
                        new() { Label = "Back" },
                        new() { Label = "Bis & Tris" },
                        new()
                        {
                            Label = "Legs",
                            Children = new List<MindNode>
                            {
                                new() { Label = "Quads" },
                                new() { Label = "Hamstrings" },
                                new() { Label = "Calves" }
                            }
                        },
                        new() { Label = "Shoulders" },
                        new() { Label = "Abs" }
                    }
                });
                SaveVisionGoal(new VisionGoal { SlotIndex = 2, Title = "BUSINESS" });
                SaveVisionGoal(new VisionGoal { SlotIndex = 3, Title = "TRAVEL GOALS" });
                SaveVisionGoal(new VisionGoal { SlotIndex = 4, Title = "SKILLS & PROJECTS" });
                SaveVisionGoal(new VisionGoal { SlotIndex = 5, Title = "FINANCE & INVESTING" });

                SaveNote(new NoteItem
                {
                    Title = "2027 North Star",
                    Body = "Build systems that make daily consistency effortless. Focus on health, deep work, and shipping projects."
                });
            }
        }
    }

    public DailyLog GetDailyLog(string date)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT * FROM DailyLogs WHERE Date = $d";
        cmd.Parameters.AddWithValue("$d", date);
        using var r = cmd.ExecuteReader();
        if (r.Read())
        {
            return new DailyLog
            {
                Date = r.GetString(0),
                WaterCups = r.GetInt32(1),
                SleepHours = r.GetDouble(2),
                MoveMinutes = r.GetInt32(3),
                ReadingBook = r.GetString(4),
                ReadingPages = r.GetInt32(5),
                Mood = r.GetInt32(6),
                Energy = r.GetInt32(7),
                OneLine = r.GetString(8)
            };
        }

        var fresh = new DailyLog { Date = date };
        SaveDailyLog(fresh);
        return fresh;
    }

    public void SaveDailyLog(DailyLog log)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO DailyLogs (Date, WaterCups, SleepHours, MoveMinutes, ReadingBook, ReadingPages, Mood, Energy, OneLine)
            VALUES ($d, $w, $s, $m, $rb, $rp, $mo, $en, $ol)
            ON CONFLICT(Date) DO UPDATE SET
                WaterCups=$w, SleepHours=$s, MoveMinutes=$m, ReadingBook=$rb,
                ReadingPages=$rp, Mood=$mo, Energy=$en, OneLine=$ol
            """;
        cmd.Parameters.AddWithValue("$d", log.Date);
        cmd.Parameters.AddWithValue("$w", log.WaterCups);
        cmd.Parameters.AddWithValue("$s", log.SleepHours);
        cmd.Parameters.AddWithValue("$m", log.MoveMinutes);
        cmd.Parameters.AddWithValue("$rb", log.ReadingBook);
        cmd.Parameters.AddWithValue("$rp", log.ReadingPages);
        cmd.Parameters.AddWithValue("$mo", log.Mood);
        cmd.Parameters.AddWithValue("$en", log.Energy);
        cmd.Parameters.AddWithValue("$ol", log.OneLine);
        cmd.ExecuteNonQuery();
    }

    public List<DailyLog> GetRecentLogs(int days = 7)
    {
        var list = new List<DailyLog>();
        for (int i = days - 1; i >= 0; i--)
        {
            list.Add(GetDailyLog(DateTime.Today.AddDays(-i).ToString("yyyy-MM-dd")));
        }
        return list;
    }

    public List<(string Date, string Line)> GetPastOneLines(int limit = 10)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Date, OneLine FROM DailyLogs WHERE length(trim(OneLine)) > 0 ORDER BY Date DESC LIMIT $lim";
        cmd.Parameters.AddWithValue("$lim", limit);
        using var r = cmd.ExecuteReader();
        var list = new List<(string, string)>();
        while (r.Read()) list.Add((r.GetString(0), r.GetString(1)));
        return list;
    }

    public List<PlanTask> GetTasksForDate(string date)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Id, Date, TimeSlot, Title, IsDone FROM PlanTasks WHERE Date = $d";
        cmd.Parameters.AddWithValue("$d", date);
        using var r = cmd.ExecuteReader();
        var list = new List<PlanTask>();
        while (r.Read())
        {
            list.Add(new PlanTask
            {
                Id = r.GetString(0),
                Date = r.GetString(1),
                TimeSlot = r.GetString(2),
                Title = r.GetString(3),
                IsDone = r.GetInt32(4) == 1
            });
        }
        return list;
    }

    public void SaveTask(PlanTask t)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO PlanTasks (Id, Date, TimeSlot, Title, IsDone) VALUES ($id, $d, $ts, $ti, $dn)
            ON CONFLICT(Id) DO UPDATE SET TimeSlot=$ts, Title=$ti, IsDone=$dn
            """;
        cmd.Parameters.AddWithValue("$id", t.Id);
        cmd.Parameters.AddWithValue("$d", t.Date);
        cmd.Parameters.AddWithValue("$ts", t.TimeSlot);
        cmd.Parameters.AddWithValue("$ti", t.Title);
        cmd.Parameters.AddWithValue("$dn", t.IsDone ? 1 : 0);
        cmd.ExecuteNonQuery();
    }

    public void DeleteTask(string id)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM PlanTasks WHERE Id = $id";
        cmd.Parameters.AddWithValue("$id", id);
        cmd.ExecuteNonQuery();
    }

    public List<HabitItem> GetHabits()
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Id, Name, CompletedDatesJson FROM Habits";
        using var r = cmd.ExecuteReader();
        var list = new List<HabitItem>();
        while (r.Read())
        {
            var dates = JsonSerializer.Deserialize<HashSet<string>>(r.GetString(2)) ?? new();
            list.Add(new HabitItem { Id = r.GetString(0), Name = r.GetString(1), CompletedDates = dates });
        }
        return list;
    }

    public void SaveHabit(HabitItem h)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO Habits (Id, Name, CompletedDatesJson) VALUES ($id, $n, $j)
            ON CONFLICT(Id) DO UPDATE SET Name=$n, CompletedDatesJson=$j
            """;
        cmd.Parameters.AddWithValue("$id", h.Id);
        cmd.Parameters.AddWithValue("$n", h.Name);
        cmd.Parameters.AddWithValue("$j", JsonSerializer.Serialize(h.CompletedDates));
        cmd.ExecuteNonQuery();
    }

    public List<StreakItem> GetStreaks()
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Id, Name, StartDate, BestDays, GoalDays FROM Streaks";
        using var r = cmd.ExecuteReader();
        var list = new List<StreakItem>();
        while (r.Read())
        {
            list.Add(new StreakItem
            {
                Id = r.GetString(0),
                Name = r.GetString(1),
                StartDate = r.GetString(2),
                BestDays = r.GetInt32(3),
                GoalDays = r.GetInt32(4)
            });
        }
        return list;
    }

    public void SaveStreak(StreakItem s)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO Streaks (Id, Name, StartDate, BestDays, GoalDays) VALUES ($id, $n, $sd, $b, $g)
            ON CONFLICT(Id) DO UPDATE SET Name=$n, StartDate=$sd, BestDays=$b, GoalDays=$g
            """;
        cmd.Parameters.AddWithValue("$id", s.Id);
        cmd.Parameters.AddWithValue("$n", s.Name);
        cmd.Parameters.AddWithValue("$sd", s.StartDate);
        cmd.Parameters.AddWithValue("$b", s.BestDays);
        cmd.Parameters.AddWithValue("$g", s.GoalDays);
        cmd.ExecuteNonQuery();
    }

    public List<VisionGoal> GetVisionGoals()
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT SlotIndex, Title, BranchesJson FROM VisionGoals ORDER BY SlotIndex";
        using var r = cmd.ExecuteReader();
        var list = new List<VisionGoal>();
        while (r.Read())
        {
            var branches = JsonSerializer.Deserialize<List<MindNode>>(r.GetString(2)) ?? new();
            list.Add(new VisionGoal { SlotIndex = r.GetInt32(0), Title = r.GetString(1), Branches = branches });
        }
        return list;
    }

    public void SaveVisionGoal(VisionGoal g)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO VisionGoals (SlotIndex, Title, BranchesJson) VALUES ($idx, $t, $j)
            ON CONFLICT(SlotIndex) DO UPDATE SET Title=$t, BranchesJson=$j
            """;
        cmd.Parameters.AddWithValue("$idx", g.SlotIndex);
        cmd.Parameters.AddWithValue("$t", g.Title);
        cmd.Parameters.AddWithValue("$j", JsonSerializer.Serialize(g.Branches));
        cmd.ExecuteNonQuery();
    }

    public List<NoteItem> GetNotes()
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Id, Title, Body, UpdatedAt FROM Notes";
        using var r = cmd.ExecuteReader();
        var list = new List<NoteItem>();
        while (r.Read())
        {
            list.Add(new NoteItem
            {
                Id = r.GetString(0),
                Title = r.GetString(1),
                Body = r.GetString(2),
                UpdatedAt = r.GetString(3)
            });
        }
        return list;
    }

    public void SaveNote(NoteItem n)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO Notes (Id, Title, Body, UpdatedAt) VALUES ($id, $t, $b, $u)
            ON CONFLICT(Id) DO UPDATE SET Title=$t, Body=$b, UpdatedAt=$u
            """;
        cmd.Parameters.AddWithValue("$id", n.Id);
        cmd.Parameters.AddWithValue("$t", n.Title);
        cmd.Parameters.AddWithValue("$b", n.Body);
        cmd.Parameters.AddWithValue("$u", n.UpdatedAt);
        cmd.ExecuteNonQuery();
    }

    public void DeleteNote(string id)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM Notes WHERE Id = $id";
        cmd.Parameters.AddWithValue("$id", id);
        cmd.ExecuteNonQuery();
    }

    public List<CalendarEvent> GetEvents()
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Id, DateLabel, Title, TimeLabel, ColorHex FROM Events";
        using var r = cmd.ExecuteReader();
        var list = new List<CalendarEvent>();
        while (r.Read())
        {
            list.Add(new CalendarEvent
            {
                Id = r.GetString(0),
                DateLabel = r.GetString(1),
                Title = r.GetString(2),
                TimeLabel = r.GetString(3),
                ColorHex = r.GetString(4)
            });
        }
        return list;
    }

    public void SaveEvent(CalendarEvent ev)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO Events (Id, DateLabel, Title, TimeLabel, ColorHex) VALUES ($id, $d, $t, $tm, $c)
            ON CONFLICT(Id) DO UPDATE SET DateLabel=$d, Title=$t, TimeLabel=$tm, ColorHex=$c
            """;
        cmd.Parameters.AddWithValue("$id", ev.Id);
        cmd.Parameters.AddWithValue("$d", ev.DateLabel);
        cmd.Parameters.AddWithValue("$t", ev.Title);
        cmd.Parameters.AddWithValue("$tm", ev.TimeLabel);
        cmd.Parameters.AddWithValue("$c", ev.ColorHex);
        cmd.ExecuteNonQuery();
    }

    public void DeleteEvent(string id)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM Events WHERE Id = $id";
        cmd.Parameters.AddWithValue("$id", id);
        cmd.ExecuteNonQuery();
    }

    public void LogFocusSession(int minutes, string mode)
    {
        if (minutes <= 0) return;
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "INSERT INTO FocusSessions (Id, Date, Minutes, Mode) VALUES ($id, $d, $m, $mo)";
        cmd.Parameters.AddWithValue("$id", Guid.NewGuid().ToString("N"));
        cmd.Parameters.AddWithValue("$d", DateTime.Today.ToString("yyyy-MM-dd"));
        cmd.Parameters.AddWithValue("$m", minutes);
        cmd.Parameters.AddWithValue("$mo", mode);
        cmd.ExecuteNonQuery();
    }

    public int GetWeeklyFocusMinutes()
    {
        var cutoff = DateTime.Today.AddDays(-6).ToString("yyyy-MM-dd");
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COALESCE(SUM(Minutes), 0) FROM FocusSessions WHERE Date >= $c";
        cmd.Parameters.AddWithValue("$c", cutoff);
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    public List<PlanTask> GetAllTasks()
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Id, Date, TimeSlot, Title, IsDone FROM PlanTasks ORDER BY Date DESC";
        using var r = cmd.ExecuteReader();
        var list = new List<PlanTask>();
        while (r.Read())
        {
            list.Add(new PlanTask
            {
                Id = r.GetString(0),
                Date = r.GetString(1),
                TimeSlot = r.GetString(2),
                Title = r.GetString(3),
                IsDone = r.GetInt32(4) == 1
            });
        }
        return list;
    }
}
