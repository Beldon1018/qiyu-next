using System.Runtime.InteropServices;

namespace Qiyu.Next;

internal static class NativeWindow
{
    public const int GwlExStyle = -20;
    public const long WsExToolWindow = 0x00000080L;
    public const long WsExNoActivate = 0x08000000L;

    public const uint WmNcHitTest = 0x0084;
    public const int WmSettingChange = 0x001A;
    public const int WmDisplayChange = 0x007E;
    public const int WmDpiChanged = 0x02E0;
    public const int HtClient = 1;
    public const int HtTransparent = -1;

    private const int DwmwaNcRenderingPolicy = 2;
    private const int DwmNcrpDisabled = 1;
    private const int DwmwaWindowCornerPreference = 33;
    private const int DwmWcpDoNotRound = 1;
    private const int DwmwaSystemBackdropType = 38;
    private const uint WdaNone = 0x00000000;
    private const uint WdaExcludeFromCapture = 0x00000011;

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
    private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
    private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr value);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(
        IntPtr hWnd,
        IntPtr hWndInsertAfter,
        int x,
        int y,
        int cx,
        int cy,
        uint flags);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint dwAffinity);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out int value, int size);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    private static readonly IntPtr HwndTopmost = new(-1);
    private const uint SwpNoActivate = 0x0010;
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoMove = 0x0002;
    private const uint SwpNoZOrder = 0x0004;

    public static void MoveInPixels(IntPtr hwnd, double x, double y) =>
        SetWindowPos(hwnd, IntPtr.Zero, (int)Math.Round(x), (int)Math.Round(y), 0, 0,
            SwpNoActivate | SwpNoSize | SwpNoZOrder);

    public static void DisableWindowShadow(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;
        try
        {
            var policy = DwmNcrpDisabled;
            _ = DwmSetWindowAttribute(hwnd, DwmwaNcRenderingPolicy, ref policy, sizeof(int));
            var corner = DwmWcpDoNotRound;
            _ = DwmSetWindowAttribute(hwnd, DwmwaWindowCornerPreference, ref corner, sizeof(int));
        }
        catch
        {
            // Older Windows versions without DWM corner attribute.
        }
    }

    public static void ApplyNonActivatingStyle(IntPtr hwnd)
    {
        var style = GetWindowLongPtr(hwnd, GwlExStyle).ToInt64();
        style |= WsExToolWindow | WsExNoActivate;
        SetWindowLongPtr(hwnd, GwlExStyle, new IntPtr(style));
        DisableWindowShadow(hwnd);
        SetWindowPos(hwnd, HwndTopmost, 0, 0, 0, 0, SwpNoActivate | SwpNoSize | SwpNoMove);
    }

    public static void SetHideFromCapture(IntPtr hwnd, bool hide)
    {
        if (hwnd == IntPtr.Zero) return;
        try
        {
            SetWindowDisplayAffinity(hwnd, hide ? WdaExcludeFromCapture : WdaNone);
        }
        catch
        {
            // Requires Windows 10 2004+.
        }
    }

    // Only used by the native smoke test. Older Windows builds do not expose this attribute.
    public static bool HasNoSystemBackdrop(IntPtr hwnd) =>
        !OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22621) ||
        (DwmGetWindowAttribute(hwnd, DwmwaSystemBackdropType, out var type, sizeof(int)) == 0 &&
            type is 0 or 1); // DWMSBT_AUTO or DWMSBT_NONE

    public static void ApplyKeyboardFocusStyle(IntPtr hwnd)
    {
        var style = GetWindowLongPtr(hwnd, GwlExStyle).ToInt64();
        style = (style | WsExToolWindow) & ~WsExNoActivate;
        SetWindowLongPtr(hwnd, GwlExStyle, new IntPtr(style));
        SetWindowPos(hwnd, HwndTopmost, 0, 0, 0, 0, SwpNoSize | SwpNoMove);
    }

    public static bool HasNonActivatingStyle(IntPtr hwnd)
    {
        var style = GetWindowLongPtr(hwnd, GwlExStyle).ToInt64();
        return (style & WsExToolWindow) != 0 && (style & WsExNoActivate) != 0;
    }

    public static IntPtr ForegroundWindow() => GetForegroundWindow();

    public static void RestoreForegroundWindow(IntPtr hwnd)
    {
        if (hwnd != IntPtr.Zero) SetForegroundWindow(hwnd);
    }

    public static void BringToFront(System.Windows.Window window)
    {
        var handle = new System.Windows.Interop.WindowInteropHelper(window).Handle;
        var wasTopmost = window.Topmost;
        if (!wasTopmost) window.Topmost = true;
        if (handle != IntPtr.Zero) SetForegroundWindow(handle);
        window.Activate();
        window.Focus();
        if (!wasTopmost) window.Topmost = false;
    }
}
