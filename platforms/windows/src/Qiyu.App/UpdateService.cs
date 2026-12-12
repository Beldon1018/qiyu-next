using System.Net.Http;
using System.Text.Json;

namespace Qiyu.Next;

internal sealed record QiyuUpdateManifest(string Version, string Url, string? Notes);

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
}
