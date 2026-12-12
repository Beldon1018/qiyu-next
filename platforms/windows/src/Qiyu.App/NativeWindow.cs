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

    private static readonly IntPtr HwndTopmost = new(-1);
    private const uint SwpNoActivate = 0x0010;
    private const uint SwpNoSize = 0x0001;

    public static void ApplyNonActivatingStyle(IntPtr hwnd)
    {
        var style = GetWindowLongPtr(hwnd, GwlExStyle).ToInt64();
        style |= WsExToolWindow | WsExNoActivate;
        SetWindowLongPtr(hwnd, GwlExStyle, new IntPtr(style));
        SetWindowPos(hwnd, HwndTopmost, 0, 0, 0, 0, SwpNoActivate | SwpNoSize);
    }

    public static void ApplyKeyboardFocusStyle(IntPtr hwnd)
    {
        var style = GetWindowLongPtr(hwnd, GwlExStyle).ToInt64();
        style = (style | WsExToolWindow) & ~WsExNoActivate;
        SetWindowLongPtr(hwnd, GwlExStyle, new IntPtr(style));
        SetWindowPos(hwnd, HwndTopmost, 0, 0, 0, 0, SwpNoSize);
    }

    public static IntPtr ForegroundWindow() => GetForegroundWindow();

    public static void RestoreForegroundWindow(IntPtr hwnd)
    {
        if (hwnd != IntPtr.Zero) SetForegroundWindow(hwnd);
    }

    public static int HitTestScreenPoint(IntPtr lParam, Func<int, int, bool> contains)
    {
        var x = unchecked((short)(lParam.ToInt64() & 0xffff));
        var y = unchecked((short)((lParam.ToInt64() >> 16) & 0xffff));
        return contains(x, y) ? HtClient : HtTransparent;
    }
}
