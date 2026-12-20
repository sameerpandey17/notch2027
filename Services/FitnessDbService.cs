using System.IO;
using System.Text.Json;
using Notch2027.Models;

namespace Notch2027.Services;

public class FitnessDbService
{
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };
    private readonly string _path;

    public FitnessDataStore Store { get; private set; }

    public FitnessDbService()
    {
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Notch2027");
        Directory.CreateDirectory(dir);
        _path = Path.Combine(dir, "fitness.json");
        Store = Load();
    }

    private FitnessDataStore Load()
    {
        try
        {
            if (File.Exists(_path))
            {
                var loaded = JsonSerializer.Deserialize<FitnessDataStore>(File.ReadAllText(_path), JsonOpts);
                if (loaded != null && loaded.Splits.Count > 0)
                    return loaded;
            }
        }
        catch { }

        var seeded = CreateSeedStore();
        Store = seeded;
        Save();
        return seeded;
    }

    public void Save()
    {
        try
        {
            File.WriteAllText(_path, JsonSerializer.Serialize(Store, JsonOpts));
        }
        catch { }
    }

    public void ExportToJson(string targetFilePath)
    {
        File.WriteAllText(targetFilePath, JsonSerializer.Serialize(Store, JsonOpts));
    }

    public bool ImportFromJson(string sourceFilePath)
    {
        try
        {
            var imported = JsonSerializer.Deserialize<FitnessDataStore>(File.ReadAllText(sourceFilePath), JsonOpts);
            if (imported == null || imported.Splits.Count == 0) return false;
            Store = imported;
            Save();
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static FitnessDataStore CreateSeedStore()
    {
        var chestSplit = new WorkoutSplit
        {
            Name = "Chest + Tricep",
            EstimatedMinutes = 55,
            Exercises = new List<GymExercise>
            {
                new() { Name = "Chest Press Machine", Sets = 3, Reps = 8, WeightKg = 85, PrimaryMuscle = "Chest (Primary)", IsCompleted = true },
                new() { Name = "Cable Tricep Pushdown", Sets = 3, Reps = 12, WeightKg = 30, PrimaryMuscle = "Triceps (Secondary)", IsCompleted = true },
                new() { Name = "Pec Deck Fly", Sets = 3, Reps = 10, WeightKg = 65, PrimaryMuscle = "Chest (Primary)", IsCompleted = false },
                new() { Name = "Overhead Cable Extension", Sets = 3, Reps = 12, WeightKg = 25, PrimaryMuscle = "Triceps (Secondary)", IsCompleted = false }
            }
        };

        var backSplit = new WorkoutSplit
        {
            Name = "Back + Bicep",
            EstimatedMinutes = 50,
            Exercises = new List<GymExercise>
            {
                new() { Name = "Lat Pulldown Machine", Sets = 4, Reps = 10, WeightKg = 60, PrimaryMuscle = "Lats (Primary)" },
                new() { Name = "Seated Cable Row", Sets = 3, Reps = 10, WeightKg = 55, PrimaryMuscle = "Mid Back (Primary)" },
                new() { Name = "Preacher Curl Machine", Sets = 3, Reps = 12, WeightKg = 27.5, PrimaryMuscle = "Biceps (Secondary)" },
                new() { Name = "Face Pulls (Cable)", Sets = 3, Reps = 15, WeightKg = 20, PrimaryMuscle = "Rear Delts" }
            }
        };

        var legsSplit = new WorkoutSplit
        {
            Name = "Legs + Shoulders",
            EstimatedMinutes = 60,
            Exercises = new List<GymExercise>
            {
                new() { Name = "Leg Press Machine", Sets = 4, Reps = 10, WeightKg = 140, PrimaryMuscle = "Quads (Primary)" },
                new() { Name = "Seated Leg Curl", Sets = 3, Reps = 12, WeightKg = 45, PrimaryMuscle = "Hamstrings" },
                new() { Name = "Shoulder Press Machine", Sets = 3, Reps = 10, WeightKg = 45, PrimaryMuscle = "Shoulders (Primary)" },
                new() { Name = "Standing Calf Raise", Sets = 4, Reps = 15, WeightKg = 60, PrimaryMuscle = "Calves" }
            }
        };

        var restSplit = new WorkoutSplit
        {
            Name = "Rest Day",
            EstimatedMinutes = 20,
            IsRestDay = true,
            Exercises = new List<GymExercise>
            {
                new() { Name = "Incline Treadmill Walk (15m)", Sets = 1, Reps = 15, WeightKg = 0, PrimaryMuscle = "Recovery" },
                new() { Name = "Full Body Mobility Stretch", Sets = 1, Reps = 10, WeightKg = 0, PrimaryMuscle = "Recovery" }
            }
        };

        var today = DateTime.Today;
        var workoutHist = new List<WorkoutLogEntry>
        {
            new() { Date = today.AddDays(-6).ToString("yyyy-MM-dd"), SplitName = "Chest + Tricep", DurationMinutes = 52, TotalVolumeKg = 5400, TopEstimated1Rm = 94 },
            new() { Date = today.AddDays(-5).ToString("yyyy-MM-dd"), SplitName = "Back + Bicep", DurationMinutes = 48, TotalVolumeKg = 5100, TopEstimated1Rm = 95 },
            new() { Date = today.AddDays(-4).ToString("yyyy-MM-dd"), SplitName = "Legs + Shoulders", DurationMinutes = 64, TotalVolumeKg = 8900, TopEstimated1Rm = 98 },
            new() { Date = today.AddDays(-3).ToString("yyyy-MM-dd"), SplitName = "Chest + Tricep", DurationMinutes = 50, TotalVolumeKg = 5680, TopEstimated1Rm = 100 },
            new() { Date = today.AddDays(-2).ToString("yyyy-MM-dd"), SplitName = "Back + Bicep", DurationMinutes = 45, TotalVolumeKg = 5250, TopEstimated1Rm = 101 },
            new() { Date = today.AddDays(-1).ToString("yyyy-MM-dd"), SplitName = "Legs + Shoulders", DurationMinutes = 55, TotalVolumeKg = 9200, TopEstimated1Rm = 102 }
        };

        var foods = new List<FoodItem>
        {
            new() { MealSlot = "Breakfast", Name = "Oats + Whey Protein", BaseServingLabel = "1 bowl", BaseKcal = 380, BaseProteinG = 36, BaseCarbsG = 42, BaseFatG = 6, IsEaten = true },
            new() { MealSlot = "Breakfast", Name = "Whole Eggs (2 large)", BaseServingLabel = "2 eggs", BaseKcal = 140, BaseProteinG = 12, BaseCarbsG = 1, BaseFatG = 10, IsEaten = true },
            new() { MealSlot = "Lunch", Name = "Paneer Bhurji + 2 Roti", BaseServingLabel = "1 plate", BaseKcal = 580, BaseProteinG = 36, BaseCarbsG = 64, BaseFatG = 24, IsEaten = true },
            new() { MealSlot = "Lunch", Name = "Mixed Salad", BaseServingLabel = "1 bowl", BaseKcal = 40, BaseProteinG = 1, BaseCarbsG = 8, BaseFatG = 0, IsEaten = true },
            new() { MealSlot = "Pre-Workout", Name = "Banana + Black Coffee", BaseServingLabel = "1 medium", BaseKcal = 110, BaseProteinG = 1, BaseCarbsG = 27, BaseFatG = 0, IsEaten = true },
            new() { MealSlot = "Pre-Workout", Name = "Whey Isolate", BaseServingLabel = "1 scoop", BaseKcal = 110, BaseProteinG = 25, BaseCarbsG = 1, BaseFatG = 0, IsEaten = true },
            new() { MealSlot = "Dinner / Post-Workout", Name = "Grilled Chicken Breast + Rice", BaseServingLabel = "200g + 150g", BaseKcal = 510, BaseProteinG = 48, BaseCarbsG = 44, BaseFatG = 4, IsEaten = false },
            new() { MealSlot = "Dinner / Post-Workout", Name = "Steamed Broccoli", BaseServingLabel = "100g", BaseKcal = 50, BaseProteinG = 3, BaseCarbsG = 8, BaseFatG = 0, IsEaten = false },
            new() { MealSlot = "Snacks", Name = "Greek Yogurt + Berries", BaseServingLabel = "1 cup", BaseKcal = 160, BaseProteinG = 16, BaseCarbsG = 18, BaseFatG = 2, IsEaten = false }
        };

        var supps = new List<SupplementItem>
        {
            new() { Name = "Creatine Monohydrate (5g)", IsTaken = true },
            new() { Name = "Multivitamin (1 tab)", IsTaken = true },
            new() { Name = "Omega-3 Fish Oil (2g)", IsTaken = true },
            new() { Name = "Whey Protein Post-Workout", IsTaken = false }
        };

        var dietHist = new List<DietDayLog>
        {
            new() { Date = today.AddDays(-6).ToString("yyyy-MM-dd"), TotalKcal = 2320, ProteinG = 158 },
            new() { Date = today.AddDays(-5).ToString("yyyy-MM-dd"), TotalKcal = 2410, ProteinG = 164 },
            new() { Date = today.AddDays(-4).ToString("yyyy-MM-dd"), TotalKcal = 2190, ProteinG = 152 },
            new() { Date = today.AddDays(-3).ToString("yyyy-MM-dd"), TotalKcal = 2480, ProteinG = 166 },
            new() { Date = today.AddDays(-2).ToString("yyyy-MM-dd"), TotalKcal = 2290, ProteinG = 160 },
            new() { Date = today.AddDays(-1).ToString("yyyy-MM-dd"), TotalKcal = 2360, ProteinG = 159 }
        };

        return new FitnessDataStore
        {
            ActiveSplitId = chestSplit.Id,
            Splits = new List<WorkoutSplit> { chestSplit, backSplit, legsSplit, restSplit },
            WorkoutHistory = workoutHist,
            TodayFoods = foods,
            Supplements = supps,
            DietHistory = dietHist
        };
    }
}
