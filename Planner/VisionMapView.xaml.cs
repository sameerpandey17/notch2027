using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Notch2027.Models;
using Notch2027.Services;

namespace Notch2027.Planner;

public partial class VisionMapView : System.Windows.Controls.UserControl
{
    private readonly PlannerDbService _db;
    private List<VisionGoal> _goals = new();
    private VisionGoal? _selectedGoal;

    // Pan state
    private bool _isPanning;
    private System.Windows.Point _panStart;
    private double _panOriginX, _panOriginY;

    // Prompt callback
    private Action<string>? _promptAction;

    public VisionMapView(PlannerDbService db)
    {
        InitializeComponent();
        _db = db;
        Loaded += (_, _) => Reload();
    }

    public void Reload()
    {
        _goals = _db.GetVisionGoals();
        RenderBreadcrumbs();
        RenderCanvas();
    }

    private void RenderBreadcrumbs()
    {
        BreadcrumbPanel.Children.Clear();

        var homeBtn = new System.Windows.Controls.Button
        {
            Style = (Style)FindResource("PillButtonStyle"),
            Content = "✦ 2027 OVERVIEW",
            Margin = new Thickness(0, 0, 6, 0),
            Background = _selectedGoal == null
                ? (System.Windows.Media.Brush)FindResource("NavActiveBackgroundBrush")
                : new SolidColorBrush(System.Windows.Media.Color.FromArgb(28, 255, 255, 255)),
            Foreground = _selectedGoal == null
                ? (System.Windows.Media.Brush)FindResource("GoldBrush")
                : (System.Windows.Media.Brush)FindResource("TextSecondaryBrush")
        };
        homeBtn.Click += (_, _) => { _selectedGoal = null; ResetView(); Reload(); };
        BreadcrumbPanel.Children.Add(homeBtn);

        foreach (var g in _goals)
        {
            var goal = g;
            bool active = _selectedGoal?.SlotIndex == goal.SlotIndex;
            var btn = new System.Windows.Controls.Button
            {
                Style = (Style)FindResource("PillButtonStyle"),
                Content = $"{goal.SlotIndex}  {goal.Title}",
                Margin = new Thickness(0, 0, 6, 0),
                Background = active
                    ? (System.Windows.Media.Brush)FindResource("NavActiveBackgroundBrush")
                    : new SolidColorBrush(System.Windows.Media.Color.FromArgb(24, 255, 255, 255)),
                Foreground = active
                    ? (System.Windows.Media.Brush)FindResource("TextPrimaryBrush")
                    : (System.Windows.Media.Brush)FindResource("TextSecondaryBrush")
            };
            btn.Click += (_, _) => { _selectedGoal = goal; ResetView(); Reload(); };
            BreadcrumbPanel.Children.Add(btn);
        }
    }

    private void RenderCanvas()
    {
        MapCanvas.Children.Clear();
        if (_selectedGoal == null)
        {
            HintText.Text = "Click any 2027 goal circle to open its mind map · Right-click a goal to rename it.";
            RenderRadialOverview();
        }
        else
        {
            HintText.Text = "Click + on any bubble to add a sub-branch · Click × to remove · Drag to pan, scroll to zoom.";
            RenderMindMap(_selectedGoal);
        }
    }

    private void RenderRadialOverview()
    {
        double cx = 600, cy = 340;
        double radius = 215;

        // Concentric orbital guide rings for Apple spatial depth
        foreach (double r in new[] { 125.0, 215.0, 305.0 })
        {
            var orbit = new Ellipse
            {
                Width = r * 2,
                Height = r * 2,
                Stroke = new SolidColorBrush(System.Windows.Media.Color.FromArgb(26, 255, 255, 255)),
                StrokeThickness = 1,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(orbit, cx - r);
            Canvas.SetTop(orbit, cy - r);
            MapCanvas.Children.Add(orbit);
        }

        // Soft halo behind center node
        var halo = new Ellipse
        {
            Width = 204,
            Height = 204,
            Fill = new RadialGradientBrush(
                System.Windows.Media.Color.FromArgb(85, 131, 148, 255),
                System.Windows.Media.Color.FromArgb(0, 131, 148, 255)),
            IsHitTestVisible = false
        };
        Canvas.SetLeft(halo, cx - 102);
        Canvas.SetTop(halo, cy - 102);
        MapCanvas.Children.Add(halo);

        // Draw dotted connectors first
        for (int i = 0; i < _goals.Count; i++)
        {
            double angle = (-90 + i * (360.0 / Math.Max(1, _goals.Count))) * Math.PI / 180.0;
            double gx = cx + radius * Math.Cos(angle);
            double gy = cy + radius * Math.Sin(angle);

            var line = new Line
            {
                X1 = cx, Y1 = cy, X2 = gx, Y2 = gy,
                Stroke = new SolidColorBrush(System.Windows.Media.Color.FromArgb(90, 131, 148, 255)),
                StrokeThickness = 1.5,
                StrokeDashArray = new DoubleCollection { 4, 4 }
            };
            MapCanvas.Children.Add(line);
        }

        // Center glowing circle
        var centerNode = new Border
        {
            Width = 156,
            Height = 156,
            CornerRadius = new CornerRadius(78),
            Background = (System.Windows.Media.Brush)FindResource("AccentBrush"),
            Child = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                Children =
                {
                    new TextBlock { Text = "2027 FOCUS", FontSize = 15, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(11, 15, 26)), HorizontalAlignment = System.Windows.HorizontalAlignment.Center },
                    new TextBlock { Text = "FIVE IDEAS", FontSize = 10, FontFamily = new System.Windows.Media.FontFamily("Consolas"), Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(25, 32, 54)), HorizontalAlignment = System.Windows.HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) }
                }
            }
        };
        Canvas.SetLeft(centerNode, cx - 78);
        Canvas.SetTop(centerNode, cy - 78);
        MapCanvas.Children.Add(centerNode);

        // 5 surrounding goal circles
        for (int i = 0; i < _goals.Count; i++)
        {
            var goal = _goals[i];
            double angle = (-90 + i * (360.0 / Math.Max(1, _goals.Count))) * Math.PI / 180.0;
            double gx = cx + radius * Math.Cos(angle);
            double gy = cy + radius * Math.Sin(angle);

            int count = goal.TotalNodeCount;
            var circle = new Border
            {
                Width = 132,
                Height = 132,
                CornerRadius = new CornerRadius(66),
                Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(225, 17, 24, 39)),
                BorderBrush = (System.Windows.Media.Brush)FindResource("AccentBrush"),
                BorderThickness = new Thickness(1.5),
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = "Click to open mind map · Right-click to rename"
            };

            var stack = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                Margin = new Thickness(10)
            };
            stack.Children.Add(new Border
            {
                Width = 22, Height = 22, CornerRadius = new CornerRadius(11),
                Background = (System.Windows.Media.Brush)FindResource("AccentBrush"),
                Margin = new Thickness(0, 0, 0, 6),
                Child = new TextBlock
                {
                    Text = goal.SlotIndex.ToString(),
                    FontSize = 11, FontWeight = FontWeights.Bold,
                    Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(11, 15, 26)),
                    HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            });
            stack.Children.Add(new TextBlock
            {
                Text = goal.Title,
                Foreground = (System.Windows.Media.Brush)FindResource("TextPrimaryBrush"),
                FontSize = 11.5, FontWeight = FontWeights.SemiBold,
                TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap
            });
            stack.Children.Add(new TextBlock
            {
                Text = count > 0 ? $"{count} branches" : "Open to start",
                Foreground = (System.Windows.Media.Brush)FindResource(count > 0 ? "GoldBrush" : "TextSecondaryBrush"),
                FontSize = 9.5, FontFamily = new System.Windows.Media.FontFamily("Consolas"),
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                Margin = new Thickness(0, 4, 0, 0)
            });

            circle.Child = stack;
            circle.MouseLeftButtonUp += (_, e) =>
            {
                e.Handled = true;
                _selectedGoal = goal;
                ResetView();
                Reload();
            };
            circle.MouseRightButtonUp += (_, e) =>
            {
                e.Handled = true;
                ShowPrompt($"Rename Goal #{goal.SlotIndex}:", goal.Title, newTitle =>
                {
                    goal.Title = newTitle.ToUpperInvariant();
                    _db.SaveVisionGoal(goal);
                    Reload();
                });
            };

            Canvas.SetLeft(circle, gx - 66);
            Canvas.SetTop(circle, gy - 66);
            MacMotion.AttachHoverScale(circle, 1.07);
            MapCanvas.Children.Add(circle);

            // Orbiting branch dots around goals that have branches (matches the 2027 reel!)
            int dotsToDraw = Math.Min(count, 10);
            for (int d = 0; d < dotsToDraw; d++)
            {
                double da = (d * (360.0 / Math.Max(1, dotsToDraw))) * Math.PI / 180.0;
                var dot = new Ellipse
                {
                    Width = 6,
                    Height = 6,
                    Fill = (System.Windows.Media.Brush)FindResource("GoldBrush"),
                    IsHitTestVisible = false
                };
                Canvas.SetLeft(dot, gx + 75 * Math.Cos(da) - 3);
                Canvas.SetTop(dot, gy + 75 * Math.Sin(da) - 3);
                MapCanvas.Children.Add(dot);
            }
        }
    }

    private void RenderMindMap(VisionGoal goal)
    {
        double cx = 600, cy = 340;

        // Split top-level branches left and right
        var rightBranches = new List<MindNode>();
        var leftBranches = new List<MindNode>();
        for (int i = 0; i < goal.Branches.Count; i++)
        {
            if (i % 2 == 0) rightBranches.Add(goal.Branches[i]);
            else leftBranches.Add(goal.Branches[i]);
        }

        DrawBranchSide(goal, rightBranches, cx, cy, direction: +1);
        DrawBranchSide(goal, leftBranches, cx, cy, direction: -1);

        // Center goal node + Add button
        var centerBox = new StackPanel { HorizontalAlignment = System.Windows.HorizontalAlignment.Center };
        var pill = new Border
        {
            Background = (System.Windows.Media.Brush)FindResource("AccentBrush"),
            CornerRadius = new CornerRadius(24),
            Padding = new Thickness(22, 12, 22, 12),
            Child = new TextBlock
            {
                Text = goal.Title,
                Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(11, 15, 26)),
                FontSize = 14, FontWeight = FontWeights.Bold
            }
        };
        var addBtn = new System.Windows.Controls.Button
        {
            Content = "+ Add Branch",
            Style = (Style)FindResource("PillButtonStyle"),
            Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(40, 255, 255, 255)),
            Foreground = (System.Windows.Media.Brush)FindResource("GoldBrush"),
            Margin = new Thickness(0, 6, 0, 0),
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

        Canvas.SetLeft(centerBox, cx - 90);
        Canvas.SetTop(centerBox, cy - 30);
        MapCanvas.Children.Add(centerBox);
    }

    private void DrawBranchSide(VisionGoal goal, List<MindNode> branches, double cx, double cy, int direction)
    {
        if (branches.Count == 0) return;

        double spacing = 86;
        double startY = cy - ((branches.Count - 1) * spacing) / 2.0;
        double branchX = cx + direction * 230;

        for (int i = 0; i < branches.Count; i++)
        {
            var node = branches[i];
            double ny = startY + i * spacing;

            DrawCurve(cx + direction * 75, cy, branchX - direction * 55, ny);
            DrawNodePill(goal, goal.Branches, node, branchX, ny);

            // Children (level 2)
            if (node.Children.Count > 0)
            {
                double subSpacing = 40;
                double subStartY = ny - ((node.Children.Count - 1) * subSpacing) / 2.0;
                double subX = branchX + direction * 185;

                for (int c = 0; c < node.Children.Count; c++)
                {
                    var child = node.Children[c];
                    double subY = subStartY + c * subSpacing;
                    DrawCurve(branchX + direction * 55, ny, subX - direction * 45, subY);
                    DrawNodePill(goal, node.Children, child, subX, subY, allowChildren: false);
                }
            }
        }
    }

    private void DrawCurve(double x1, double y1, double x2, double y2)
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
            Stroke = new SolidColorBrush(System.Windows.Media.Color.FromArgb(120, 131, 148, 255)),
            StrokeThickness = 1.6
        });
    }

    private void DrawNodePill(VisionGoal goal, List<MindNode> parentList, MindNode node, double x, double y, bool allowChildren = true)
    {
        var border = new Border
        {
            Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(220, 21, 29, 48)),
            BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(80, 143, 160, 255)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(12, 6, 8, 6)
        };

        var row = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
        row.Children.Add(new TextBlock
        {
            Text = node.Label,
            Foreground = (System.Windows.Media.Brush)FindResource("TextPrimaryBrush"),
            FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center
        });

        if (allowChildren)
        {
            var addSub = new System.Windows.Controls.Button
            {
                Content = "+",
                Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(40, 131, 148, 255)),
                Foreground = (System.Windows.Media.Brush)FindResource("GoldBrush"),
                BorderThickness = new Thickness(0),
                Width = 20, Height = 20,
                Margin = new Thickness(8, 0, 2, 0),
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = "Add sub-branch"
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
            Margin = new Thickness(4, 0, 0, 0),
            Cursor = System.Windows.Input.Cursors.Hand,
            ToolTip = "Remove node"
        };
        delBtn.Click += (_, _) =>
        {
            parentList.Remove(node);
            _db.SaveVisionGoal(goal);
            Reload();
        };
        row.Children.Add(delBtn);

        border.Child = row;
        Canvas.SetLeft(border, x - 60);
        Canvas.SetTop(border, y - 16);
        MapCanvas.Children.Add(border);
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

    // Zoom & Pan
    private void MapHost_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        double delta = e.Delta > 0 ? 0.1 : -0.1;
        double next = Math.Clamp(ZoomTransform.ScaleX + delta, 0.55, 1.8);
        ZoomTransform.ScaleX = ZoomTransform.ScaleY = next;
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
