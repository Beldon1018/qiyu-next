using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace Qiyu.Next;

public partial class MainWindow : Window
{
    private HwndSource? _source;

    public MainWindow()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Island.MouseMove += OnIslandMouseMove;
        Island.MouseLeave += (_, _) => Island.SetExpanded(false);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        var work = SystemParameters.WorkArea;
        var placement = PanelBridge.Load(work.Left, work.Top, work.Width, work.Height, DockSelection.Value);
        Left = placement.Window.X;
        Top = placement.Window.Y;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var handle = new WindowInteropHelper(this).Handle;
        NativeWindow.ApplyNonActivatingStyle(handle);
        _source = HwndSource.FromHwnd(handle);
        _source?.AddHook(WndProc);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == NativeWindow.WmNcHitTest)
        {
            var point = PointFromScreen(new Point(
                unchecked((short)(lParam.ToInt64() & 0xffff)),
                unchecked((short)((lParam.ToInt64() >> 16) & 0xffff))));
            handled = true;
            return new IntPtr(Island.ContainsPoint(point) ? NativeWindow.HtClient : NativeWindow.HtTransparent);
        }
        return IntPtr.Zero;
    }

    private void OnIslandMouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        Island.SetExpanded(Island.ContainsPoint(e.GetPosition(Island)));
    }
}
