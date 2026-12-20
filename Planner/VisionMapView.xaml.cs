using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Notch2027.Models;
using Notch2027.Services;

namespace Notch2027.Planner;

public partial class VisionMapView : System.Windows.Controls.UserControl
{
    private const string NorthStarNoteId = "vision-2027-north-star";

    private static readonly System.Windows.Media.Color[] PillarColors =
    {
        System.Windows.Media.Color.FromRgb(255, 113, 133), // 1: Coral Rose
        System.Windows.Media.Color.FromRgb(165, 139, 255), // 2: Electric Violet
        System.Windows.Media.Color.FromRgb(56, 189, 248),  // 3: Sky Cyan
        System.Windows.Media.Color.FromRgb(84, 221, 160),  // 4: Mint Emerald
        System.Windows.Media.Color.FromRgb(255, 198, 109)  // 5: Warm Gold
    };

    private enum MapSubMode { Constellation, GymWorkspace, DietWorkspace, PillarMindMap }

    private readonly PlannerDbService _db;
    private readonly FitnessDbService _fitness = new();
    private readonly DispatcherTimer _toastTimer;
    private List<VisionGoal> _goals = new();
    private VisionGoal? _selectedGoal;
    private MapSubMode _subMode = MapSubMode.Constellation;
    private GymWorkoutView? _gymView;
    private DietNutritionView? _dietView;

    private bool _isPanning;
    private System.Windows.Point _panStart;
    private double _panOriginX, _panOriginY;
    private Action<string>? _promptAction;

    public VisionMapView(PlannerDbService db)
    {
        InitializeComponent();
        _db = db;

        _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.2) };
        _toastTimer.Tick += (_, _) => { _toastTimer.Stop(); ToastBanner.Visibility = Visibility.Collapsed; };

        Loaded += (_, _) => Reload();
    }

    private static System.Windows.Media.Color GetPillarColor(int slotIndex) =>
        PillarColors[(Math.Max(1, slotIndex) - 1) % PillarColors.Length];

    public void Reload()
    {
        _goals = _db.GetVisionGoals();
        if (_selectedGoal != null)
            _selectedGoal = _goals.FirstOrDefault(g => g.SlotIndex == _selectedGoal.SlotIndex);

        LoadNorthStar();
        RenderBreadcrumbs();
        RenderInspector();
        RenderActiveWorkspace();
    }

    private void RenderActiveWorkspace()
    {
        if (_subMode == MapSubMode.GymWorkspace)
        {
            _dietView = null;
            if (_gymView == null)
            {
                _gymView = new GymWorkoutView(_fitness, () =>
                {
                    _selectedGoal = _goals.FirstOrDefault(g => g.SlotIndex == 1);
                    _subMode = MapSubMode.PillarMindMap;
                    ResetView();
                    Reload();
                });
            }
            MapCanvasHost.Visibility = Visibility.Collapsed;
            DedicatedModuleHost.Content = _gymView;
            DedicatedModuleHost.Visibility = Visibility.Visible;
            _gymView.RefreshAll();
            MacMotion.AnimateViewAppear(_gymView);
        }
        else if (_subMode == MapSubMode.DietWorkspace)
        {
            _gymView = null;
            if (_dietView == null)
            {
                _dietView = new DietNutritionView(_fitness);
                _dietView.NotifyRequested += ShowToast;
            }
            MapCanvasHost.Visibility = Visibility.Collapsed;
            DedicatedModuleHost.Content = _dietView;
            DedicatedModuleHost.Visibility = Visibility.Visible;
            _dietView.RenderAll();
            MacMotion.AnimateViewAppear(_dietView);
        }
        else
        {
            _gymView = null;
            _dietView = null;
            DedicatedModuleHost.Content = null;
            DedicatedModuleHost.Visibility = Visibility.Collapsed;
            MapCanvasHost.Visibility = Visibility.Visible;
            RenderCanvas();
        }
    }

    private void OpenPillar(VisionGoal goal)
    {
        _selectedGoal = goal;
        _subMode = goal.SlotIndex == 1 ? MapSubMode.GymWorkspace : MapSubMode.PillarMindMap;
        ResetView();
        Reload();
    }

    private void LoadNorthStar()
    {
        var n = _db.GetNotes().FirstOrDefault(x => x.Id == NorthStarNoteId);
        NorthStarBox.Text = n?.Body ?? "Build unshakeable habits, ship work I'm proud of, and stay healthy every day.";
    }

    private void NorthStarBox_LostFocus(object sender, RoutedEventArgs e)
    {
        _db.SaveNote(new NoteItem
        {
            Id = NorthStarNoteId,
            Title = "2027 North Star",
            Body = NorthStarBox.Text.Trim(),
            UpdatedAt = DateTime.Now.ToString("MMM d, HH:mm")
        });
    }

    private void ShowToast(string message)
    {
        ToastText.Text = message;
        ToastBanner.Visibility = Visibility.Visible;
        MacMotion.AnimateViewAppear(ToastBanner);
        _toastTimer.Stop();
        _toastTimer.Start();
    }

    private void RenderBreadcrumbs()
    {
        BreadcrumbPanel.Children.Clear();
        var coralCol = System.Windows.Media.Color.FromRgb(255, 107, 139);

        var homeBtn = new System.Windows.Controls.Button
        {
            Style = (Style)FindResource("PillButtonStyle"),
            Content = "✦ 2027 Constellation",
            FontSize = 12,
            Padding = new Thickness(14, 6, 14, 6),
            Margin = new Thickness(0, 0, 6, 0),
            Background = _subMode == MapSubMode.Constellation
                ? (System.Windows.Media.Brush)FindResource("NavActiveBackgroundBrush")
                : new SolidColorBrush(System.Windows.Media.Color.FromArgb(42, 18, 28, 48)),
            Foreground = _subMode == MapSubMode.Constellation
                ? System.Windows.Media.Brushes.White
                : (System.Windows.Media.Brush)FindResource("TextSecondaryBrush")
        };
        homeBtn.Click += (_, _) => { _selectedGoal = null; _subMode = MapSubMode.Constellation; ResetView(); Reload(); };
        BreadcrumbPanel.Children.Add(homeBtn);

        foreach (var g in _goals)
        {
            var goal = g;
            bool isGym = goal.SlotIndex == 1;
            bool active = isGym
                ? (_subMode == MapSubMode.GymWorkspace || (_subMode == MapSubMode.PillarMindMap && _selectedGoal?.SlotIndex == 1))
                : (_subMode == MapSubMode.PillarMindMap && _selectedGoal?.SlotIndex == goal.SlotIndex);
            var pCol = isGym ? coralCol : GetPillarColor(goal.SlotIndex);

            var row = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
            row.Children.Add(new Ellipse { Width = 7, Height = 7, Fill = new SolidColorBrush(pCol), Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center });
            row.Children.Add(new TextBlock { Text = $"{goal.SlotIndex}  {goal.Title}", FontSize = 11.5, FontWeight = active ? FontWeights.SemiBold : FontWeights.Medium, VerticalAlignment = VerticalAlignment.Center });

            var btn = new System.Windows.Controls.Button
            {
                Style = (Style)FindResource("PillButtonStyle"),
                Content = row,
                Padding = new Thickness(12, 6, 12, 6),
                Margin = new Thickness(0, 0, 6, 0),
                Background = active
                    ? new SolidColorBrush(isGym ? System.Windows.Media.Color.FromArgb(205, pCol.R, pCol.G, pCol.B) : System.Windows.Media.Color.FromArgb(85, pCol.R, pCol.G, pCol.B))
                    : new SolidColorBrush(System.Windows.Media.Color.FromArgb(38, 18, 28, 48)),
                Foreground = active ? System.Windows.Media.Brushes.White : (System.Windows.Media.Brush)FindResource("TextSecondaryBrush")
            };
            btn.Click += (_, _) => OpenPillar(goal);
            BreadcrumbPanel.Children.Add(btn);

            // Place dedicated DIET / NUTRITION pill right beside 1 GYM / WORKOUTS
            if (isGym)
            {
                bool dietActive = _subMode == MapSubMode.DietWorkspace;
                var dietRow = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
                dietRow.Children.Add(new Path
                {
                    Data = (Geometry)FindResource("IconUtensils"),
                    Stroke = dietActive ? System.Windows.Media.Brushes.White : new SolidColorBrush(coralCol),
                    StrokeThickness = 1.9,
                    Width = 11,
                    Height = 11,
                    Stretch = Stretch.Uniform,
                    Margin = new Thickness(0, 0, 6, 0),
                    VerticalAlignment = VerticalAlignment.Center
                });
                dietRow.Children.Add(new TextBlock
                {
                    Text = "DIET / NUTRITION",
                    FontSize = 11.5,
                    FontWeight = dietActive ? FontWeights.SemiBold : FontWeights.Medium,
                    VerticalAlignment = VerticalAlignment.Center
                });

                var dietBtn = new System.Windows.Controls.Button
                {
                    Style = (Style)FindResource("PillButtonStyle"),
                    Content = dietRow,
                    Padding = new Thickness(12, 6, 12, 6),
                    Margin = new Thickness(0, 0, 6, 0),
                    Background = dietActive
                        ? new SolidColorBrush(System.Windows.Media.Color.FromArgb(205, coralCol.R, coralCol.G, coralCol.B))
                        : new SolidColorBrush(System.Windows.Media.Color.FromArgb(38, 18, 28, 48)),
                    Foreground = dietActive ? System.Windows.Media.Brushes.White : (System.Windows.Media.Brush)FindResource("TextSecondaryBrush")
                };
                dietBtn.Click += (_, _) => { _selectedGoal = goal; _subMode = MapSubMode.DietWorkspace; Reload(); };
                BreadcrumbPanel.Children.Add(dietBtn);
            }
        }
    }

    private void RenderInspector()
    {
        int totalNodes = _goals.Sum(g => g.TotalNodeCount);
        int doneNodes = _goals.Sum(g => g.CompletedNodeCount);
        double totalRatio = totalNodes > 0 ? (double)doneNodes / totalNodes : 0;

        InspectorTotalPct.Text = $"{(int)Math.Round(totalRatio * 100)}%";
        InspectorSubtitle.Text = $"{doneNodes} / {totalNodes} milestones";
        const double totalCirc = 30.4; // 64px, 6px stroke
        InspectorTotalRing.StrokeDashArray = new DoubleCollection { totalRatio * totalCirc, totalCirc };

        var targetGoal = _selectedGoal ?? _goals.FirstOrDefault();
        QuickAddTargetLabel.Text = targetGoal != null
            ? $"ADD MILESTONE → {targetGoal.Title}"
            : "ADD MILESTONE";

        PillarsProgressStack.Children.Clear();
        var primary = (System.Windows.Media.Brush)FindResource("TextPrimaryBrush");
        var secondary = (System.Windows.Media.Brush)FindResource("TextSecondaryBrush");

        foreach (var g in _goals)
        {
            var goal = g;
            var pCol = GetPillarColor(goal.SlotIndex);
            var pBrush = new SolidColorBrush(pCol);
            bool isSelected = _selectedGoal?.SlotIndex == goal.SlotIndex;

            var card = new Border
            {
                Background = new SolidColorBrush(isSelected
                    ? System.Windows.Media.Color.FromArgb(62, pCol.R, pCol.G, pCol.B)
                    : System.Windows.Media.Color.FromArgb(26, 255, 255, 255)),
                BorderBrush = isSelected ? pBrush : new SolidColorBrush(System.Windows.Media.Color.FromArgb(26, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(12, 10, 12, 10),
                Margin = new Thickness(0, 0, 0, 8),
                Cursor = System.Windows.Input.Cursors.Hand
            };

            var sp = new StackPanel();
            var top = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            var left = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
            left.Children.Add(new Ellipse { Width = 8, Height = 8, Fill = pBrush, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center });
            left.Children.Add(new TextBlock { Text = goal.Title, Foreground = primary, FontSize = 12, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
            top.Children.Add(left);
            top.Children.Add(new TextBlock
            {
                Text = goal.TotalNodeCount > 0 ? $"{goal.CompletedNodeCount}/{goal.TotalNodeCount}" : "Empty",
                Foreground = secondary, FontSize = 11, FontWeight = FontWeights.SemiBold, HorizontalAlignment = System.Windows.HorizontalAlignment.Right
            });

            var barBg = new Border { Height = 5, CornerRadius = new CornerRadius(2.5), Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(35, 255, 255, 255)) };
            barBg.Child = new Border
            {
                HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
                Width = Math.Max(goal.TotalNodeCount > 0 ? 8 : 0, 240 * goal.ProgressRatio),
                CornerRadius = new CornerRadius(2.5),
                Background = pBrush
            };

            sp.Children.Add(top);
            sp.Children.Add(barBg);
            card.Child = sp;

            card.MouseLeftButtonUp += (_, _) => OpenPillar(goal);
            PillarsProgressStack.Children.Add(card);
        }
    }

    private void RenderCanvas()
    {
        MapCanvas.Children.Clear();
        if (_selectedGoal == null)
        {
            HintText.Text = "Click any pillar orb to open its interactive mind map · Right-click an orb to rename · Drag to pan";
            RenderRadialConstellation();
        }
        else
        {
            HintText.Text = "Click circle to complete · Click text to rename · → sends milestone to Today's Plan · + adds sub-branch";
            RenderMindMap(_selectedGoal);
        }
    }

    private void RenderRadialConstellation()
    {
        double cx = 530, cy = 340;
        double radius = 232;

        // Concentric orbital rings
        foreach (double r in new[] { 138.0, 232.0, 326.0 })
        {
            var orbit = new Ellipse
            {
                Width = r * 2, Height = r * 2,
                Stroke = new SolidColorBrush(System.Windows.Media.Color.FromArgb(32, 255, 255, 255)),
                StrokeThickness = 1,
                StrokeDashArray = r == 326 ? new DoubleCollection { 3, 6 } : null,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(orbit, cx - r);
            Canvas.SetTop(orbit, cy - r);
            MapCanvas.Children.Add(orbit);
        }

        // Curved luminous constellation beams from center to each pillar
        for (int i = 0; i < _goals.Count; i++)
        {
            var g = _goals[i];
            var col = GetPillarColor(g.SlotIndex);
            double angle = (-90 + i * (360.0 / Math.Max(1, _goals.Count))) * Math.PI / 180.0;
            double gx = cx + radius * Math.Cos(angle);
            double gy = cy + radius * Math.Sin(angle);

            var line = new Line
            {
                X1 = cx, Y1 = cy, X2 = gx, Y2 = gy,
                Stroke = new SolidColorBrush(System.Windows.Media.Color.FromArgb(125, col.R, col.G, col.B)),
                StrokeThickness = 1.8,
                StrokeDashArray = new DoubleCollection { 5, 4 }
            };
            MapCanvas.Children.Add(line);
        }

        // Center Glowing 2027 Vision Sun with overall progress ring
        int totalNodes = _goals.Sum(g => g.TotalNodeCount);
        int doneNodes = _goals.Sum(g => g.CompletedNodeCount);
        double totalRatio = totalNodes > 0 ? (double)doneNodes / totalNodes : 0;

        var halo = new Ellipse
        {
            Width = 240, Height = 240,
            Fill = new RadialGradientBrush(
                System.Windows.Media.Color.FromArgb(115, 165, 139, 255),
                System.Windows.Media.Color.FromArgb(0, 165, 139, 255)),
            IsHitTestVisible = false
        };
        Canvas.SetLeft(halo, cx - 120);
        Canvas.SetTop(halo, cy - 120);
        MapCanvas.Children.Add(halo);

        var sunHost = new Grid { Width = 176, Height = 176 };
        sunHost.Children.Add(new Border
        {
            CornerRadius = new CornerRadius(88),
            Background = new LinearGradientBrush(
                System.Windows.Media.Color.FromRgb(176, 152, 255),
                System.Windows.Media.Color.FromRgb(118, 136, 255), 45),
            BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(140, 255, 255, 255)),
            BorderThickness = new Thickness(1.5)
        });
        const double sunCirc = 84.0;
        sunHost.Children.Add(new Ellipse
        {
            Margin = new Thickness(6),
            Stroke = new SolidColorBrush(System.Windows.Media.Color.FromArgb(50, 10, 14, 28)),
            StrokeThickness = 6
        });
        sunHost.Children.Add(new Ellipse
        {
            Margin = new Thickness(6),
            Stroke = System.Windows.Media.Brushes.White,
            StrokeThickness = 6,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeDashArray = new DoubleCollection { Math.Max(0.05, totalRatio) * sunCirc, sunCirc },
            RenderTransformOrigin = new System.Windows.Point(0.5, 0.5),
            RenderTransform = new RotateTransform(-90)
        });
        sunHost.Children.Add(new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
            Children =
            {
                new TextBlock { Text = $"{(int)Math.Round(totalRatio * 100)}%", FontSize = 30, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(12, 16, 28)), HorizontalAlignment = System.Windows.HorizontalAlignment.Center },
                new TextBlock { Text = "2027 VISION", FontSize = 12, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(18, 24, 42)), HorizontalAlignment = System.Windows.HorizontalAlignment.Center },
                new TextBlock { Text = $"{doneNodes} / {totalNodes} done", FontSize = 10.5, FontWeight = FontWeights.Medium, Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(28, 36, 62)), HorizontalAlignment = System.Windows.HorizontalAlignment.Center, Margin = new Thickness(0, 2, 0, 0) }
            }
        });
        Canvas.SetLeft(sunHost, cx - 88);
        Canvas.SetTop(sunHost, cy - 88);
        MapCanvas.Children.Add(sunHost);

        // 5 Luminous Frosted Goal Orbs with Individual Colored Progress Rings
        for (int i = 0; i < _goals.Count; i++)
        {
            var goal = _goals[i];
            var pCol = GetPillarColor(goal.SlotIndex);
            var pBrush = new SolidColorBrush(pCol);
            double angle = (-90 + i * (360.0 / Math.Max(1, _goals.Count))) * Math.PI / 180.0;
            double gx = cx + radius * Math.Cos(angle);
            double gy = cy + radius * Math.Sin(angle);

            var orbHost = new Grid
            {
                Width = 160,
                Height = 160,
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = "Click to open mind map · Right-click to rename pillar"
            };

            // Colored glow aura behind orb
            var orbGlow = new Ellipse
            {
                Width = 188, Height = 188,
                Fill = new RadialGradientBrush(
                    System.Windows.Media.Color.FromArgb(72, pCol.R, pCol.G, pCol.B),
                    System.Windows.Media.Color.FromArgb(0, pCol.R, pCol.G, pCol.B)),
                IsHitTestVisible = false
            };
            Canvas.SetLeft(orbGlow, gx - 94);
            Canvas.SetTop(orbGlow, gy - 94);
            MapCanvas.Children.Add(orbGlow);

            // Frosted dark glass sphere
            orbHost.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(80),
                Background = new LinearGradientBrush(
                    System.Windows.Media.Color.FromArgb(232, 22, 34, 58),
                    System.Windows.Media.Color.FromArgb(242, 13, 20, 38), 90),
                BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(110, pCol.R, pCol.G, pCol.B)),
                BorderThickness = new Thickness(1.5)
            });

            // Colored progress ring around the rim
            const double orbCirc = 96.0;
            orbHost.Children.Add(new Ellipse
            {
                Margin = new Thickness(4),
                Stroke = new SolidColorBrush(System.Windows.Media.Color.FromArgb(35, 255, 255, 255)),
                StrokeThickness = 4.5
            });
            if (goal.ProgressRatio > 0)
            {
                orbHost.Children.Add(new Ellipse
                {
                    Margin = new Thickness(4),
                    Stroke = pBrush,
                    StrokeThickness = 4.5,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round,
                    StrokeDashArray = new DoubleCollection { goal.ProgressRatio * orbCirc, orbCirc },
                    RenderTransformOrigin = new System.Windows.Point(0.5, 0.5),
                    RenderTransform = new RotateTransform(-90)
                });
            }

            var stack = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                Margin = new Thickness(14)
            };
            stack.Children.Add(new Border
            {
                Width = 24, Height = 24, CornerRadius = new CornerRadius(12),
                Background = pBrush, Margin = new Thickness(0, 0, 0, 7),
                Child = new TextBlock
                {
                    Text = goal.SlotIndex.ToString(),
                    FontSize = 11.5, FontWeight = FontWeights.Bold,
                    Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(12, 16, 28)),
                    HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            });
            stack.Children.Add(new TextBlock
            {
                Text = goal.Title,
                Foreground = System.Windows.Media.Brushes.White,
                FontSize = 12.5, FontWeight = FontWeights.Bold,
                TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap
            });
            stack.Children.Add(new TextBlock
            {
                Text = goal.TotalNodeCount > 0
                    ? $"{goal.CompletedNodeCount}/{goal.TotalNodeCount} done · {(int)Math.Round(goal.ProgressRatio * 100)}%"
                    : "Open to map →",
                Foreground = goal.TotalNodeCount > 0 ? pBrush : (System.Windows.Media.Brush)FindResource("TextSecondaryBrush"),
                FontSize = 10.5, FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                Margin = new Thickness(0, 5, 0, 0)
            });

            orbHost.Children.Add(stack);

            orbHost.MouseLeftButtonUp += (_, e) => { e.Handled = true; OpenPillar(goal); };
            orbHost.MouseRightButtonUp += (_, e) =>
            {
                e.Handled = true;
                ShowPrompt($"Rename Pillar #{goal.SlotIndex}:", goal.Title, newTitle =>
                {
                    goal.Title = newTitle.ToUpperInvariant();
                    _db.SaveVisionGoal(goal);
                    Reload();
                });
            };

            Canvas.SetLeft(orbHost, gx - 80);
            Canvas.SetTop(orbHost, gy - 80);
            MacMotion.AttachHoverScale(orbHost, 1.07);
            MapCanvas.Children.Add(orbHost);

            // Orbiting satellites for branches
            int satCount = Math.Min(goal.TotalNodeCount, 12);
            for (int s = 0; s < satCount; s++)
            {
                double sa = (s * (360.0 / Math.Max(1, satCount))) * Math.PI / 180.0;
                var dot = new Ellipse { Width = 6.5, Height = 6.5, Fill = pBrush, IsHitTestVisible = false };
                Canvas.SetLeft(dot, gx + 89 * Math.Cos(sa) - 3.25);
                Canvas.SetTop(dot, gy + 89 * Math.Sin(sa) - 3.25);
                MapCanvas.Children.Add(dot);
            }
        }
    }

    private void RenderMindMap(VisionGoal goal)
    {
        double cx = 530, cy = 340;
        var pCol = GetPillarColor(goal.SlotIndex);
        var pBrush = new SolidColorBrush(pCol);

        var rightBranches = new List<MindNode>();
        var leftBranches = new List<MindNode>();
        for (int i = 0; i < goal.Branches.Count; i++)
        {
            if (i % 2 == 0) rightBranches.Add(goal.Branches[i]);
            else leftBranches.Add(goal.Branches[i]);
        }

        DrawBranchSide(goal, rightBranches, cx, cy, +1, pCol);
        DrawBranchSide(goal, leftBranches, cx, cy, -1, pCol);

        // Glowing Center Pillar Node + Add Branch button
        var halo = new Ellipse
        {
            Width = 220, Height = 120,
            Fill = new RadialGradientBrush(
                System.Windows.Media.Color.FromArgb(95, pCol.R, pCol.G, pCol.B),
                System.Windows.Media.Color.FromArgb(0, pCol.R, pCol.G, pCol.B)),
            IsHitTestVisible = false
        };
        Canvas.SetLeft(halo, cx - 110);
        Canvas.SetTop(halo, cy - 60);
        MapCanvas.Children.Add(halo);

        var centerBox = new StackPanel { HorizontalAlignment = System.Windows.HorizontalAlignment.Center };
        var pill = new Border
        {
            Background = pBrush,
            CornerRadius = new CornerRadius(24),
            Padding = new Thickness(24, 13, 24, 13),
            Child = new StackPanel
            {
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                Children =
                {
                    new TextBlock { Text = goal.Title, Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(12, 16, 28)), FontSize = 15, FontWeight = FontWeights.Bold, HorizontalAlignment = System.Windows.HorizontalAlignment.Center },
                    new TextBlock { Text = $"{goal.CompletedNodeCount}/{goal.TotalNodeCount} milestones · {(int)Math.Round(goal.ProgressRatio * 100)}%", Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(22, 28, 46)), FontSize = 10.5, FontWeight = FontWeights.SemiBold, HorizontalAlignment = System.Windows.HorizontalAlignment.Center, Margin = new Thickness(0, 2, 0, 0) }
                }
            }
        };
        var addBtn = new System.Windows.Controls.Button
        {
            Content = "+ Add Branch",
            Style = (Style)FindResource("PillButtonStyle"),
            Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(65, 18, 28, 48)),
            BorderBrush = pBrush,
            BorderThickness = new Thickness(1),
            Foreground = System.Windows.Media.Brushes.White,
            FontSize = 11.5,
            Padding = new Thickness(12, 5, 12, 5),
            Margin = new Thickness(0, 8, 0, 0),
            HorizontalAlignment = System.Windows.HorizontalAlignment.Center
        };
        addBtn.Click += (_, _) =>
        {
            ShowPrompt($"Add branch to {goal.Title}:", "", label =>
            {
                goal.Branches.Add(new MindNode { Label = label });
                _db.SaveVisionGoal(goal);
                Reload();
            });
        };

        centerBox.Children.Add(pill);
        centerBox.Children.Add(addBtn);

        Canvas.SetLeft(centerBox, cx - 102);
        Canvas.SetTop(centerBox, cy - 36);
        MapCanvas.Children.Add(centerBox);
    }

    private void DrawBranchSide(VisionGoal goal, List<MindNode> branches, double cx, double cy, int direction, System.Windows.Media.Color pCol)
    {
        if (branches.Count == 0) return;

        double spacing = 94;
        double startY = cy - ((branches.Count - 1) * spacing) / 2.0;
        double branchX = cx + direction * 225;

        for (int i = 0; i < branches.Count; i++)
        {
            var node = branches[i];
            double ny = startY + i * spacing;

            DrawCurve(cx + direction * 85, cy, branchX - direction * 68, ny, pCol, node.IsDone);
            DrawNodePill(goal, goal.Branches, node, branchX, ny, pCol, allowChildren: true);

            if (node.Children.Count > 0)
            {
                double subSpacing = 44;
                double subStartY = ny - ((node.Children.Count - 1) * subSpacing) / 2.0;
                double subX = branchX + direction * 195;

                for (int c = 0; c < node.Children.Count; c++)
                {
                    var child = node.Children[c];
                    double subY = subStartY + c * subSpacing;
                    DrawCurve(branchX + direction * 68, ny, subX - direction * 58, subY, pCol, child.IsDone);
                    DrawNodePill(goal, node.Children, child, subX, subY, pCol, allowChildren: false);
                }
            }
        }
    }

    private void DrawCurve(double x1, double y1, double x2, double y2, System.Windows.Media.Color pCol, bool done)
    {
        double midX = (x1 + x2) / 2.0;
        var geom = new PathGeometry();
        var fig = new PathFigure { StartPoint = new System.Windows.Point(x1, y1) };
        fig.Segments.Add(new BezierSegment(
            new System.Windows.Point(midX, y1),
            new System.Windows.Point(midX, y2),
            new System.Windows.Point(x2, y2), true));
        geom.Figures.Add(fig);

        MapCanvas.Children.Add(new Path
        {
            Data = geom,
            Stroke = new SolidColorBrush(System.Windows.Media.Color.FromArgb(done ? (byte)220 : (byte)130, pCol.R, pCol.G, pCol.B)),
            StrokeThickness = done ? 2.4 : 1.7
        });
    }

    private void DrawNodePill(VisionGoal goal, List<MindNode> parentList, MindNode node, double x, double y, System.Windows.Media.Color pCol, bool allowChildren)
    {
        var pBrush = new SolidColorBrush(pCol);
        var border = new Border
        {
            Background = new SolidColorBrush(node.IsDone
                ? System.Windows.Media.Color.FromArgb(190, 22, 46, 52)
                : System.Windows.Media.Color.FromArgb(228, 19, 28, 48)),
            BorderBrush = node.IsDone
                ? (System.Windows.Media.Brush)FindResource("SuccessBrush")
                : new SolidColorBrush(System.Windows.Media.Color.FromArgb(115, pCol.R, pCol.G, pCol.B)),
            BorderThickness = new Thickness(1.2),
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(10, 7, 8, 7)
        };

        var row = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };

        // Checkable completion circle!
        var checkCircle = new Border
        {
            Width = 16, Height = 16, CornerRadius = new CornerRadius(8),
            Background = node.IsDone ? (System.Windows.Media.Brush)FindResource("SuccessBrush") : System.Windows.Media.Brushes.Transparent,
            BorderBrush = node.IsDone ? (System.Windows.Media.Brush)FindResource("SuccessBrush") : pBrush,
            BorderThickness = new Thickness(1.5),
            Margin = new Thickness(0, 0, 8, 0),
            Cursor = System.Windows.Input.Cursors.Hand,
            ToolTip = "Click to mark milestone done"
        };
        checkCircle.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            node.IsDone = !node.IsDone;
            _db.SaveVisionGoal(goal);
            Reload();
        };
        row.Children.Add(checkCircle);

        // Clickable label to rename
        var labelTb = new TextBlock
        {
            Text = node.Label,
            Foreground = node.IsDone ? (System.Windows.Media.Brush)FindResource("TextSecondaryBrush") : System.Windows.Media.Brushes.White,
            TextDecorations = node.IsDone ? TextDecorations.Strikethrough : null,
            FontSize = 12.5,
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
            Cursor = System.Windows.Input.Cursors.Hand,
            ToolTip = "Click to rename"
        };
        labelTb.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            ShowPrompt("Rename milestone:", node.Label, updated =>
            {
                node.Label = updated;
                _db.SaveVisionGoal(goal);
                Reload();
            });
        };
        row.Children.Add(labelTb);

        // Send straight to Today's Plan!
        var sendToday = new System.Windows.Controls.Button
        {
            Content = "→",
            Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(32, 255, 255, 255)),
            Foreground = (System.Windows.Media.Brush)FindResource("GoldBrush"),
            BorderThickness = new Thickness(0),
            Width = 20, Height = 20,
            Margin = new Thickness(8, 0, 2, 0),
            Cursor = System.Windows.Input.Cursors.Hand,
            ToolTip = "Send this milestone to Today's Plan"
        };
        sendToday.Click += (_, _) =>
        {
            _db.SaveTask(new PlanTask
            {
                Date = DateTime.Today.ToString("yyyy-MM-dd"),
                TimeSlot = "2027",
                Title = $"{goal.Title}: {node.Label}",
                IsDone = false
            });
            ShowToast($"Added '{node.Label}' to Today's Plan ✓");
        };
        row.Children.Add(sendToday);

        if (allowChildren)
        {
            var addSub = new System.Windows.Controls.Button
            {
                Content = "+",
                Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(45, pCol.R, pCol.G, pCol.B)),
                Foreground = System.Windows.Media.Brushes.White,
                BorderThickness = new Thickness(0),
                Width = 20, Height = 20,
                Margin = new Thickness(2, 0, 2, 0),
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = "Add sub-milestone"
            };
            addSub.Click += (_, _) =>
            {
                ShowPrompt($"Add sub-branch under '{node.Label}':", "", label =>
                {
                    node.Children.Add(new MindNode { Label = label });
                    _db.SaveVisionGoal(goal);
                    Reload();
                });
            };
            row.Children.Add(addSub);
        }

        var delBtn = new System.Windows.Controls.Button
        {
            Content = "×",
            Background = System.Windows.Media.Brushes.Transparent,
            Foreground = (System.Windows.Media.Brush)FindResource("TextSecondaryBrush"),
            BorderThickness = new Thickness(0),
            Margin = new Thickness(3, 0, 0, 0),
            Cursor = System.Windows.Input.Cursors.Hand,
            ToolTip = "Remove"
        };
        delBtn.Click += (_, _) => { parentList.Remove(node); _db.SaveVisionGoal(goal); Reload(); };
        row.Children.Add(delBtn);

        border.Child = row;
        Canvas.SetLeft(border, x - 78);
        Canvas.SetTop(border, y - 18);
        MapCanvas.Children.Add(border);
    }

    private void QuickMilestoneAdd_Click(object sender, RoutedEventArgs e) => AddQuickMilestone();
    private void QuickMilestoneInput_KeyDown(object sender, System.Windows.Input.KeyEventArgs e) { if (e.Key == Key.Enter) AddQuickMilestone(); }

    private void AddQuickMilestone()
    {
        var text = QuickMilestoneInput.Text.Trim();
        if (string.IsNullOrWhiteSpace(text)) return;

        var target = _selectedGoal ?? _goals.FirstOrDefault();
        if (target == null) return;

        target.Branches.Add(new MindNode { Label = text });
        _db.SaveVisionGoal(target);
        QuickMilestoneInput.Text = string.Empty;
        ShowToast($"Added '{text}' to {target.Title} ✓");
        Reload();
    }

    private void ShowPrompt(string title, string initial, Action<string> onConfirm)
    {
        _promptAction = onConfirm;
        PromptTitle.Text = title;
        PromptInput.Text = initial;
        PromptOverlay.Visibility = Visibility.Visible;
        PromptInput.Focus();
        PromptInput.SelectAll();
    }

    private void PromptConfirm_Click(object sender, RoutedEventArgs e) => ConfirmPrompt();
    private void PromptCancel_Click(object sender, RoutedEventArgs e) => PromptOverlay.Visibility = Visibility.Collapsed;
    private void PromptInput_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter) ConfirmPrompt();
        else if (e.Key == Key.Escape) PromptOverlay.Visibility = Visibility.Collapsed;
    }

    private void ConfirmPrompt()
    {
        var text = PromptInput.Text.Trim();
        PromptOverlay.Visibility = Visibility.Collapsed;
        if (!string.IsNullOrWhiteSpace(text))
            _promptAction?.Invoke(text);
    }

    private void MapHost_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        double delta = e.Delta > 0 ? 0.1 : -0.1;
        ZoomTransform.ScaleX = ZoomTransform.ScaleY = Math.Clamp(ZoomTransform.ScaleX + delta, 0.55, 1.8);
    }

    private void MapHost_MouseDown(object sender, MouseButtonEventArgs e)
    {
        _isPanning = true;
        _panStart = e.GetPosition(this);
        _panOriginX = PanTransform.X;
        _panOriginY = PanTransform.Y;
    }

    private void MapHost_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_isPanning || e.LeftButton != MouseButtonState.Pressed) return;
        var pos = e.GetPosition(this);
        PanTransform.X = _panOriginX + (pos.X - _panStart.X);
        PanTransform.Y = _panOriginY + (pos.Y - _panStart.Y);
    }

    private void MapHost_MouseUp(object sender, MouseButtonEventArgs e) => _isPanning = false;
    private void ZoomIn_Click(object sender, RoutedEventArgs e) => ZoomTransform.ScaleX = ZoomTransform.ScaleY = Math.Min(1.8, ZoomTransform.ScaleX + 0.15);
    private void ZoomOut_Click(object sender, RoutedEventArgs e) => ZoomTransform.ScaleX = ZoomTransform.ScaleY = Math.Max(0.55, ZoomTransform.ScaleX - 0.15);
    private void ZoomReset_Click(object sender, RoutedEventArgs e) => ResetView();

    private void ResetView()
    {
        ZoomTransform.ScaleX = ZoomTransform.ScaleY = 1.0;
        PanTransform.X = PanTransform.Y = 0;
    }
}
