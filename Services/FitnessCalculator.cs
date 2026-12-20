using Notch2027.Models;

namespace Notch2027.Services;

/// <summary>
/// Pure, stateless, unit-testable calculation functions for Gym & Diet modules.
/// Completely decoupled from UI controls and persistence.
/// </summary>
public static class FitnessCalculator
{
    // ==================== GYM FORMULAS ====================

    public static double ExerciseVolume(int sets, int reps, double weightKg) =>
        Math.Max(0, sets) * Math.Max(0, reps) * Math.Max(0, weightKg);

    public static double ExerciseVolume(GymExercise ex) =>
        ExerciseVolume(ex.Sets, ex.Reps, ex.WeightKg);

    public static double TotalSessionVolume(IEnumerable<GymExercise> exercises, bool completedOnly = false)
    {
        var list = exercises.ToList();
        var filtered = completedOnly ? list.Where(e => e.IsCompleted) : list;
        return filtered.Sum(ExerciseVolume);
    }

    /// <summary>Epley 1RM formula: w * (1 + r/30)</summary>
    public static double Estimated1RmEpley(double weightKg, int reps)
    {
        if (weightKg <= 0) return 0;
        if (reps <= 1) return weightKg;
        return weightKg * (1.0 + reps / 30.0);
    }

    /// <summary>Brzycki 1RM formula: w * (36 / (37 - r))</summary>
    public static double Estimated1RmBrzycki(double weightKg, int reps)
    {
        if (weightKg <= 0) return 0;
        if (reps <= 1) return weightKg;
        int clamped = Math.Min(reps, 36);
        return weightKg * (36.0 / (37.0 - clamped));
    }

    public static (string ExerciseName, double Est1Rm) TopEstimated1Rm(IEnumerable<GymExercise> exercises)
    {
        string topName = "Compound Lift";
        double top1Rm = 0;
        foreach (var ex in exercises)
        {
            double est = Estimated1RmEpley(ex.WeightKg, ex.Reps);
            if (est > top1Rm)
            {
                top1Rm = est;
                topName = ex.Name;
            }
        }
        return (topName, Math.Round(top1Rm));
    }

    public static string ProgressiveOverloadTarget(IEnumerable<GymExercise> exercises)
    {
        var first = exercises.FirstOrDefault();
        if (first == null) return "Add exercises to calculate progression";
        if (first.Reps >= 12) return "+2.5 kg next session (rep cap hit)";
        if (first.WeightKg >= 60) return "+2.5 kg / +1 rep next session";
        return "+1.25 kg / +2 reps next session";
    }

    public static List<(string Muscle, double SharePct)> MuscleGroupBreakdown(IEnumerable<GymExercise> exercises)
    {
        var list = exercises.ToList();
        double total = list.Sum(ExerciseVolume);
        if (total <= 0) return new();

        return list
            .GroupBy(e => string.IsNullOrWhiteSpace(e.PrimaryMuscle) ? "Other" : e.PrimaryMuscle)
            .Select(g => (Muscle: g.Key, SharePct: Math.Round((g.Sum(ExerciseVolume) / total) * 100.0)))
            .OrderByDescending(x => x.SharePct)
            .Take(4)
            .ToList();
    }

    // ==================== DIET / NUTRITION FORMULAS ====================

    public static (int Kcal, double ProteinG, double CarbsG, double FatG) FoodMacros(FoodItem food)
    {
        double m = Math.Max(0.25, food.ServingMultiplier);
        return (
            (int)Math.Round(food.BaseKcal * m),
            Math.Round(food.BaseProteinG * m, 1),
            Math.Round(food.BaseCarbsG * m, 1),
            Math.Round(food.BaseFatG * m, 1));
    }

    public static (int Kcal, double ProteinG, double CarbsG, double FatG) DailyTotals(IEnumerable<FoodItem> foods, bool eatenOnly = true)
    {
        var items = eatenOnly ? foods.Where(f => f.IsEaten) : foods;
        int kcal = 0;
        double p = 0, c = 0, f = 0;
        foreach (var item in items)
        {
            var m = FoodMacros(item);
            kcal += m.Kcal;
            p += m.ProteinG;
            c += m.CarbsG;
            f += m.FatG;
        }
        return (kcal, Math.Round(p), Math.Round(c), Math.Round(f));
    }

    /// <summary>Mifflin-St Jeor BMR formula</summary>
    public static int CalculateBmr(NutritionProfile p)
    {
        double raw = (10.0 * p.CurrentWeightKg) + (6.25 * p.HeightCm) - (5.0 * p.Age) + (p.IsMale ? 5.0 : -161.0);
        return Math.Max(1000, (int)Math.Round(raw));
    }

    public static int CalculateTdee(NutritionProfile p) =>
        (int)Math.Round(CalculateBmr(p) * Math.Clamp(p.ActivityMultiplier, 1.2, 2.0));

    public static string DeficitSurplusLabel(int dailyTargetKcal, int tdee)
    {
        int diff = dailyTargetKcal - tdee;
        if (diff <= -150) return $"{diff} kcal (Fat Loss)";
        if (diff >= 150) return $"+{diff} kcal (Lean Bulk)";
        return $"{(diff >= 0 ? "+" : "")}{diff} kcal (Maintenance)";
    }

    public static double ProteinPerKg(int proteinTargetG, double weightKg) =>
        weightKg > 0 ? Math.Round(proteinTargetG / weightKg, 1) : 0;
}
