using System.Reflection;
using System.Runtime.InteropServices;

namespace Qiyu.Next;

internal static class QiyuAppInfo
{
    private static readonly Version VersionValue =
        Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 1, 0, 0);

    public static string Version => $"{VersionValue.Major}.{VersionValue.Minor}.{VersionValue.Build}";

    public static string Build => VersionValue.Revision.ToString();

    public static Uri? RepositoryUrl
    {
        get
        {
            var raw = Environment.GetEnvironmentVariable("QIYU_REPOSITORY_URL")
                ?? "https://github.com/Beldon1018/qiyu-next";
            return Uri.TryCreate(raw, UriKind.Absolute, out var uri) &&
                   QiyuNetworkPolicy.IsAllowed(uri, QiyuNetworkPurpose.Update)
                ? uri
                : null;
        }
    }

    [DllImport("qiyu_ffi", CallingConvention = CallingConvention.Cdecl)]
    private static extern int qiyu_version_compare(
        [MarshalAs(UnmanagedType.LPUTF8Str)] string left,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string right);

    public static int? CompareVersions(string left, string right)
    {
        var result = qiyu_version_compare(left, right);
        return result == int.MinValue ? null : result;
    }
}
