using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;

namespace Qiyu.Next;

public partial class MainWindow : Window
{
    private HwndSource? _source;
    private IntPtr _handle;
    private System.Windows.Threading.DispatcherTimer? _monitorTimer;
    private PixelRect? _lastMonitor;
    private readonly double _scale = QiyuScale.Value;
    private uint _dock = DockSelection.Value;
    private bool _dragArmed;
    private bool _dragging;
    private bool _freePlacement;
    private (int X, int Y) _dragCursor;
    private QiyuActiveTheme _activeTheme = ThemeStore.Current;
    private ThemeEditorWindow? _themeEditor;

    public MainWindow()
    {
        InitializeComponent();
        _dock = Island.Dock;
        Island.SetPalette(_activeTheme.Palette);
        Loaded += OnLoaded;
        Island.MouseEnter += OnIslandMouseEnter;
        Island.MouseMove += OnIslandMouseMove;
        Island.MouseLeave += OnIslandMouseLeave;
        Island.MouseLeftButtonDown += OnIslandMouseDown;
        Island.MouseLeftButtonUp += OnIslandMouseUp;
        Island.MouseRightButtonUp += OnIslandRightClick;
        SystemParameters.StaticPropertyChanged += OnSystemParametersChanged;
        Closed += OnClosed;
        _monitorTimer = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(500)
        };
        _monitorTimer.Tick += (_, _) =>
        {
            RefreshMonitorIfNeeded();
            RefreshOled();
        };
        _monitorTimer.Start();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        PlaceOnCurrentMonitor();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _handle = new WindowInteropHelper(this).Handle;
        NativeWindow.ApplyNonActivatingStyle(_handle);
        _source = HwndSource.FromHwnd(_handle);
        _source?.AddHook(WndProc);
        PlaceOnCurrentMonitor();
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == NativeWindow.WmNcHitTest)
        {
            var point = PointFromScreen(new Point(
                unchecked((short)(lParam.ToInt64() & 0xffff)),
                unchecked((short)((lParam.ToInt64() >> 16) & 0xffff))));
            handled = true;
            return new IntPtr(_dragging || Island.ContainsPoint(point)
                ? NativeWindow.HtClient
                : NativeWindow.HtTransparent);
        }

        if (msg == NativeWindow.WmDisplayChange || msg == NativeWindow.WmDpiChanged)
        {
            Dispatcher.BeginInvoke(new Action(PlaceOnCurrentMonitor));
        }
        else if (msg == NativeWindow.WmSettingChange)
        {
            Dispatcher.BeginInvoke(new Action(Island.RefreshMotionPreference));
        }
        return IntPtr.Zero;
    }

    private void OnIslandMouseMove(object sender, MouseEventArgs e)
    {
        if (_dragArmed)
        {
            var cursor = MonitorService.CursorPixels();
            var monitor = MonitorService.Current(_handle);
            var scale = monitor.Dpi / 96.0;
            var dx = cursor.X - _dragCursor.X;
            var dy = cursor.Y - _dragCursor.Y;
            if (!_dragging && Math.Abs(dx) + Math.Abs(dy) > 4 * scale)
            {
                _dragging = true;
                Island.CollapseNow();
                if (MascotSelection.ExplicitValue is null)
                {
                    Island.SetMascotExpression(QiyuMascotExpression.Alert);
                }
            }

            if (_dragging)
            {
                var work = monitor.Work.ToDip(scale);
                var clamped = PanelBridge.ClampWindow(
                    Left + dx / scale,
                    Top + dy / scale,
                    Width,
                    Height,
                    work.X,
                    work.Y,
                    work.Width,
                    work.Height);
                Left = clamped.X;
                Top = clamped.Y;
                _dragCursor = cursor;
                return;
            }
        }

        Island.RequestExpanded(Island.ContainsPoint(e.GetPosition(Island)));
    }

    private void OnIslandMouseEnter(object sender, MouseEventArgs e)
    {
        if (!_dragArmed && !_dragging)
        {
            Island.RequestExpanded(true);
        }
    }

    private void OnIslandMouseLeave(object sender, MouseEventArgs e)
    {
        if (!_dragArmed && !_dragging)
        {
            Island.RequestExpanded(false);
        }
    }

    private void OnIslandMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (!Island.ContainsPoint(e.GetPosition(Island))) return;
        _dragArmed = true;
        _dragging = false;
        _freePlacement = false;
        _dragCursor = MonitorService.CursorPixels();
        Island.SetExpanded(true);
        if (MascotSelection.ExplicitValue is null)
        {
            Island.SetMascotExpression(QiyuMascotExpression.Happy);
        }
        Island.CaptureMouse();
    }

    private void OnIslandMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!_dragArmed) return;
        Island.ReleaseMouseCapture();
        if (_dragging)
        {
            var monitor = MonitorService.Current(_handle);
            var scale = monitor.Dpi / 96.0;
            var work = monitor.Work.ToDip(scale);
            var cursor = MonitorService.CursorPixels();
            var nearest = PanelBridge.NearestDock(
                work.X,
                work.Y,
                work.Width,
                work.Height,
                cursor.X / scale,
                cursor.Y / scale);
            if (nearest is uint dock)
            {
                _freePlacement = false;
                _dock = dock;
                Island.SetDock(dock);
                PlaceOnCurrentMonitor();
            }
            else
            {
                // No nearest dock means free placement: keep the dropped window position.
                _freePlacement = true;
            }
        }
        _dragArmed = false;
        _dragging = false;
        if (MascotSelection.ExplicitValue is null)
        {
            Island.SetMascotExpression(QiyuMascotExpression.Curious);
        }
    }

    private void OnIslandRightClick(object sender, MouseButtonEventArgs e)
    {
        if (!Island.ContainsPoint(e.GetPosition(Island))) return;
        e.Handled = true;
        OpenThemeEditor();
    }

    private void OpenThemeEditor()
    {
        if (_themeEditor is not null)
        {
            _themeEditor.Activate();
            return;
        }
        var editor = new ThemeEditorWindow(
            _activeTheme,
            theme =>
            {
                _activeTheme = theme;
                Island.SetPalette(theme.Palette);
            },
            theme =>
            {
                _activeTheme = theme;
                Island.SetPalette(theme.Palette);
            },
            theme =>
            {
                _activeTheme = theme;
                Island.SetPalette(theme.Palette);
            })
        {
            Owner = this
        };
        editor.Closed += (_, _) => _themeEditor = null;
        _themeEditor = editor;
        editor.Show();
    }

    private void RefreshOled()
    {
        if (Environment.GetEnvironmentVariable("QIYU_OLED_SHIFT") == "0")
        {
            Island.SetOledOffset(new QiyuOffset(0, 0));
            return;
        }
        var seconds = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;
        Island.SetOledOffset(PanelBridge.OledOffset(seconds));
    }

    private void OnSystemParametersChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (string.IsNullOrEmpty(e.PropertyName) ||
            e.PropertyName == nameof(SystemParameters.ClientAreaAnimation))
        {
            Island.RefreshMotionPreference();
        }
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        SystemParameters.StaticPropertyChanged -= OnSystemParametersChanged;
        _monitorTimer?.Stop();
        _monitorTimer = null;
        _source?.RemoveHook(WndProc);
        _source = null;
        _themeEditor?.Close();
        _themeEditor = null;
    }

    private void RefreshMonitorIfNeeded()
    {
        if (_handle == IntPtr.Zero || _dragging || _dragArmed || _freePlacement) return;
        var monitor = MonitorService.Current(_handle).Monitor;
        if (_lastMonitor != monitor)
        {
            PlaceOnCurrentMonitor();
        }
    }

    private void PlaceOnCurrentMonitor()
    {
        if (_handle == IntPtr.Zero) return;
        var monitor = MonitorService.Current(_handle);
        _lastMonitor = monitor.Monitor;
        var scale = monitor.Dpi / 96.0;
        var work = monitor.Work.ToDip(scale);
        var placement = PanelBridge.Load(work.X, work.Y, work.Width, work.Height, _dock, 0, _scale);
        Width = QiyuTokens.CanvasWidth * _scale;
        Height = QiyuTokens.CanvasHeight * _scale;
        Left = placement.Window.X;
        Top = placement.Window.Y;
    }
}
