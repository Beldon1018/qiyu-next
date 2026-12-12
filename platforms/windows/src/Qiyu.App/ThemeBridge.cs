using System.Runtime.InteropServices;
using System.Text.Json;

namespace Qiyu.Next;

internal sealed record QiyuThemeValidation(bool Valid, List<string> Errors, List<string> Warnings);

internal static class ThemeBridge
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    [DllImport("qiyu_ffi", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr qiyu_theme_validate_json(
        [MarshalAs(UnmanagedType.LPUTF8Str)] string themeJson);

    [DllImport("qiyu_ffi", CallingConvention = CallingConvention.Cdecl)]
    private static extern void qiyu_string_free(IntPtr ptr);

    public static QiyuThemeValidation? Validate(QiyuThemeDefinition definition)
    {
        var json = JsonSerializer.Serialize(definition, JsonOptions);
        var pointer = qiyu_theme_validate_json(json);
        if (pointer == IntPtr.Zero) return null;
        try
        {
            var output = Marshal.PtrToStringUTF8(pointer);
            return output is null
                ? null
                : JsonSerializer.Deserialize<QiyuThemeValidation>(output, JsonOptions);
        }
        finally
        {
            qiyu_string_free(pointer);
        }
    }
}
