using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Qiyu.Next;

public sealed class IslandCanvas : FrameworkElement
{
    private readonly uint _dock = DockSelection.Value;
    private readonly QiyuScene _collapsed;
    private readonly QiyuScene _expanded;
    private readonly QiyuPanelPlacement _collapsedPlacement;
    private readonly QiyuPanelPlacement _expandedPlacement;
    private double _progress;
    private double _target;
    private DateTime _animationStarted;
    private double _animationStart;
    private System.Windows.Threading.DispatcherTimer? _timer;

    public IslandCanvas()
    {
        _collapsed = SceneBridge.Load(false, _dock);
        _expanded = SceneBridge.Load(true, _dock);
        _collapsedPlacement = PanelBridge.Load(0, 0, QiyuTokens.CanvasWidth, QiyuTokens.CanvasHeight, _dock, 0);
        _expandedPlacement = PanelBridge.Load(0, 0, QiyuTokens.CanvasWidth, QiyuTokens.CanvasHeight, _dock, 1);
        IsHitTestVisible = true;
    }

    public Rect CurrentIslandRect
    {
        get
        {
            var collapsed = ToRect(_collapsedPlacement.Island);
            var expanded = ToRect(_expandedPlacement.Island);
            return new Rect(
                Lerp(collapsed.X, expanded.X, _progress),
                Lerp(collapsed.Y, expanded.Y, _progress),
                Lerp(collapsed.Width, expanded.Width, _progress),
                Lerp(collapsed.Height, expanded.Height, _progress));
        }
    }

    public bool ContainsPoint(Point point) => CurrentIslandRect.Contains(point);

    public void SetExpanded(bool expanded)
    {
        var target = expanded ? 1.0 : 0.0;
        if (Math.Abs(target - _target) < 0.0001)
        {
            return;
        }

        _target = target;
        _animationStart = _progress;
        _animationStarted = DateTime.UtcNow;
        _timer?.Stop();
        _timer = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1.0 / 60.0)
        };
        _timer.Tick += (_, _) =>
        {
            var elapsed = (DateTime.UtcNow - _animationStarted).TotalMilliseconds;
            var duration = Math.Max(QiyuTokens.ExpandMs, QiyuTokens.CollapseMs);
            var t = Math.Min(1, elapsed / duration);
            var eased = 1 - Math.Pow(1 - t, 3);
            _progress = _animationStart + (_target - _animationStart) * eased;
            InvalidateVisual();
            if (t >= 1)
            {
                _timer?.Stop();
                _timer = null;
            }
        };
        _timer.Start();
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);
        if (_progress < 0.999)
        {
            DrawScene(drawingContext, _collapsed, 1 - _progress);
        }
        if (_progress > 0.001)
        {
            DrawScene(drawingContext, _expanded, _progress);
        }
    }

    private static void DrawScene(DrawingContext dc, QiyuScene scene, double alpha)
    {
        foreach (var element in scene.Elements)
        {
            var color = QiyuTokens.Color(element.Role);
            color.A = (byte)Math.Clamp(element.Opacity * alpha * 255, 0, 255);
            var brush = new SolidColorBrush(color);
            switch (element.Kind)
            {
                case "rect":
                {
                    var rect = new Rect(element.X, element.Y, element.Width, element.Height);
                    dc.DrawRoundedRectangle(brush, element.StrokeWidth > 0
                        ? new Pen(brush, element.StrokeWidth)
                        : null, rect, element.Radius, element.Radius);
                    break;
                }
                case "circle":
                    dc.DrawEllipse(brush, null,
                        new Point(element.X + element.Width / 2, element.Y + element.Height / 2),
                        element.Width / 2, element.Height / 2);
                    break;
                case "line":
                    dc.DrawRectangle(brush, null,
                        new Rect(element.X, element.Y, element.Width, Math.Max(element.Height, element.StrokeWidth)));
                    break;
                case "text":
                    DrawText(dc, element, brush);
                    break;
            }
        }
    }

    private static void DrawText(DrawingContext dc, QiyuElement element, Brush brush)
    {
        if (string.IsNullOrEmpty(element.Text))
        {
            return;
        }

        var formatted = new FormattedText(
            element.Text,
            CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight,
            new Typeface("Segoe UI"),
            element.FontSize,
            brush,
            VisualTreeHelper.GetDpi(new DrawingVisual()).PixelsPerDip)
        {
            MaxTextWidth = Math.Max(1, element.Width),
            MaxTextHeight = Math.Max(1, element.Height),
            TextAlignment = element.Align == "center"
                ? TextAlignment.Center
                : element.Align == "right" ? TextAlignment.Right : TextAlignment.Left
        };
        dc.DrawText(formatted, new Point(element.X, element.Y));
    }

    private static Rect ToRect(QiyuRect rect) => new(rect.X, rect.Y, rect.Width, rect.Height);

    private static double Lerp(double a, double b, double t) => a + (b - a) * t;
}
