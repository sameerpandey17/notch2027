using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Notch2027.Controls;

public partial class WidgetTile : System.Windows.Controls.UserControl
{
    private const double GridSnap = 12.0;
    private static int _topZ = 10;

    private bool _isDragging;
    private System.Windows.Point _dragStartMouse;
    private double _dragStartLeft;
    private double _dragStartTop;

    public string WidgetKey { get; set; } = string.Empty;
    public event Action<WidgetTile>? LayoutChanged;

    public WidgetTile()
    {
        InitializeComponent();
    }

    public void Configure(string key, string title, string iconResourceKey, UIElement body, string badge = "")
    {
        WidgetKey = key;
        HeaderTitle.Text = title.ToUpperInvariant();
        HeaderBadge.Text = badge;
        if (TryFindResource(iconResourceKey) is Geometry geom)
            HeaderIcon.Data = geom;
        BodyHost.Content = body;
    }

    public void SetBadge(string text) => HeaderBadge.Text = text;

    private void BringToFront() => System.Windows.Controls.Panel.SetZIndex(this, ++_topZ);

    private void OuterBorder_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
    {
        ResizeGrip.Opacity = 0.85;
    }

    private void OuterBorder_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
    {
        ResizeGrip.Opacity = 0.3;
    }

    private void DragHeader_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (Parent is not Canvas canvas) return;
        BringToFront();
        _isDragging = true;
        _dragStartMouse = e.GetPosition(canvas);
        _dragStartLeft = Canvas.GetLeft(this);
        _dragStartTop = Canvas.GetTop(this);
        if (double.IsNaN(_dragStartLeft)) _dragStartLeft = 0;
        if (double.IsNaN(_dragStartTop)) _dragStartTop = 0;
        DragHeader.CaptureMouse();
        e.Handled = true;
    }

    private void DragHeader_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_isDragging || Parent is not Canvas canvas) return;
        var pos = e.GetPosition(canvas);
        double newLeft = Math.Round((_dragStartLeft + (pos.X - _dragStartMouse.X)) / GridSnap) * GridSnap;
        double newTop = Math.Round((_dragStartTop + (pos.Y - _dragStartMouse.Y)) / GridSnap) * GridSnap;

        double maxLeft = Math.Max(0, canvas.ActualWidth - Width);
        double maxTop = Math.Max(0, canvas.ActualHeight - Height);

        Canvas.SetLeft(this, Math.Clamp(newLeft, 0, maxLeft));
        Canvas.SetTop(this, Math.Clamp(newTop, 0, maxTop));
    }

    private void DragHeader_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isDragging) return;
        _isDragging = false;
        DragHeader.ReleaseMouseCapture();
        LayoutChanged?.Invoke(this);
        e.Handled = true;
    }

    private void ResizeGrip_DragDelta(object sender, DragDeltaEventArgs e)
    {
        if (Parent is not Canvas canvas) return;
        BringToFront();

        double left = Canvas.GetLeft(this);
        double top = Canvas.GetTop(this);
        if (double.IsNaN(left)) left = 0;
        if (double.IsNaN(top)) top = 0;

        double maxW = Math.Max(MinWidth, canvas.ActualWidth - left);
        double maxH = Math.Max(MinHeight, canvas.ActualHeight - top);

        Width = Math.Clamp(Width + e.HorizontalChange, MinWidth, maxW);
        Height = Math.Clamp(Height + e.VerticalChange, MinHeight, maxH);
    }

    private void ResizeGrip_DragCompleted(object sender, DragCompletedEventArgs e)
    {
        Width = Math.Max(MinWidth, Math.Round(Width / GridSnap) * GridSnap);
        Height = Math.Max(MinHeight, Math.Round(Height / GridSnap) * GridSnap);
        LayoutChanged?.Invoke(this);
    }
}
