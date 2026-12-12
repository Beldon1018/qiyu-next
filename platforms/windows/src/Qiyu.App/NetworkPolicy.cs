using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Authentication;

namespace Qiyu.Next;

internal enum QiyuNetworkPurpose : uint
{
    Weather = 0,
    Lyrics = 1,
    Update = 2,
    MediaArtwork = 3
}

internal static class QiyuNetworkPolicy
{
    public static string UpdateAllowedHosts =>
        Environment.GetEnvironmentVariable("QIYU_UPDATE_ALLOWED_HOSTS") ?? "";

    public static bool IsAllowed(Uri? uri, QiyuNetworkPurpose purpose)
    {
        if (uri is null || !uri.IsAbsoluteUri) return false;
        var extraHosts = purpose == QiyuNetworkPurpose.Update ? UpdateAllowedHosts : "";
        return qiyu_network_url_allowed(
            uri.AbsoluteUri,
            (uint)purpose,
            extraHosts) != 0;
    }

    public static HttpClient CreateHttpClient(TimeSpan? timeout = null)
    {
        var handler = new HttpClientHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            AutomaticDecompression = DecompressionMethods.GZip |
                DecompressionMethods.Deflate |
                DecompressionMethods.Brotli,
            SslProtocols = SslProtocols.Tls12
        };
        return new HttpClient(handler)
        {
            Timeout = timeout ?? TimeSpan.FromSeconds(12)
        };
    }

    internal static bool SmokeTest()
    {
        var allowed = IsAllowed(
            new Uri("https://api.open-meteo.com/v1/forecast"),
            QiyuNetworkPurpose.Weather);
        var artwork = IsAllowed(
            new Uri("https://p3-sign.douyinpic.com/cover.jpg"),
            QiyuNetworkPurpose.MediaArtwork);
        var blockedScheme = IsAllowed(
            new Uri("http://api.open-meteo.com/v1/forecast"),
            QiyuNetworkPurpose.Weather);
        var blockedLookalike = IsAllowed(
            new Uri("https://api.open-meteo.com.evil.example/"),
            QiyuNetworkPurpose.Weather);
        var customUpdate = IsAllowed(
            new Uri("https://updates.example.com/qiyu.json"),
            QiyuNetworkPurpose.Update);
        return allowed && artwork && !blockedScheme && !blockedLookalike && !customUpdate;
    }

    [DllImport("qiyu_ffi", CallingConvention = CallingConvention.Cdecl)]
    private static extern uint qiyu_network_url_allowed(
        [MarshalAs(UnmanagedType.LPUTF8Str)] string url,
        uint purpose,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string extraHosts);
}
