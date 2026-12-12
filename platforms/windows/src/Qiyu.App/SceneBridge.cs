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
    private static extern IntPtr qiyu_scene_for_dock_module_localized_json(
        uint mode,
        uint dock,
        uint module,
        uint primaryActive,
        uint locale);

    [DllImport("qiyu_ffi", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr qiyu_mascot_scene_json(uint dock, uint expression, double seconds);

    [DllImport("qiyu_ffi", CallingConvention = CallingConvention.Cdecl)]
    private static extern void qiyu_string_free(IntPtr ptr);

    [DllImport("qiyu_ffi", CallingConvention = CallingConvention.Cdecl)]
    private static extern uint qiyu_abi_version();

    public static uint AbiVersion => qiyu_abi_version();

    public static QiyuScene Load(
        bool expanded,
        uint dock = 0,
        QiyuModule module = QiyuModule.Music,
        bool primaryActive = false)
    {
        var pointer = qiyu_scene_for_dock_module_localized_json(
            expanded ? Expanded : Collapsed,
            dock,
            (uint)module,
            primaryActive ? 1u : 0u,
            (uint)QiyuLocalization.Current);
        return Decode(pointer, "scene");
    }

    public static QiyuScene LoadMascot(
        uint dock,
        QiyuMascotExpression expression,
        double seconds)
    {
        var pointer = qiyu_mascot_scene_json(dock, (uint)expression, seconds);
        return Decode(pointer, "mascot scene");
    }

    private static QiyuScene Decode(IntPtr pointer, string label)
    {
        if (pointer == IntPtr.Zero)
        {
            throw new InvalidOperationException($"{label} JSON returned null");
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
