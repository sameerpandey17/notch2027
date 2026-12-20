using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Notch2027.Models;
using Notch2027.Services;

namespace Notch2027.Planner;

public partial class DietNutritionView : System.Windows.Controls.UserControl
{
    private static readonly System.Windows.Media.Color Coral = System.Windows.Media.Color.FromRgb(255, 107, 139);
    private static readonly System.Windows.Media.Color Cyan = System.Windows.Media.Color.FromRgb(56, 189, 248);
    private static readonly System.Windows.Media.Color Gold = System.Windows.Media.Color.FromRgb(255, 198, 109);
    private static readonly System.Windows.Media.Color Mint = System.Windows.Media.Color.FromRgb(84, 221, 160);

    private static readonly string[] MealSlots =
    {
        "Breakfast",
        "Lunch",
        "Pre-Workout",
        "Dinner / Post-Workout",
        "Snacks"
    };

    private static readonly Dictionary<string, string> SlotTimes = new()
    {
        ["Breakfast"] = "08:30 AM",
        ["Lunch"] = "01:30 PM",
        ["Pre-Workout"] = "05:00 PM",
        ["Dinner / Post-Workout"] = "08:30 PM",
        ["Snacks"] = "Anytime"
    };

    private static readonly double[] ServingSteps = { 0.5, 1.0, 1.5, 2.0 };

    private readonly FitnessDbService _fitness;
    private string _activeSlotFilter = "All";

    public event Action<string>? NotifyRequested;

    public DietNutritionView(FitnessDbService fitness)
    {
        InitializeComponent();
        _fitness = fitness;
        Loaded += (_, _) => RenderAll();
    }

    public void RenderAll()
    {
        RenderSlotFilters();
        RenderMacroSummary();
        RenderWeeklyCalorieCharts();
        RenderMealsList();
        RenderHydrationAndSupplements();
        RenderCalculatorTargets();
        DietNotesBox.Text = _fitness.Store.DietNotes;
    }

    private void RenderSlotFilters()
    {
        SlotFilterPanel.Children.Clear();
        var options = new List<string> { "All" };
        options.AddRange(MealSlots);

        foreach (var opt in options)
        {
            var slot = opt;
            bool active = _activeSlotFilter == slot;
            var btn = new System.Windows.Controls.Button
            {
                Style = (Style)FindResource("PillButtonStyle"),
                Content = slot,
                FontSize = 11.5,
                FontWeight = active ? FontWeights.SemiBold : FontWeights.Medium,
                Padding = new Thickness(12, 5, 12, 5),
                Margin = new Thickness(0, 0, 6, 4),
                Background = active
                    ? new SolidColorBrush(Coral)
                    : new SolidColorBrush(System.Windows.Media.Color.FromArgb(42, 255, 255, 255)),
                Foreground = active
                    ? System.Windows.Media.Brushes.White
                    : (System.Windows.Media.Brush)FindResource("TextSecondaryBrush")
            };
            btn.Click += (_, _) => { _activeSlotFilter = slot; RenderSlotFilters(); RenderMealsList(); };
            SlotFilterPanel.Children.Add(btn);
        }
    }

    private void RenderMacroSummary()
    {
        var profile = _fitness.Store.Profile;
        var foods = _fitness.Store.TodayFoods;
        var totals = FitnessCalculator.DailyTotals(foods, eatenOnly: true);

        int eatenCount = foods.Count(f => f.IsEaten);
        DietSubtitleText.Text = $"Daily macro planner & calorie tracker · {eatenCount} / {foods.Count} foods logged";

        KcalEatenText.Text = totals.Kcal.ToString("N0");
        KcalTargetText.Text = $"/ {profile.DailyCalorieTarget:N0} kcal";
        int rem = profile.DailyCalorieTarget - totals.Kcal;
        KcalRemainingText.Text = rem >= 0 ? $"{rem:N0} kcal remaining" : $"{Math.Abs(rem):N0} kcal over";
        KcalRemainingText.Foreground = rem >= 0 ? new SolidColorBrush(Coral) : new SolidColorBrush(Gold);

        double kcalRatio = profile.DailyCalorieTarget > 0
            ? Math.Clamp((double)totals.Kcal / profile.DailyCalorieTarget, 0, 1)
            : 0;
        const double ringCirc = 38.0; // 118px diameter, 9px stroke
        CalorieRingArc.StrokeDashArray = new DoubleCollection { Math.Max(0.05, kcalRatio) * ringCirc, ringCirc };

        // Macro bars (max track ~172px)
        const double maxBarWidth = 166;
        double pPct = profile.DailyProteinTargetG > 0 ? (totals.ProteinG / profile.DailyProteinTargetG) : 0;
        double cPct = profile.DailyCarbsTargetG > 0 ? (totals.CarbsG / profile.DailyCarbsTargetG) : 0;
        double fPct = profile.DailyFatTargetG > 0 ? (totals.FatG / profile.DailyFatTargetG) : 0;

        ProteinLabelText.Text = $"{totals.ProteinG:0}g / {profile.DailyProteinTargetG}g";
        ProteinBarFill.Width = Math.Clamp(pPct, 0, 1) * maxBarWidth;
        ProteinPctText.Text = $"{(int)Math.Round(pPct * 100)}%";

        CarbsLabelText.Text = $"{totals.CarbsG:0}g / {profile.DailyCarbsTargetG}g";
        CarbsBarFill.Width = Math.Clamp(cPct, 0, 1) * maxBarWidth;
        CarbsPctText.Text = $"{(int)Math.Round(cPct * 100)}%";

        FatLabelText.Text = $"{totals.FatG:0}g / {profile.DailyFatTargetG}g";
        FatBarFill.Width = Math.Clamp(fPct, 0, 1) * maxBarWidth;
        FatPctText.Text = $"{(int)Math.Round(fPct * 100)}%";

        // Sync today's calorie log into DietHistory so Weekly chart updates live!
        string todayKey = DateTime.Today.ToString("yyyy-MM-dd");
        var existing = _fitness.Store.DietHistory.FirstOrDefault(d => d.Date == todayKey);
        if (existing == null)
            _fitness.Store.DietHistory.Add(new DietDayLog { Date = todayKey, TotalKcal = totals.Kcal, ProteinG = totals.ProteinG });
        else
        {
            existing.TotalKcal = totals.Kcal;
            existing.ProteinG = totals.ProteinG;
        }
    }

    private void RenderWeeklyCalorieCharts()
    {
        var profile = _fitness.Store.Profile;
        WeeklyTargetKcalLabel.Text = $"{profile.DailyCalorieTarget:N0} kcal";

        CalorieBarsGrid.Children.Clear();
        var historyByDate = _fitness.Store.DietHistory
            .GroupBy(d => d.Date)
            .ToDictionary(g => g.Key, g => g.Last().TotalKcal);

        double maxKcal = Math.Max(profile.DailyCalorieTarget * 1.1, 2000);
        for (int i = 6; i >= 0; i--)
        {
            var day = DateTime.Today.AddDays(-i);
            historyByDate.TryGetValue(day.ToString("yyyy-MM-dd"), out int kcal);
            double ratio = Math.Clamp(kcal / maxKcal, 0, 1);

            var col = new Grid { Margin = new Thickness(3, 0, 3, 0) };
            col.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            col.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var track = new Border
            {
                Width = 14,
                Height = 68,
                CornerRadius = new CornerRadius(5),
                Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(30, 255, 255, 255)),
                VerticalAlignment = VerticalAlignment.Bottom,
                ToolTip = $"{day:ddd, MMM d}: {kcal:N0} kcal"
            };
            track.Child = new Border
            {
                Height = Math.Max(kcal > 0 ? 10 : 0, ratio * 68),
                VerticalAlignment = VerticalAlignment.Bottom,
                CornerRadius = new CornerRadius(5),
                Background = kcal > profile.DailyCalorieTarget + 180
                    ? new SolidColorBrush(Gold)
                    : new SolidColorBrush(Coral)
            };

            var lbl = new TextBlock
            {
                Text = day.ToString("ddd")[..2],
                FontSize = 9.5,
                Foreground = day == DateTime.Today
                    ? System.Windows.Media.Brushes.White
                    : (System.Windows.Media.Brush)FindResource("TextSecondaryBrush"),
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                Margin = new Thickness(0, 4, 0, 0)
            };

            Grid.SetRow(track, 0);
            Grid.SetRow(lbl, 1);
            col.Children.Add(track);
            col.Children.Add(lbl);
            CalorieBarsGrid.Children.Add(col);
        }

        // 14-day dot adherence heatmap
        CalorieHeatmapGrid.Children.Clear();
        for (int i = 13; i >= 0; i--)
        {
            var day = DateTime.Today.AddDays(-i);
            historyByDate.TryGetValue(day.ToString("yyyy-MM-dd"), out int kcal);
            bool onTarget = kcal > 0 && Math.Abs(kcal - profile.DailyCalorieTarget) <= 350;
            bool logged = kcal > 0;

            var cell = new Border
            {
                Height = 18,
                Margin = new Thickness(2.5),
                CornerRadius = new CornerRadius(5),
                Background = onTarget
                    ? new SolidColorBrush(System.Windows.Media.Color.FromArgb(145, Cyan.R, Cyan.G, Cyan.B))
                    : logged
                        ? new SolidColorBrush(System.Windows.Media.Color.FromArgb(140, Coral.R, Coral.G, Coral.B))
                        : new SolidColorBrush(System.Windows.Media.Color.FromArgb(24, 255, 255, 255)),
                ToolTip = logged ? $"{day:MMM d}: {kcal:N0} kcal" : $"{day:MMM d}: No log"
            };
            if (logged)
            {
                cell.Child = new Ellipse
                {
                    Width = 5, Height = 5,
                    Fill = onTarget ? System.Windows.Media.Brushes.White : new SolidColorBrush(Gold),
                    HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
            }
            CalorieHeatmapGrid.Children.Add(cell);
        }
    }

    private void RenderMealsList()
    {
        MealsContainer.Children.Clear();
        var visibleSlots = _activeSlotFilter == "All"
            ? MealSlots
            : new[] { _activeSlotFilter };

        foreach (var slot in visibleSlots)
        {
            var slotFoods = _fitness.Store.TodayFoods.Where(f => f.MealSlot == slot).ToList();
            if (_activeSlotFilter == "All" && slot == "Snacks" && slotFoods.Count == 0)
                continue;

            int slotKcal = slotFoods.Sum(f => FitnessCalculator.FoodMacros(f).Kcal);
            string timeHint = SlotTimes.TryGetValue(slot, out var t) ? t : "";

            // Slot Group Card
            var slotCard = new Border
            {
                Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(30, 12, 18, 34)),
                BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(24, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(12, 9, 12, 9),
                Margin = new Thickness(0, 0, 0, 8)
            };

            var stack = new StackPanel();

            // Slot Header Row
            var header = new Grid { Margin = new Thickness(0, 0, 0, 7) };
            bool allSlotDone = slotFoods.Count > 0 && slotFoods.All(f => f.IsEaten);
            var headerLeft = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
            var slotCheck = BuildCoralCheckbox(allSlotDone, () =>
            {
                bool target = !allSlotDone;
                foreach (var f in slotFoods) f.IsEaten = target;
                _fitness.Save();
                RenderAll();
            });
            slotCheck.Margin = new Thickness(0, 0, 8, 0);
            headerLeft.Children.Add(slotCheck);
            headerLeft.Children.Add(new TextBlock
            {
                Text = slot,
                Foreground = System.Windows.Media.Brushes.White,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            });
            header.Children.Add(headerLeft);
            header.Children.Add(new TextBlock
            {
                Text = $"{timeHint} · {slotKcal} kcal",
                Foreground = (System.Windows.Media.Brush)FindResource("TextSecondaryBrush"),
                FontSize = 11,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            });
            stack.Children.Add(header);

            if (slotFoods.Count == 0)
            {
                stack.Children.Add(new TextBlock
                {
                    Text = "No foods logged yet — click '+ Add Food' below.",
                    Foreground = (System.Windows.Media.Brush)FindResource("TextSecondaryBrush"),
                    FontSize = 11,
                    Opacity = 0.75,
                    Margin = new Thickness(24, 0, 0, 2)
                });
            }
            else
            {
                foreach (var item in slotFoods)
                {
                    var food = item;
                    var macros = FitnessCalculator.FoodMacros(food);

                    var row = new Grid { Margin = new Thickness(0, 3, 0, 3) };
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                    // Checkbox
                    var chk = BuildCoralCheckbox(food.IsEaten, () =>
                    {
                        food.IsEaten = !food.IsEaten;
                        _fitness.Save();
                        RenderAll();
                    });
                    chk.Margin = new Thickness(0, 0, 8, 0);
                    Grid.SetColumn(chk, 0);
                    row.Children.Add(chk);

                    // Food name
                    var nameTb = new TextBlock
                    {
                        Text = food.Name,
                        Foreground = food.IsEaten ? System.Windows.Media.Brushes.White : (System.Windows.Media.Brush)FindResource("TextSecondaryBrush"),
                        FontSize = 12,
                        FontWeight = FontWeights.Medium,
                        VerticalAlignment = VerticalAlignment.Center,
                        TextTrimming = TextTrimming.CharacterEllipsis
                    };
                    Grid.SetColumn(nameTb, 1);
                    row.Children.Add(nameTb);

                    // Clickable serving multiplier pill (cycles 0.5x -> 1x -> 1.5x -> 2x)
                    string servingText = Math.Abs(food.ServingMultiplier - 1.0) < 0.01
                        ? food.BaseServingLabel
                        : $"{food.ServingMultiplier:0.#}× ({food.BaseServingLabel})";
                    var servingBtn = new System.Windows.Controls.Button
                    {
                        Style = (Style)FindResource("PillButtonStyle"),
                        Content = servingText,
                        Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(30, 255, 255, 255)),
                        Foreground = (System.Windows.Media.Brush)FindResource("TextSecondaryBrush"),
                        FontSize = 10.5,
                        Padding = new Thickness(8, 3, 8, 3),
                        Margin = new Thickness(6, 0, 8, 0),
                        ToolTip = "Click to adjust portion multiplier (0.5×, 1×, 1.5×, 2×)"
                    };
                    servingBtn.Click += (_, _) =>
                    {
                        int idx = Array.FindIndex(ServingSteps, s => Math.Abs(s - food.ServingMultiplier) < 0.05);
                        food.ServingMultiplier = ServingSteps[(idx + 1) % ServingSteps.Length];
                        _fitness.Save();
                        RenderAll();
                    };
                    Grid.SetColumn(servingBtn, 2);
                    row.Children.Add(servingBtn);

                    // Live kcal
                    var kcalTb = new TextBlock
                    {
                        Text = $"{macros.Kcal} kcal",
                        Foreground = System.Windows.Media.Brushes.White,
                        FontSize = 11.5,
                        FontWeight = FontWeights.SemiBold,
                        VerticalAlignment = VerticalAlignment.Center,
                        Width = 58,
                        TextAlignment = TextAlignment.Right,
                        Margin = new Thickness(0, 0, 8, 0)
                    };
                    Grid.SetColumn(kcalTb, 3);
                    row.Children.Add(kcalTb);

                    // P / C / F Badges
                    var badges = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                    badges.Children.Add(BuildMacroPill($"P: {macros.ProteinG:0}g", Coral));
                    badges.Children.Add(BuildMacroPill($"C: {macros.CarbsG:0}g", Cyan));
                    badges.Children.Add(BuildMacroPill($"F: {macros.FatG:0}g", Gold));
                    Grid.SetColumn(badges, 4);
                    row.Children.Add(badges);

                    // Delete
                    var delBtn = new System.Windows.Controls.Button
                    {
                        Content = "×",
                        Background = System.Windows.Media.Brushes.Transparent,
                        BorderThickness = new Thickness(0),
                        Foreground = (System.Windows.Media.Brush)FindResource("TextSecondaryBrush"),
                        FontSize = 13,
                        Margin = new Thickness(5, 0, 0, 0),
                        Cursor = System.Windows.Input.Cursors.Hand,
                        ToolTip = "Remove food"
                    };
                    delBtn.Click += (_, _) =>
                    {
                        _fitness.Store.TodayFoods.Remove(food);
                        _fitness.Save();
                        RenderAll();
                    };
                    Grid.SetColumn(delBtn, 5);
                    row.Children.Add(delBtn);

                    stack.Children.Add(row);
                }
            }

            slotCard.Child = stack;
            MealsContainer.Children.Add(slotCard);
        }
    }

    private Border BuildCoralCheckbox(bool isChecked, Action onToggle)
    {
        var box = new Border
        {
            Width = 17,
            Height = 17,
            CornerRadius = new CornerRadius(5),
            Background = isChecked ? new SolidColorBrush(Coral) : System.Windows.Media.Brushes.Transparent,
            BorderBrush = isChecked ? new SolidColorBrush(Coral) : new SolidColorBrush(System.Windows.Media.Color.FromArgb(90, 255, 255, 255)),
            BorderThickness = new Thickness(1.3),
            Cursor = System.Windows.Input.Cursors.Hand,
            VerticalAlignment = VerticalAlignment.Center
        };
        if (isChecked)
        {
            box.Child = new Path
            {
                Data = (Geometry)FindResource("IconCheck"),
                Stroke = System.Windows.Media.Brushes.White,
                StrokeThickness = 2.2,
                Width = 10,
                Height = 10,
                Stretch = Stretch.Uniform,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
        }
        box.MouseLeftButtonUp += (_, e) => { e.Handled = true; onToggle(); };
        return box;
    }

    private static Border BuildMacroPill(string text, System.Windows.Media.Color color) =>
        new()
        {
            Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(36, color.R, color.G, color.B)),
            BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(75, color.R, color.G, color.B)),
            BorderThickness = new Thickness(0.8),
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(5, 2, 5, 2),
            Margin = new Thickness(0, 0, 4, 0),
            Child = new TextBlock
            {
                Text = text,
                Foreground = new SolidColorBrush(color),
                FontSize = 10,
                FontWeight = FontWeights.SemiBold
            }
        };

    private void RenderHydrationAndSupplements()
    {
        int glasses = Math.Clamp(_fitness.Store.DietWaterGlasses, 0, 7);
        double liters = glasses * 0.5;
        WaterIntakeLabel.Text = $"{liters:0.0}L / {_fitness.Store.Profile.HydrationTargetLiters:0.0}L";

        WaterGlassesGrid.Children.Clear();
        for (int i = 1; i <= 7; i++)
        {
            int idx = i;
            bool filled = idx <= glasses;
            var glassOuter = new Border
            {
                Height = 26,
                Margin = new Thickness(2.5, 0, 2.5, 0),
                CornerRadius = new CornerRadius(3, 3, 6, 6),
                Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(26, 255, 255, 255)),
                BorderBrush = filled
                    ? new SolidColorBrush(Cyan)
                    : new SolidColorBrush(System.Windows.Media.Color.FromArgb(70, 255, 255, 255)),
                BorderThickness = new Thickness(1.2),
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = $"Set water intake to {idx * 0.5:0.0}L"
            };
            if (filled)
            {
                glassOuter.Child = new Border
                {
                    Height = 16,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(1.5),
                    CornerRadius = new CornerRadius(1, 1, 4, 4),
                    Background = new LinearGradientBrush(
                        System.Windows.Media.Color.FromRgb(105, 210, 255),
                        Cyan, 90)
                };
            }
            glassOuter.MouseLeftButtonUp += (_, _) =>
            {
                _fitness.Store.DietWaterGlasses = (_fitness.Store.DietWaterGlasses == idx) ? idx - 1 : idx;
                _fitness.Save();
                RenderHydrationAndSupplements();
            };
            WaterGlassesGrid.Children.Add(glassOuter);
        }

        // Daily Supplements Checklist
        SupplementsStack.Children.Clear();
        foreach (var s in _fitness.Store.Supplements)
        {
            var sup = s;
            var row = new StackPanel
            {
                Orientation = System.Windows.Controls.Orientation.Horizontal,
                Margin = new Thickness(0, 0, 0, 6),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            var chk = BuildCoralCheckbox(sup.IsTaken, () =>
            {
                sup.IsTaken = !sup.IsTaken;
                _fitness.Save();
                RenderHydrationAndSupplements();
            });
            chk.Margin = new Thickness(0, 0, 8, 0);
            row.Children.Add(chk);
            row.Children.Add(new TextBlock
            {
                Text = sup.Name,
                Foreground = sup.IsTaken ? System.Windows.Media.Brushes.White : (System.Windows.Media.Brush)FindResource("TextSecondaryBrush"),
                FontSize = 11.5,
                VerticalAlignment = VerticalAlignment.Center
            });
            row.MouseLeftButtonUp += (_, _) =>
            {
                sup.IsTaken = !sup.IsTaken;
                _fitness.Save();
                RenderHydrationAndSupplements();
            };
            SupplementsStack.Children.Add(row);
        }
    }

    private void RenderCalculatorTargets()
    {
        var p = _fitness.Store.Profile;
        int bmr = FitnessCalculator.CalculateBmr(p);
        int tdee = FitnessCalculator.CalculateTdee(p);
        string deficit = FitnessCalculator.DeficitSurplusLabel(p.DailyCalorieTarget, tdee);
        double pPerKg = FitnessCalculator.ProteinPerKg(p.DailyProteinTargetG, p.CurrentWeightKg);

        BmrText.Text = $"{bmr:N0} kcal";
        TdeeText.Text = $"{tdee:N0} kcal";
        DeficitText.Text = deficit;
        DeficitText.Foreground = (p.DailyCalorieTarget - tdee) <= 0
            ? new SolidColorBrush(Mint)
            : new SolidColorBrush(Cyan);
        ProteinPerKgText.Text = $"{pPerKg:0.0}g per kg";
        TargetWeightText.Text = $"{p.TargetWeightKg:0.0} kg";
        CurrentWeightSubText.Text = $"Current: {p.CurrentWeightKg:0.0} kg";
    }

    private void ToggleGoalsDrawer_Click(object sender, RoutedEventArgs e)
    {
        bool opening = GoalsDrawer.Visibility != Visibility.Visible;
        if (opening)
        {
            var p = _fitness.Store.Profile;
            GoalWeightBox.Text = p.CurrentWeightKg.ToString("0.#");
            GoalTargetWeightBox.Text = p.TargetWeightKg.ToString("0.#");
            GoalKcalBox.Text = p.DailyCalorieTarget.ToString();
            GoalProteinBox.Text = p.DailyProteinTargetG.ToString();
            GoalCarbsBox.Text = p.DailyCarbsTargetG.ToString();
            GoalFatBox.Text = p.DailyFatTargetG.ToString();
        }
        GoalsDrawer.Visibility = opening ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ApplyGoals_Click(object sender, RoutedEventArgs e)
    {
        var p = _fitness.Store.Profile;
        if (double.TryParse(GoalWeightBox.Text, out double w) && w >= 30 && w <= 250) p.CurrentWeightKg = w;
        if (double.TryParse(GoalTargetWeightBox.Text, out double tw) && tw >= 30 && tw <= 250) p.TargetWeightKg = tw;
        if (int.TryParse(GoalKcalBox.Text, out int k) && k >= 1000 && k <= 6000) p.DailyCalorieTarget = k;
        if (int.TryParse(GoalProteinBox.Text, out int pr) && pr >= 40 && pr <= 400) p.DailyProteinTargetG = pr;
        if (int.TryParse(GoalCarbsBox.Text, out int cb) && cb >= 20 && cb <= 700) p.DailyCarbsTargetG = cb;
        if (int.TryParse(GoalFatBox.Text, out int ft) && ft >= 20 && ft <= 250) p.DailyFatTargetG = ft;

        _fitness.Save();
        GoalsDrawer.Visibility = Visibility.Collapsed;
        RenderAll();
        NotifyRequested?.Invoke("Nutrition targets updated");
    }

    private void OpenAddFood_Click(object sender, RoutedEventArgs e)
    {
        AddFoodDrawer.Visibility = AddFoodDrawer.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
        if (AddFoodDrawer.Visibility == Visibility.Visible)
        {
            NewFoodNameBox.Focus();
            NewFoodNameBox.SelectAll();
        }
    }

    private void CancelAddFood_Click(object sender, RoutedEventArgs e) => AddFoodDrawer.Visibility = Visibility.Collapsed;

    private void ConfirmAddFood_Click(object sender, RoutedEventArgs e)
    {
        string name = NewFoodNameBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(name)) return;

        string slot = (NewFoodSlotBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Lunch";
        string serving = string.IsNullOrWhiteSpace(NewFoodServingBox.Text) ? "1 serving" : NewFoodServingBox.Text.Trim();
        int.TryParse(NewFoodKcalBox.Text, out int kcal);
        double.TryParse(NewFoodPBox.Text, out double p);
        double.TryParse(NewFoodCBox.Text, out double c);
        double.TryParse(NewFoodFBox.Text, out double f);

        _fitness.Store.TodayFoods.Add(new FoodItem
        {
            MealSlot = slot,
            Name = name,
            BaseServingLabel = serving,
            BaseKcal = Math.Max(0, kcal),
            BaseProteinG = Math.Max(0, p),
            BaseCarbsG = Math.Max(0, c),
            BaseFatG = Math.Max(0, f),
            IsEaten = true
        });
        _fitness.Save();
        AddFoodDrawer.Visibility = Visibility.Collapsed;
        RenderAll();
        NotifyRequested?.Invoke($"Logged {name} ({kcal} kcal)");
    }

    private void QuickAddProtein_Click(object sender, RoutedEventArgs e)
    {
        _fitness.Store.TodayFoods.Add(new FoodItem
        {
            MealSlot = "Snacks",
            Name = "Quick Protein Boost",
            BaseServingLabel = "1 scoop",
            BaseKcal = 150,
            BaseProteinG = 25,
            BaseCarbsG = 5,
            BaseFatG = 3,
            IsEaten = true
        });
        _fitness.Save();
        RenderAll();
        NotifyRequested?.Invoke("Quick added +150 kcal / +25g protein");
    }

    private void ResetDay_Click(object sender, RoutedEventArgs e)
    {
        foreach (var f in _fitness.Store.TodayFoods) f.IsEaten = false;
        foreach (var s in _fitness.Store.Supplements) s.IsTaken = false;
        _fitness.Store.DietWaterGlasses = 0;
        _fitness.Save();
        RenderAll();
        NotifyRequested?.Invoke("Daily nutrition log reset");
    }

    private void DietNotesBox_LostFocus(object sender, RoutedEventArgs e)
    {
        _fitness.Store.DietNotes = DietNotesBox.Text;
        _fitness.Save();
    }

    private void ExportJson_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Filter = "JSON File|*.json",
            FileName = $"notch2027-fitness-{DateTime.Today:yyyyMMdd}.json"
        };
        if (dlg.ShowDialog() == true)
        {
            _fitness.ExportToJson(dlg.FileName);
            NotifyRequested?.Invoke("Exported routines & food database");
        }
    }

    private void ImportJson_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "JSON File|*.json" };
        if (dlg.ShowDialog() == true && _fitness.ImportFromJson(dlg.FileName))
        {
            RenderAll();
            NotifyRequested?.Invoke("Imported fitness data");
        }
    }
}
