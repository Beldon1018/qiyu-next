using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Qiyu.Next;

public sealed class IslandCanvas : FrameworkElement
{
    private readonly double _scale = QiyuScale.Value;
    private QiyuPalette _palette = ThemeStore.Current.Palette;
    private QiyuOffset _oledOffset = new(0, 0);
    private uint _dock;
    private QiyuScene _collapsed = null!;
    private QiyuScene _expanded = null!;
    private QiyuScene _mascot = null!;
    private QiyuMascotExpression _mascotExpression = MascotSelection.Value;
    private QiyuPanelPlacement _collapsedPlacement = null!;
    private QiyuPanelPlacement _expandedPlacement = null!;
    private double _progress;
    private double _target;
    private DateTime _animationStarted;
    private System.Windows.Threading.DispatcherTimer? _timer;
    private System.Windows.Threading.DispatcherTimer? _mascotTimer;
    private DateTime _mascotEpoch = DateTime.UtcNow;
    private bool _mascotPaused;
    private bool _reduceMotion = MotionPreferences.ReduceMotion;
    private System.Windows.Threading.DispatcherTimer? _hoverTimer;

    public IslandCanvas()
    {
        _dock = DockSelection.Value;
        LoadDock(_dock);
        IsHitTestVisible = true;
    }

    public uint Dock => _dock;

    public Rect CurrentIslandRect
    {
        get
        {
            var collapsed = ToRect(_collapsedPlacement.Island);
            var expanded = ToRect(_expandedPlacement.Island);
            return new Rect(
                Lerp(collapsed.X, expanded.X, _progress) + _oledOffset.X * _scale,
                Lerp(collapsed.Y, expanded.Y, _progress) + _oledOffset.Y * _scale,
                Lerp(collapsed.Width, expanded.Width, _progress),
                Lerp(collapsed.Height, expanded.Height, _progress));
        }
    }

    public bool ContainsPoint(Point point) => CurrentIslandRect.Contains(point);

    internal void SetPalette(QiyuPalette palette)
    {
        _palette = palette;
        InvalidateVisual();
    }

    internal void SetOledOffset(QiyuOffset offset)
    {
        if (Math.Abs(offset.X - _oledOffset.X) < 0.0001 &&
            Math.Abs(offset.Y - _oledOffset.Y) < 0.0001)
        {
            return;
        }
        _oledOffset = offset;
        InvalidateVisual();
    }

    public void SetDock(uint dock)
    {
        if (_dock == dock) return;
        _dock = dock;
        LoadDock(dock);
        InvalidateVisual();
    }

    public void CollapseNow()
    {
        CancelHoverIntent();
        _timer?.Stop();
        _timer = null;
        StopMascotTimer();
        _target = 0;
        _progress = 0;
        InvalidateVisual();
    }

    public void SetExpanded(bool expanded)
    {
        CancelHoverIntent();
        var target = expanded ? 1.0 : 0.0;
        if (Math.Abs(target - _target) < 0.0001)
        {
            return;
        }

        _target = target;
        _timer?.Stop();
        _timer = null;
        if (expanded)
        {
            if (MascotSelection.ExplicitValue is null)
            {
                SetMascotExpression(QiyuMascotExpression.Curious);
            }
        }
        else if (MascotSelection.ExplicitValue is null)
        {
            SetMascotExpression(QiyuMascotExpression.Idle);
        }

        if (_reduceMotion)
        {
            _progress = target;
            if (expanded)
            {
                RefreshMascot(0);
            }
            else
            {
                StopMascotTimer();
            }
            InvalidateVisual();
            return;
        }

        var start = _progress;
        _animationStarted = DateTime.UtcNow;
        var baseDuration = expanded ? QiyuTokens.ExpandMs : QiyuTokens.CollapseMs;
        var duration = MotionBridge.RetargetDuration(baseDuration, start, target);
        var easing = expanded ? QiyuTokens.ExpandEasing : QiyuTokens.CollapseEasing;
        if (expanded)
        {
            StartMascotTimer();
        }
        _timer = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(QiyuTokens.FrameIntervalMs)
        };
        _timer.Tick += (_, _) =>
        {
            var elapsed = (DateTime.UtcNow - _animationStarted).TotalMilliseconds;
            _progress = MotionBridge.Value(start, target, _animationStarted, duration, easing, false);
            InvalidateVisual();
            if (elapsed >= duration)
            {
                _progress = target;
                _timer?.Stop();
                _timer = null;
                if (_target == 0)
                {
                    StopMascotTimer();
                }
            }
        };
        _timer.Start();
    }

    internal void RequestExpanded(bool expanded)
    {
        if (!expanded)
        {
            CancelHoverIntent();
            SetExpanded(false);
            return;
        }
        if (Math.Abs(_target - 1) < 0.0001)
        {
            CancelHoverIntent();
            return;
        }
        if (_progress > 0.001 || _reduceMotion)
        {
            CancelHoverIntent();
            SetExpanded(true);
            return;
        }
        if (_hoverTimer is not null) return;
        _hoverTimer = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(QiyuTokens.HoverIntentMs)
        };
        _hoverTimer.Tick += (_, _) =>
        {
            CancelHoverIntent();
            SetExpanded(true);
        };
        _hoverTimer.Start();
    }

    internal void RefreshMotionPreference()
    {
        var updated = MotionPreferences.ReduceMotion;
        if (updated == _reduceMotion) return;
        _reduceMotion = updated;
        if (updated)
        {
            CancelHoverIntent();
            _timer?.Stop();
            _timer = null;
            _progress = _target;
            StopMascotTimer();
            RefreshMascot(0);
        }
        else if (_progress > 0.001)
        {
            StartMascotTimer();
        }
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);
        drawingContext.PushTransform(new ScaleTransform(_scale, _scale));
        drawingContext.PushTransform(new TranslateTransform(_oledOffset.X, _oledOffset.Y));
        if (_progress < 0.999)
        {
            DrawScene(drawingContext, _collapsed, 1 - _progress, _palette);
        }
        if (_progress > 0.001)
        {
            DrawScene(drawingContext, _expanded, _progress, _palette);
            DrawScene(drawingContext, _mascot, _progress, _palette);
        }
        drawingContext.Pop();
        drawingContext.Pop();
    }

    private void LoadDock(uint dock)
    {
        _collapsed = SceneBridge.Load(false, dock);
        _expanded = SceneBridge.Load(true, dock);
        RefreshMascot(0);
        _collapsedPlacement = PanelBridge.Load(0, 0, QiyuTokens.CanvasWidth * _scale, QiyuTokens.CanvasHeight * _scale, dock, 0, _scale);
        _expandedPlacement = PanelBridge.Load(0, 0, QiyuTokens.CanvasWidth * _scale, QiyuTokens.CanvasHeight * _scale, dock, 1, _scale);
    }

    internal void SetMascotExpression(QiyuMascotExpression expression)
    {
        if (MascotSelection.ExplicitValue is not null) return;
        if (_mascotExpression == expression) return;
        _mascotExpression = expression;
        _mascotEpoch = DateTime.UtcNow;
        RefreshMascot(0);
        InvalidateVisual();
    }

    public void SuspendMascotAnimation()
    {
        _mascotPaused = true;
        StopMascotTimer();
    }

    public void ResumeMascotAnimation()
    {
        _mascotPaused = false;
        if (_progress > 0.001)
        {
            StartMascotTimer();
        }
    }

    private void StartMascotTimer()
    {
        if (_reduceMotion || _mascotPaused || _mascotTimer is not null) return;
        _mascotEpoch = DateTime.UtcNow;
        _mascotTimer = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(QiyuTokens.FrameIntervalMs)
        };
        _mascotTimer.Tick += (_, _) =>
        {
            if (_progress <= 0.001 && _target <= 0.001)
            {
                StopMascotTimer();
                return;
            }
            RefreshMascot((DateTime.UtcNow - _mascotEpoch).TotalSeconds);
            InvalidateVisual();
        };
        _mascotTimer.Start();
    }

    private void StopMascotTimer()
    {
        _mascotTimer?.Stop();
        _mascotTimer = null;
    }

    private void CancelHoverIntent()
    {
        _hoverTimer?.Stop();
        _hoverTimer = null;
    }

    private void RefreshMascot(double seconds)
    {
        _mascot = SceneBridge.LoadMascot(_dock, _mascotExpression, seconds);
    }

    private static void DrawScene(DrawingContext dc, QiyuScene scene, double alpha, QiyuPalette palette)
    {
        foreach (var element in scene.Elements)
        {
            var color = RoleColor(element.Role, palette);
            color.A = (byte)Math.Clamp(element.Opacity * alpha * 255, 0, 255);
            var brush = new SolidColorBrush(color);
            switch (element.Kind)
            {
                case "rect":
                {
                    var rect = new Rect(element.X, element.Y, element.Width, element.Height);
                    if (element.Shadow)
                    {
                        var shadow = color;
                        shadow.A = (byte)Math.Clamp(color.A * 0.28, 0, 255);
                        var shadowRect = rect;
                        shadowRect.Inflate(5, 5);
                        dc.DrawRoundedRectangle(
                            new SolidColorBrush(shadow),
                            null,
                            shadowRect,
                            element.Radius + 5,
                            element.Radius + 5);
                    }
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
                case "path":
                    if (element.Points is { Count: > 0 } points)
                    {
                        var geometry = new StreamGeometry();
                        using (var context = geometry.Open())
                        {
                            context.BeginFigure(
                                new Point(element.X + points[0][0], element.Y + points[0][1]),
                                element.StrokeWidth <= 0,
                                element.Closed);
                            for (var i = 1; i < points.Count; i++)
                            {
                                context.LineTo(
                                    new Point(element.X + points[i][0], element.Y + points[i][1]),
                                    true,
                                    false);
                            }
                        }
                        var pen = element.StrokeWidth > 0
                            ? new Pen(brush, element.StrokeWidth)
                            {
                                StartLineCap = PenLineCap.Round,
                                EndLineCap = PenLineCap.Round,
                                LineJoin = PenLineJoin.Round
                            }
                            : null;
                        dc.DrawGeometry(element.StrokeWidth <= 0 ? brush : null, pen, geometry);
                    }
                    break;
                case "text":
                    DrawText(dc, element, brush);
                    break;
            }
        }
    }

    private static void DrawText(DrawingContext dc, QiyuElement element, Brush brush)
    {
        if (string.IsNullOrEmpty(element.Text)) return;

        var formatted = new FormattedText(
            element.Text,
            CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight,
            QiyuFonts.Typeface,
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

    private static Color RoleColor(string role, QiyuPalette palette) => role switch
    {
        "surface" => palette.Surface,
        "surface.raised" => palette.SurfaceRaised,
        "rim" => palette.Rim,
        "text.primary" => palette.TextPrimary,
        "text.secondary" => palette.TextSecondary,
        "accent" => palette.Accent,
        "success" => palette.Success,
        "warning" => palette.Warning,
        "danger" => palette.Danger,
        _ => palette.TextSecondary
    };
}
