using System.Runtime.InteropServices;

namespace Qiyu.Next;

internal readonly record struct PixelRect(int Left, int Top, int Right, int Bottom)
{
    public int Width => Right - Left;
    public int Height => Bottom - Top;

    public QiyuRect ToDip(double scale) => new(
        Left / scale,
        Top / scale,
        Width / scale,
        Height / scale);
}

internal readonly record struct MonitorSnapshot(string Device, PixelRect Monitor, PixelRect Work, uint Dpi);

internal static class MonitorService
{
    private const uint MonitorDefaultToNearest = 2;

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MonitorInfo
    {
        public int Size;
        public NativeRect Monitor;
        public NativeRect Work;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetCursorPos(out NativePoint point);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr MonitorFromPoint(NativePoint point, uint flags);

    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW", SetLastError = true)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetDpiForWindow(IntPtr hwnd);

    [DllImport("shcore.dll", SetLastError = true)]
    private static extern int GetDpiForMonitor(
        IntPtr monitor,
        int dpiType,
        out uint dpiX,
        out uint dpiY);

    public static (int X, int Y) CursorPixels()
    {
        if (!GetCursorPos(out var point))
        {
            throw new InvalidOperationException("GetCursorPos failed");
        }
        return (point.X, point.Y);
    }

    public static MonitorSnapshot Selected(IntPtr hwnd, string device)
    {
        var display = System.Windows.Forms.Screen.AllScreens.FirstOrDefault(screen =>
            string.Equals(screen.DeviceName, device, StringComparison.OrdinalIgnoreCase))
            ?? System.Windows.Forms.Screen.PrimaryScreen;
        var bounds = display?.Bounds ?? default;
        return At(hwnd, (bounds.Left + bounds.Width / 2, bounds.Top + bounds.Height / 2));
    }

    public static MonitorSnapshot At(IntPtr hwnd, (int X, int Y) pixels)
    {
        var monitor = MonitorFromPoint(new NativePoint { X = pixels.X, Y = pixels.Y }, MonitorDefaultToNearest);
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfo(monitor, ref info))
        {
            throw new InvalidOperationException("GetMonitorInfoW failed");
        }

        uint dpi = 0;
        try
        {
            // MDT_EFFECTIVE_DPI = 0. This queries the target monitor, not the
            // currently attached window, which matters when crossing displays.
            if (GetDpiForMonitor(monitor, 0, out var dpiX, out _) == 0 && dpiX > 0)
            {
                dpi = dpiX;
            }
        }
        catch (DllNotFoundException)
        {
            // Older systems: fall back to the window DPI below.
        }

        if (dpi == 0 && hwnd != IntPtr.Zero)
        {
            try
            {
                var detected = GetDpiForWindow(hwnd);
                if (detected > 0) dpi = detected;
            }
            catch (EntryPointNotFoundException)
            {
                // Windows 10 1607+ provides GetDpiForWindow. Keep a safe fallback.
            }
        }

        return new MonitorSnapshot(
            info.Device,
            new PixelRect(info.Monitor.Left, info.Monitor.Top, info.Monitor.Right, info.Monitor.Bottom),
            new PixelRect(info.Work.Left, info.Work.Top, info.Work.Right, info.Work.Bottom),
            dpi == 0 ? 96u : dpi);
    }
}
