namespace Notch2027.Models;

public class GymExercise
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = string.Empty;
    public int Sets { get; set; } = 3;
    public int Reps { get; set; } = 10;
    public double WeightKg { get; set; } = 40;
    public string PrimaryMuscle { get; set; } = "Chest";
    public bool IsCompleted { get; set; }
}

public class WorkoutSplit
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = string.Empty;
    public int EstimatedMinutes { get; set; } = 50;
    public bool IsRestDay { get; set; }
    public List<GymExercise> Exercises { get; set; } = new();
}

public class WorkoutLogEntry
{
    public string Date { get; set; } = DateTime.Today.ToString("yyyy-MM-dd");
    public string SplitName { get; set; } = string.Empty;
    public int DurationMinutes { get; set; }
    public double TotalVolumeKg { get; set; }
    public double TopEstimated1Rm { get; set; }
}

public class FoodItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string MealSlot { get; set; } = "Breakfast";
    public string Name { get; set; } = string.Empty;
    public string BaseServingLabel { get; set; } = "1 serving";
    public double ServingMultiplier { get; set; } = 1.0;
    public int BaseKcal { get; set; }
    public double BaseProteinG { get; set; }
    public double BaseCarbsG { get; set; }
    public double BaseFatG { get; set; }
    public bool IsEaten { get; set; }
}

public class SupplementItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = string.Empty;
    public bool IsTaken { get; set; }
}

public class NutritionProfile
{
    public double CurrentWeightKg { get; set; } = 78.5;
    public double TargetWeightKg { get; set; } = 76.0;
    public double HeightCm { get; set; } = 176;
    public int Age { get; set; } = 22;
    public bool IsMale { get; set; } = true;
    public double ActivityMultiplier { get; set; } = 1.45;
    public int DailyCalorieTarget { get; set; } = 2400;
    public int DailyProteinTargetG { get; set; } = 160;
    public int DailyCarbsTargetG { get; set; } = 260;
    public int DailyFatTargetG { get; set; } = 75;
    public double HydrationTargetLiters { get; set; } = 3.5;
}

public class DietDayLog
{
    public string Date { get; set; } = DateTime.Today.ToString("yyyy-MM-dd");
    public int TotalKcal { get; set; }
    public double ProteinG { get; set; }
}

public class FitnessDataStore
{
    public string ActiveSplitId { get; set; } = string.Empty;
    public string GymSessionNotes { get; set; } = "Focus on slow eccentric tempo on press";
    public List<WorkoutSplit> Splits { get; set; } = new();
    public List<WorkoutLogEntry> WorkoutHistory { get; set; } = new();

    public NutritionProfile Profile { get; set; } = new();
    public List<FoodItem> TodayFoods { get; set; } = new();
    public List<SupplementItem> Supplements { get; set; } = new();
    public int DietWaterGlasses { get; set; } = 5; // Each glass = 0.5L (up to 7/8 glasses)
    public string DietNotes { get; set; } = "Drink 500ml water before dinner.\nKeep sodium intake under 2,200mg.";
    public List<DietDayLog> DietHistory { get; set; } = new();
}
