using System.Runtime.InteropServices;
using System.Text.Json;

namespace Qiyu.Next;

internal sealed record QiyuPanelPlacement(
    string Dock,
    QiyuRect Window,
    QiyuRect Island);

internal sealed record QiyuFloatingPlacement(string Dock, QiyuRect Window, double ShiftX, double ShiftY);

internal static class PanelBridge
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    [DllImport("qiyu_ffi", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr qiyu_floating_placement_json(float workX, float workY,
        float workWidth, float workHeight, float x, float y, uint dock, float scale);

    public static QiyuFloatingPlacement Floating(QiyuRect work, double x, double y, uint dock, double scale)
    {
        var pointer = qiyu_floating_placement_json((float)work.X, (float)work.Y,
            (float)work.Width, (float)work.Height, (float)x, (float)y, dock, (float)scale);
        if (pointer == IntPtr.Zero) throw new InvalidOperationException("Missing floating placement");
        try
        {
            return JsonSerializer.Deserialize<QiyuFloatingPlacement>(Marshal.PtrToStringUTF8(pointer)!, JsonOptions)
                ?? throw new InvalidOperationException("Invalid floating placement");
        }
        finally { qiyu_string_free(pointer); }
    }

    [DllImport("qiyu_ffi", CallingConvention = CallingConvention.Cdecl)]
    private static extern uint qiyu_nearest_dock_optional(
        float workX,
        float workY,
        float workWidth,
        float workHeight,
        float pointerX,
        float pointerY);

    [DllImport("qiyu_ffi", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr qiyu_clamp_window_json(
        float windowX,
        float windowY,
        float windowWidth,
        float windowHeight,
        float workX,
        float workY,
        float workWidth,
        float workHeight);

    [DllImport("qiyu_ffi", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr qiyu_oled_offset_json(double seconds);

    [DllImport("qiyu_ffi", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr qiyu_panel_scaled_json(
        float workX,
        float workY,
        float workWidth,
        float workHeight,
        uint dock,
        uint mode,
        float scale);

    [DllImport("qiyu_ffi", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr qiyu_panel_json(
        float workX,
        float workY,
        float workWidth,
        float workHeight,
        uint dock,
        uint mode);

    public static QiyuPanelPlacement Load(
        double workX,
        double workY,
        double workWidth,
        double workHeight,
        uint dock = 0,
        uint mode = 0,
        double scale = 1.0)
    {
        var pointer = qiyu_panel_scaled_json(
            (float)workX,
            (float)workY,
            (float)workWidth,
            (float)workHeight,
            dock,
            mode,
            (float)scale);
        if (pointer == IntPtr.Zero)
        {
            throw new InvalidOperationException("qiyu_panel_json returned null");
        }

        try
        {
            var json = Marshal.PtrToStringUTF8(pointer)
                ?? throw new InvalidOperationException("panel JSON was not UTF-8");
            return JsonSerializer.Deserialize<QiyuPanelPlacement>(json, JsonOptions)
                ?? throw new InvalidOperationException("panel JSON did not decode");
        }
        finally
        {
            qiyu_string_free(pointer);
        }
    }

    public static uint? NearestDock(
        double workX,
        double workY,
        double workWidth,
        double workHeight,
        double pointerX,
        double pointerY)
    {
        var value = qiyu_nearest_dock_optional(
            (float)workX,
            (float)workY,
            (float)workWidth,
            (float)workHeight,
            (float)pointerX,
            (float)pointerY);
        return value == uint.MaxValue ? null : value;
    }

    public static QiyuOffset OledOffset(double seconds)
    {
        var pointer = qiyu_oled_offset_json(seconds);
        if (pointer == IntPtr.Zero)
        {
            throw new InvalidOperationException("qiyu_oled_offset_json returned null");
        }
        try
        {
            var json = Marshal.PtrToStringUTF8(pointer)
                ?? throw new InvalidOperationException("OLED offset JSON was not UTF-8");
            return JsonSerializer.Deserialize<QiyuOffset>(json, JsonOptions)
                ?? throw new InvalidOperationException("OLED offset JSON did not decode");
        }
        finally
        {
            qiyu_string_free(pointer);
        }
    }

    public static QiyuRect ClampWindow(
        double windowX,
        double windowY,
        double windowWidth,
        double windowHeight,
        double workX,
        double workY,
        double workWidth,
        double workHeight)
    {
        var pointer = qiyu_clamp_window_json(
            (float)windowX,
            (float)windowY,
            (float)windowWidth,
            (float)windowHeight,
            (float)workX,
            (float)workY,
            (float)workWidth,
            (float)workHeight);
        if (pointer == IntPtr.Zero)
        {
            throw new InvalidOperationException("qiyu_clamp_window_json returned null");
        }

        try
        {
            var json = Marshal.PtrToStringUTF8(pointer)
                ?? throw new InvalidOperationException("clamped window JSON was not UTF-8");
            return JsonSerializer.Deserialize<QiyuRect>(json, JsonOptions)
                ?? throw new InvalidOperationException("clamped window JSON did not decode");
        }
        finally
        {
            qiyu_string_free(pointer);
        }
    }

    [DllImport("qiyu_ffi", CallingConvention = CallingConvention.Cdecl)]
    private static extern void qiyu_string_free(IntPtr pointer);
}
