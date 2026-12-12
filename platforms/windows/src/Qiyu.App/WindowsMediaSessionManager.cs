using System.IO;
using System.Text.Json;
using System.Windows.Media.Imaging;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace Qiyu.Next;

internal sealed record QiyuMediaSession(
    string Id,
    string Source,
    string Title,
    string Artist,
    string Album,
    double DurationMs,
    double PositionMs,
    string State,
    bool CanPrevious,
    bool CanNext,
    string? ArtworkRef,
    double? SystemVolume = null,
    bool? SystemMuted = null,
    string? LyricLine = null,
    bool HasTimedLyrics = false)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);
}

internal enum QiyuMediaCommand
{
    Play,
    Pause,
    Toggle,
    Previous,
    Next,
    Seek
}

internal sealed class WindowsMediaSessionManager : IDisposable
{
    private GlobalSystemMediaTransportControlsSessionManager? _manager;
    private System.Threading.Timer? _timer;
    private int _refreshing;
    private string? _artworkKey;
    private BitmapImage? _artwork;
    private readonly LyricsService _lyrics = new();
    private readonly SystemAudioManager _systemAudio = new();
    private QiyuMediaSession? _lastSession;
    private BitmapImage? _lastArtwork;
    private bool _hasPublished;
    public event Action<QiyuMediaSession?, BitmapImage?>? Changed;

    public WindowsMediaSessionManager()
    {
        _lyrics.Updated += () => _ = RefreshAsync();
    }

    public void Start()
    {
        _timer = new System.Threading.Timer(
            _ => _ = RefreshAsync(),
            null,
            TimeSpan.Zero,
            TimeSpan.FromMilliseconds(750));
    }

    public async Task SendAsync(QiyuMediaCommand command, double positionMs = 0)
    {
        var session = await CurrentSessionAsync();
        if (session is null) return;
        switch (command)
        {
            case QiyuMediaCommand.Play:
                await session.TryPlayAsync();
                break;
            case QiyuMediaCommand.Pause:
                await session.TryPauseAsync();
                break;
            case QiyuMediaCommand.Toggle:
                await session.TryTogglePlayPauseAsync();
                break;
            case QiyuMediaCommand.Previous:
                await session.TrySkipPreviousAsync();
                break;
            case QiyuMediaCommand.Next:
                await session.TrySkipNextAsync();
                break;
            case QiyuMediaCommand.Seek:
                await session.TryChangePlaybackPositionAsync(
                    TimeSpan.FromMilliseconds(positionMs).Ticks);
                break;
        }
    }

    public void ToggleSystemMute()
    {
        _systemAudio.ToggleMute();
        _ = RefreshAsync();
    }

    public void AdjustSystemVolume(double delta)
    {
        if (_systemAudio.State() is not { } state) return;
        _systemAudio.SetVolume(state.Volume + delta);
        _ = RefreshAsync();
    }

    private async Task RefreshAsync()
    {
        if (Interlocked.Exchange(ref _refreshing, 1) == 1) return;
        try
        {
            var session = await CurrentSessionAsync();
            if (session is null)
            {
                _lyrics.Reset();
                Publish(null, null);
                return;
            }
            var properties = await session.TryGetMediaPropertiesAsync();
            if (string.IsNullOrWhiteSpace(properties.Title))
            {
                Publish(null, null);
                return;
            }
            var timeline = session.GetTimelineProperties();
            var playback = session.GetPlaybackInfo();
            var controls = playback.Controls;
            var source = FriendlySource(session.SourceAppUserModelId);
            var state = playback.PlaybackStatus switch
            {
                GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing => "playing",
                GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused => "paused",
                _ => "stopped"
            };
            var artworkRef = properties.Thumbnail is null ? null : "media-artwork-v1";
            var baseMedia = new QiyuMediaSession(
                session.SourceAppUserModelId,
                source,
                properties.Title,
                properties.Artist,
                properties.AlbumTitle,
                timeline.EndTime.TotalMilliseconds,
                timeline.Position.TotalMilliseconds,
                state,
                controls.IsPreviousEnabled,
                controls.IsNextEnabled,
               artworkRef,
               LyricLine: null);
            var audio = _systemAudio.State();
            var line = _lyrics.ActiveLine(baseMedia, out var hasTimedLyrics);
            var media = baseMedia with
            {
                SystemVolume = audio?.Volume,
                SystemMuted = audio?.Muted,
                LyricLine = line,
                HasTimedLyrics = hasTimedLyrics
            };
            var artworkKey = $"{properties.Title}\n{properties.Artist}";
            if (artworkKey != _artworkKey)
            {
                _artworkKey = artworkKey;
                _artwork = properties.Thumbnail is null
                    ? null
                    : await LoadThumbnailAsync(properties.Thumbnail);
            }
            Publish(media, _artwork);
        }
        catch
        {
            Publish(null, null);
        }
        finally
        {
            Volatile.Write(ref _refreshing, 0);
        }
    }

    private async Task<GlobalSystemMediaTransportControlsSession?> CurrentSessionAsync()
    {
        _manager ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
        var sessions = _manager.GetSessions();
        return sessions.FirstOrDefault(session =>
                   session.GetPlaybackInfo().PlaybackStatus ==
                   GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
               ?? _manager.GetCurrentSession();
    }

    private static async Task<BitmapImage?> LoadThumbnailAsync(
        IRandomAccessStreamReference reference)
    {
        try
        {
            using var stream = await reference.OpenReadAsync();
            if (stream.Size == 0 || stream.Size > 10 * 1024 * 1024) return null;
            using var reader = new DataReader(stream);
            await reader.LoadAsync((uint)stream.Size);
            var bytes = new byte[(int)stream.Size];
            reader.ReadBytes(bytes);
            using var memory = new MemoryStream(bytes);
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.StreamSource = memory;
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch
        {
            return null;
        }
    }

    private static string FriendlySource(string id)
    {
        var value = id.ToLowerInvariant();
        if (value.Contains("spotify")) return "Spotify";
        if (value.Contains("applemusic")) return "Apple Music";
        if (value.Contains("qqmusic")) return "QQ 音乐";
        if (value.Contains("netease") || value.Contains("cloudmusic")) return "网易云音乐";
        if (value.Contains("kugou")) return "酷狗音乐";
        if (value.Contains("kuwo")) return "酷我音乐";
        if (value.Contains("soda")) return "汽水音乐";
        return id;
    }

    private void Publish(QiyuMediaSession? session, BitmapImage? artwork)
    {
        if (_hasPublished &&
            Equals(session, _lastSession) &&
            ReferenceEquals(artwork, _lastArtwork))
        {
            return;
        }
        _hasPublished = true;
        _lastSession = session;
        _lastArtwork = artwork;
        Changed?.Invoke(session, artwork);
    }

    public void Dispose()
    {
        _timer?.Dispose();
        _timer = null;
        _manager = null;
        _lyrics.Dispose();
    }
}
