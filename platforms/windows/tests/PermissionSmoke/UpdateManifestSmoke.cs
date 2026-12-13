using System.Runtime.InteropServices;
using System.Text.Json;

namespace Qiyu.Next;

internal static class QiyuUpdateManifestSmoke
{
    private const string Hash =
        "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    public static bool Run()
    {
        var release = """{"version":"0.2.0","url":"https://github.com/example/qiyu/releases/tag/v0.2.0"}""";
        var missing = """{"version":"0.2.0","url":"https://github.com/example/qiyu/releases/download/v0.2.0/Qiyu.dmg"}""";
        var valid = $$"""{"version":"0.2.0","url":"https://github.com/example/qiyu/releases/download/v0.2.0/Qiyu.dmg","sha256":"{{Hash}}","size":1234}""";
        return Validate(release) && !Validate(missing) && Validate(valid);
    }

    private static bool Validate(string json)
    {
        var pointer = qiyu_update_manifest_validate_json(json, "");
        if (pointer == IntPtr.Zero) return false;
        try
        {
            var raw = Marshal.PtrToStringUTF8(pointer);
            if (raw is null) return false;
            using var document = JsonDocument.Parse(raw);
            return document.RootElement.GetProperty("valid").GetBoolean();
        }
        finally
        {
            qiyu_string_free(pointer);
        }
    }

    [DllImport("qiyu_ffi", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr qiyu_update_manifest_validate_json(
        [MarshalAs(UnmanagedType.LPUTF8Str)] string manifestJson,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string extraHosts);

    [DllImport("qiyu_ffi", CallingConvention = CallingConvention.Cdecl)]
    private static extern void qiyu_string_free(IntPtr pointer);
}
