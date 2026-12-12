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
    private readonly HttpClient _http = new();
    private readonly string _cacheDirectory;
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
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        _cacheDirectory = Path.Combine(local, "QiyuNext", "Cache", "Lyrics");
        Directory.CreateDirectory(_cacheDirectory);
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("QiyuNext/0.1 (LRCLIB lyrics adapter)");
    }

    public string? ActiveLine(QiyuMediaSession session)
    {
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
        using var response = await _http.GetAsync(
            $"https://lrclib.net/api/get?{string.Join("&", query)}",
            token);
        if (!response.IsSuccessStatusCode) return null;
        await using var stream = await response.Content.ReadAsStreamAsync(token);
        return await JsonSerializer.DeserializeAsync<ApiResponse>(stream, JsonOptions, token);
    }

    private async Task<ApiResponse?> FetchSearchAsync(
        QiyuMediaSession session,
        CancellationToken token)
    {
        var query = $"track_name={Uri.EscapeDataString(session.Title)}" +
                    $"&artist_name={Uri.EscapeDataString(session.Artist)}";
        using var response = await _http.GetAsync(
            $"https://lrclib.net/api/search?{query}",
            token);
        if (!response.IsSuccessStatusCode) return null;
        await using var stream = await response.Content.ReadAsStreamAsync(token);
        var results = await JsonSerializer.DeserializeAsync<List<ApiResponse>>(
            stream,
            JsonOptions,
            token);
        if (results is null || results.Count == 0) return null;
        var duration = session.DurationMs / 1000.0;
        return results.MinBy(result => Math.Abs((result.Duration ?? 0) - duration));
    }

    private string CachePath(string key)
    {
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
        return Path.Combine(_cacheDirectory, $"{hash}.json");
    }

    private CacheEntry? ReadCache(string key)
    {
        try
        {
            var path = CachePath(key);
            return File.Exists(path)
                ? JsonSerializer.Deserialize<CacheEntry>(File.ReadAllText(path), JsonOptions)
                : null;
        }
        catch
        {
            return null;
        }
    }

    private void WriteCache(string key, CacheEntry entry)
    {
        try
        {
            File.WriteAllText(
                CachePath(key),
                JsonSerializer.Serialize(entry, JsonOptions));
        }
        catch
        {
            // Lyrics are optional; cache failures must not affect playback.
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
