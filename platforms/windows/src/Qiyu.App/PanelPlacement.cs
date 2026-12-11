using System.Runtime.InteropServices;
using System.Text.Json;

namespace Qiyu.Next;

internal sealed record QiyuPanelPlacement(
    string Dock,
    QiyuRect Window,
    QiyuRect Island);

internal static class PanelBridge
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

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
        uint mode = 0)
    {
        var pointer = qiyu_panel_json(
            (float)workX,
            (float)workY,
            (float)workWidth,
            (float)workHeight,
            dock,
            mode);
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

    [DllImport("qiyu_ffi", CallingConvention = CallingConvention.Cdecl)]
    private static extern void qiyu_string_free(IntPtr pointer);
}
