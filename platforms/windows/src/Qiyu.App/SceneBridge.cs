using System.Runtime.InteropServices;
using System.Text.Json;

namespace Qiyu.Next;

internal static class SceneBridge
{
    private const uint Collapsed = 0;
    private const uint Expanded = 1;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    [DllImport("qiyu_ffi", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr qiyu_scene_for_dock_json(uint mode, uint dock);

    [DllImport("qiyu_ffi", CallingConvention = CallingConvention.Cdecl)]
    private static extern void qiyu_string_free(IntPtr ptr);

    [DllImport("qiyu_ffi", CallingConvention = CallingConvention.Cdecl)]
    private static extern uint qiyu_abi_version();

    public static uint AbiVersion => qiyu_abi_version();

    public static QiyuScene Load(bool expanded, uint dock = 0)
    {
        var pointer = qiyu_scene_for_dock_json(expanded ? Expanded : Collapsed, dock);
        if (pointer == IntPtr.Zero)
        {
            throw new InvalidOperationException("qiyu_scene_json returned null");
        }

        try
        {
            var json = Marshal.PtrToStringUTF8(pointer)
                ?? throw new InvalidOperationException("scene JSON was not UTF-8");
            return JsonSerializer.Deserialize<QiyuScene>(json, JsonOptions)
                ?? throw new InvalidOperationException("scene JSON did not decode");
        }
        finally
        {
            qiyu_string_free(pointer);
        }
    }
}
