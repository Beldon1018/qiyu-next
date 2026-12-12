using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

namespace Qiyu.Next;

internal enum QiyuNotificationPriority
{
    Low,
    Normal,
    High
}

internal enum QiyuNotificationPreviewMode
{
    Full,
    TitleOnly,
    Hidden
}

internal sealed record QiyuNotificationSettings(
    bool Enabled,
    QiyuNotificationPreviewMode PreviewMode,
    bool DoNotDisturb);

internal sealed record QiyuNotificationItem(
    string Id,
    string SourceId,
    string AppName,
    string Title,
    string Body,
    double ReceivedAtMs,
    QiyuNotificationPriority Priority,
    bool HasAppIcon);

internal sealed record QiyuNotificationSnapshot(
    List<QiyuNotificationItem> Items,
    QiyuNotificationPreviewMode PreviewMode,
    bool DoNotDisturb)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);
}

internal sealed class WindowsNotificationManager : IDisposable
{
    private sealed record AppDefinition(
        string AppName,
        QiyuNotificationPriority Priority);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly string _queuePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "QiyuNext",
        "notifications.json");
    private UserNotificationListener? _listener;
    private System.Threading.Timer? _timer;
    private int _refreshing;
    private int _starting;
    private bool _accessRequested;
    private List<QiyuNotificationItem> _queue = new();
    private readonly Dictionary<string, uint> _nativeIds = new();
    private QiyuNotificationSnapshot? _lastPublished;

    public event Action<QiyuNotificationSnapshot?>? Changed;

    public async Task StartAsync(bool requestAccess)
    {
        if (!QiyuSettingsStore.NotificationSettings.Enabled) return;
        if (Interlocked.Exchange(ref _starting, 1) == 1) return;
        try
        {
            _queue = LoadQueue();
            _listener = UserNotificationListener.Current;
            var access = _listener.GetAccessStatus();
            if (access == UserNotificationListenerAccessStatus.Unspecified &&
                requestAccess &&
                !_accessRequested)
            {
                _accessRequested = true;
                access = await _listener.RequestAccessAsync();
            }
            if (access != UserNotificationListenerAccessStatus.Allowed)
            {
                Publish(null);
                return;
            }
            _timer = new System.Threading.Timer(
                _ => _ = PollAsync(),
                null,
                TimeSpan.Zero,
                TimeSpan.FromSeconds(2));
        }
        catch
        {
            Publish(null);
        }
        finally
        {
            Volatile.Write(ref _starting, 0);
        }
    }

    public void DismissLatest()
    {
        var item = VisibleItems().FirstOrDefault();
        if (item is null) return;
        _queue.RemoveAll(candidate => candidate.Id == item.Id);
        if (_nativeIds.Remove(item.Id, out var nativeId))
        {
            _listener?.RemoveNotification(nativeId);
        }
        Persist();
        Publish(VisibleSnapshot());
    }

    public void ClearAll()
    {
        _queue.Clear();
        _nativeIds.Clear();
        Persist();
        Publish(null);
    }

    public void OpenLatest()
    {
        var item = VisibleItems().FirstOrDefault();
        if (item is null) return;
        DismissLatest();
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"shell:AppsFolder\\{item.SourceId}",
                UseShellExecute = true
            });
        }
        catch
        {
            // The notification can still be dismissed when an app has no launch URI.
        }
    }

    public void PublishSettingsChanged(bool userInitiated)
    {
        var settings = QiyuSettingsStore.NotificationSettings;
        if (!settings.Enabled)
        {
            _timer?.Dispose();
            _timer = null;
            Publish(null);
            return;
        }
        if (_timer is null)
        {
            _ = StartAsync(requestAccess: userInitiated);
            return;
        }
        Publish(VisibleSnapshot());
    }

    private async Task PollAsync()
    {
        if (Interlocked.Exchange(ref _refreshing, 1) == 1) return;
        try
        {
            if (_listener is null ||
                _listener.GetAccessStatus() != UserNotificationListenerAccessStatus.Allowed)
            {
                Publish(null);
                return;
            }
            var notifications = await _listener.GetNotificationsAsync(NotificationKinds.Toast);
            foreach (var notification in notifications)
            {
                var appName = notification.AppInfo.DisplayInfo.DisplayName ?? "";
                var appId = notification.AppInfo.AppUserModelId ?? appName;
                if (Definition(appName, appId) is not { } definition) continue;
                var binding = notification.Notification.Visual.GetBinding(
                    KnownNotificationBindings.ToastGeneric);
                var text = binding?.GetTextElements()
                    ?.Select(element => element.Text)
                    ?? Array.Empty<string>();
                var title = text.FirstOrDefault()?.Trim() ?? "";
                var body = string.Join(" ", text.Skip(1).Where(value => !string.IsNullOrWhiteSpace(value))).Trim();
                if (title.Length == 0 && body.Length == 0) continue;
                var id = $"windows:{appId}:{notification.Id}";
                _nativeIds[id] = notification.Id;
                var item = new QiyuNotificationItem(
                    id,
                    appId,
                    definition.AppName,
                    title,
                    body,
                    notification.CreationTime.ToUnixTimeMilliseconds(),
                    definition.Priority,
                    false);
                _queue.RemoveAll(candidate => candidate.Id == id);
                _queue.Insert(0, item);
            }
            _queue = Normalize(_queue);
            Persist();
            Publish(VisibleSnapshot());
        }
        catch
        {
            Publish(null);
        }
        finally
        {
            Volatile.Write(ref _refreshing, 0);
        }
    }

    private QiyuNotificationSnapshot? VisibleSnapshot()
    {
        var items = VisibleItems().ToList();
        if (items.Count == 0) return null;
        var settings = QiyuSettingsStore.NotificationSettings;
        return new QiyuNotificationSnapshot(
            items,
            settings.PreviewMode,
            settings.DoNotDisturb);
    }

    private IEnumerable<QiyuNotificationItem> VisibleItems()
    {
        var settings = QiyuSettingsStore.NotificationSettings;
        return Normalize(_queue).Where(item =>
            !settings.DoNotDisturb || item.Priority == QiyuNotificationPriority.High);
    }

    private void Publish(QiyuNotificationSnapshot? snapshot)
    {
        if (Equals(snapshot, _lastPublished)) return;
        _lastPublished = snapshot;
        Changed?.Invoke(snapshot);
    }

    private static AppDefinition? Definition(string appName, string appId)
    {
        var value = $"{appName} {appId}".ToLowerInvariant();
        if (value.Contains("企业微信") || value.Contains("wework") || value.Contains("wecom"))
        {
            return new AppDefinition("企业微信", QiyuNotificationPriority.High);
        }
        if (value.Contains("微信") || value.Contains("wechat") || value.Contains("weixin"))
        {
            return new AppDefinition("微信", QiyuNotificationPriority.High);
        }
        if (value.Contains("qq"))
        {
            return new AppDefinition("QQ", QiyuNotificationPriority.Normal);
        }
        return null;
    }

    private static List<QiyuNotificationItem> Normalize(IEnumerable<QiyuNotificationItem> items)
    {
        return items
            .GroupBy(item => item.Id)
            .Select(group => group.First())
            .OrderByDescending(item => item.Priority)
            .ThenByDescending(item => item.ReceivedAtMs)
            .Take(20)
            .ToList();
    }

    private void Persist()
    {
        try
        {
            var directory = Path.GetDirectoryName(_queuePath);
            if (directory is not null) Directory.CreateDirectory(directory);
            File.WriteAllText(_queuePath, JsonSerializer.Serialize(_queue, JsonOptions));
        }
        catch
        {
            // Notifications are best-effort and must never affect playback.
        }
    }

    private List<QiyuNotificationItem> LoadQueue()
    {
        try
        {
            return File.Exists(_queuePath)
                ? Normalize(JsonSerializer.Deserialize<List<QiyuNotificationItem>>(
                    File.ReadAllText(_queuePath),
                    JsonOptions) ?? new List<QiyuNotificationItem>())
                : new List<QiyuNotificationItem>();
        }
        catch
        {
            return new List<QiyuNotificationItem>();
        }
    }

    public void Dispose()
    {
        _timer?.Dispose();
        _timer = null;
        _listener = null;
    }
}
