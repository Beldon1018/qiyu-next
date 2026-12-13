using System.Runtime.InteropServices;
using System.Text.Json;

namespace Qiyu.Next;

internal static class QiyuDiagnosticsSmoke
{
    public static bool Run()
    {
        var input = "home /Users/alice contact alice@example.com " +
                    "password=secret title=Private Song";
        var homes = "[\"/Users/alice\"]";
        var pointer = qiyu_diagnostics_sanitize(input, homes, 1024);
        if (pointer == IntPtr.Zero) return false;
        try
        {
            var json = Marshal.PtrToStringUTF8(pointer);
            if (json is null) return false;
            using var document = JsonDocument.Parse(json);
            var text = document.RootElement.GetProperty("text").GetString() ?? "";
            var redacted = document.RootElement.GetProperty("redacted").GetBoolean();
            return redacted &&
                   text.Contains("home ~") &&
                   text.Contains("[redacted]") &&
                   text.Contains("[email]") &&
                   !text.Contains("alice") &&
                   !text.Contains("secret") &&
                   !text.Contains("Private Song");
        }
        finally
        {
            qiyu_string_free(pointer);
        }
    }

    [DllImport("qiyu_ffi", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr qiyu_diagnostics_sanitize(
        [MarshalAs(UnmanagedType.LPUTF8Str)] string text,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string homePathsJson,
        uint maximumBytes);

    [DllImport("qiyu_ffi", CallingConvention = CallingConvention.Cdecl)]
    private static extern void qiyu_string_free(IntPtr pointer);
}
