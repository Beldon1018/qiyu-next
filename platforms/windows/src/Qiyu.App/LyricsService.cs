using System.Net.Http;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Qiyu.Next;

internal sealed record QiyuLyricsLine(double TimeMs, string Text);

internal sealed class LyricsService : IDisposable
{
    private sealed record CacheEntry(
        string? SyncedLyrics,
        string? PlainLyrics,
        double FetchedAt,
        string Source);

    private sealed record ApiResponse(
        string? SyncedLyrics,
        string? PlainLyrics,
        string? TrackName,
        string? ArtistName,
        double? Duration);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly object _gate = new();
    private readonly HttpClient _http = QiyuNetworkPolicy.CreateHttpClient();
    private readonly TimeSpan _cacheLifetime = TimeSpan.FromDays(30);
    private readonly TimeSpan _retryLifetime = TimeSpan.FromSeconds(60);
    private readonly Dictionary<string, DateTime> _retryAfter = new();
    private string? _currentKey;
    private List<QiyuLyricsLine> _currentLines = new();
    private int _generation;
    private CancellationTokenSource? _requestCts;

    public event Action? Updated;

    public LyricsService()
    {
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("QiyuNext/0.1 (LRCLIB lyrics adapter)");
    }

    public string? ActiveLine(QiyuMediaSession session, out bool hasTimedLyrics)
    {
        hasTimedLyrics = false;
        if (string.IsNullOrWhiteSpace(session.Title) ||
            string.IsNullOrWhiteSpace(session.Artist))
        {
            return null;
        }

        var key = KeyFor(session);
        var shouldFetch = false;
        string? result;
        lock (_gate)
        {
            if (key != _currentKey)
            {
                _requestCts?.Cancel();
                _requestCts?.Dispose();
                _requestCts = null;
                _generation++;
                _currentKey = key;
                _currentLines = new List<QiyuLyricsLine>();
                if (ReadCache(key) is { } cached)
                {
                    _currentLines = SceneBridge.LoadLyrics(cached.SyncedLyrics ?? "");
                    if (DateTime.UtcNow - DateTimeOffset.FromUnixTimeSeconds(
                            (long)cached.FetchedAt).UtcDateTime >= _cacheLifetime)
                    {
                        shouldFetch = true;
                    }
                }
                else
                {
                    shouldFetch = true;
                }
            }
            hasTimedLyrics = _currentLines.Count != 0;
            var index = _currentLines.FindLastIndex(line => line.TimeMs <= session.PositionMs);
            result = index >= 0 ? _currentLines[index].Text.Trim() : null;
            if (result?.Length == 0) result = null;
        }

        if (shouldFetch)
        {
            _ = FetchAsync(key, session);
        }
        return result;
    }

    public void Reset()
    {
        lock (_gate)
        {
            _requestCts?.Cancel();
            _requestCts?.Dispose();
            _requestCts = null;
            _generation++;
            _currentKey = null;
            _currentLines = new List<QiyuLyricsLine>();
        }
    }

    private async Task FetchAsync(string key, QiyuMediaSession session)
    {
        int generation;
        CancellationToken token;
        lock (_gate)
        {
            if (_retryAfter.TryGetValue(key, out var retryAt) && retryAt > DateTime.UtcNow)
            {
                return;
            }
            generation = _generation;
            _requestCts?.Cancel();
            _requestCts?.Dispose();
            _requestCts = new CancellationTokenSource();
            token = _requestCts.Token;
        }

        ApiResponse? response = null;
        try
        {
            response = await FetchExactAsync(session, token) ??
                       await FetchSearchAsync(session, token);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch
        {
            response = null;
        }

        lock (_gate)
        {
            if (token.IsCancellationRequested ||
                generation != _generation ||
                key != _currentKey)
            {
                return;
            }
            if (response is null)
            {
                _retryAfter[key] = DateTime.UtcNow.Add(_retryLifetime);
                return;
            }
            WriteCache(key, new CacheEntry(
                response.SyncedLyrics,
                response.PlainLyrics,
                DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                "LRCLIB"));
            _currentLines = SceneBridge.LoadLyrics(response.SyncedLyrics ?? "");
        }
        Updated?.Invoke();
    }

    private async Task<ApiResponse?> FetchExactAsync(
        QiyuMediaSession session,
        CancellationToken token)
    {
        var query = new List<string>
        {
            $"track_name={Uri.EscapeDataString(session.Title)}",
            $"artist_name={Uri.EscapeDataString(session.Artist)}"
        };
        if (!string.IsNullOrWhiteSpace(session.Album))
        {
            query.Add($"album_name={Uri.EscapeDataString(session.Album)}");
        }
        if (session.DurationMs > 0)
        {
            query.Add($"duration={session.DurationMs / 1000.0:F3}");
        }
        var uri = new Uri($"https://lrclib.net/api/get?{string.Join("&", query)}");
        if (!QiyuNetworkPolicy.IsAllowed(uri, QiyuNetworkPurpose.Lyrics)) return null;
        using var response = await _http.GetAsync(uri, token);
        if (!response.IsSuccessStatusCode ||
            !QiyuNetworkPolicy.IsAllowed(response.RequestMessage?.RequestUri, QiyuNetworkPurpose.Lyrics))
        {
            return null;
        }
        await using var stream = await response.Content.ReadAsStreamAsync(token);
        return await JsonSerializer.DeserializeAsync<ApiResponse>(stream, JsonOptions, token);
    }

    private async Task<ApiResponse?> FetchSearchAsync(
        QiyuMediaSession session,
        CancellationToken token)
    {
        var query = $"track_name={Uri.EscapeDataString(session.Title)}" +
                    $"&artist_name={Uri.EscapeDataString(session.Artist)}";
        var uri = new Uri($"https://lrclib.net/api/search?{query}");
        if (!QiyuNetworkPolicy.IsAllowed(uri, QiyuNetworkPurpose.Lyrics)) return null;
        using var response = await _http.GetAsync(uri, token);
        if (!response.IsSuccessStatusCode ||
            !QiyuNetworkPolicy.IsAllowed(response.RequestMessage?.RequestUri, QiyuNetworkPurpose.Lyrics))
        {
            return null;
        }
        await using var stream = await response.Content.ReadAsStreamAsync(token);
        var results = await JsonSerializer.DeserializeAsync<List<ApiResponse>>(
            stream,
            JsonOptions,
            token);
        if (results is null || results.Count == 0) return null;
        var duration = session.DurationMs / 1000.0;
        return results.MinBy(result => Math.Abs((result.Duration ?? 0) - duration));
    }

    private static string Digest(string key) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));

    private static CacheEntry? ReadCache(string key)
    {
        try
        {
            var digest = Digest(key);
            var result = LocalStorage.Request<CacheEntry>(LocalStorage.Root, new { op = "readLyrics", digest });
            if (result.Error is not null || result.Value is not null) return result.Value;
            var path = Path.Combine(LocalStorage.Root, "Cache", "Lyrics", digest + ".json");
            var legacy = JsonSerializer.Deserialize<CacheEntry>(File.ReadAllText(path), JsonOptions);
            return legacy is not null && WriteCache(key, legacy) ? legacy : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {
            return null;
        }
    }

    private static bool WriteCache(string key, CacheEntry entry)
    {
        try
        {
            return LocalStorage.Request<CacheEntry>(LocalStorage.Root,
                new { op = "putLyrics", digest = Digest(key), value = entry }).Error is null;
        }
        catch (Exception ex) when (ex is JsonException or InvalidDataException)
        {
            // An unavailable cache must not affect playback.
            return false;
        }
    }

    private static string KeyFor(QiyuMediaSession session) =>
        $"{session.Title}|{session.Artist}|{session.Album}|{Math.Round(session.DurationMs)}";

    public void Dispose()
    {
        _requestCts?.Cancel();
        _requestCts?.Dispose();
        _http.Dispose();
    }
}
