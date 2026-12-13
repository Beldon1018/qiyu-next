using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace Qiyu.Next;

internal sealed record QiyuUpdateManifest(
    string Version,
    string Url,
    string? Notes,
    string? Sha256,
    ulong? Size);

internal sealed record QiyuUpdateManifestValidation(
    bool Valid,
    bool ArtifactUrl,
    bool Sha256Required,
    string[] Errors);

internal abstract record QiyuUpdateResult
{
    public sealed record NotConfigured : QiyuUpdateResult;
    public sealed record Current : QiyuUpdateResult;
    public sealed record Available(QiyuUpdateManifest Manifest) : QiyuUpdateResult;
    public sealed record Failed(string Message) : QiyuUpdateResult;
}

internal static class QiyuUpdateService
{
    private static readonly HttpClient Client = QiyuNetworkPolicy.CreateHttpClient(
        TimeSpan.FromSeconds(8));

    public static Uri? FeedUrl
    {
        get
        {
            var raw = Environment.GetEnvironmentVariable("QIYU_UPDATE_FEED");
            return Uri.TryCreate(raw, UriKind.Absolute, out var uri) &&
                   QiyuNetworkPolicy.IsAllowed(uri, QiyuNetworkPurpose.Update)
                ? uri
                : null;
        }
    }

    public static async Task<QiyuUpdateResult> CheckAsync(string currentVersion)
    {
        if (FeedUrl is not { } feed) return new QiyuUpdateResult.NotConfigured();
        try
        {
            var json = await Client.GetStringAsync(feed);
            if (!ValidateManifest(json))
            {
                return new QiyuUpdateResult.Failed("invalid update feed");
            }
            var manifest = JsonSerializer.Deserialize<QiyuUpdateManifest>(
                json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (manifest is null ||
                !Uri.TryCreate(manifest.Url, UriKind.Absolute, out var release) ||
                !QiyuNetworkPolicy.IsAllowed(release, QiyuNetworkPurpose.Update))
            {
                return new QiyuUpdateResult.Failed("invalid update feed");
            }
            var ordering = QiyuAppInfo.CompareVersions(manifest.Version, currentVersion);
            return ordering switch
            {
                null => new QiyuUpdateResult.Failed("invalid version"),
                > 0 => new QiyuUpdateResult.Available(manifest),
                _ => new QiyuUpdateResult.Current()
            };
        }
        catch (Exception error)
        {
            return new QiyuUpdateResult.Failed(error.Message);
        }
    }
    private static bool ValidateManifest(string json)
    {
        var pointer = qiyu_update_manifest_validate_json(
            json,
            QiyuNetworkPolicy.UpdateAllowedHosts);
        if (pointer == IntPtr.Zero) return false;
        try
        {
            var raw = Marshal.PtrToStringUTF8(pointer);
            if (raw is null) return false;
            return JsonSerializer.Deserialize<QiyuUpdateManifestValidation>(
                raw,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true })?.Valid == true;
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
