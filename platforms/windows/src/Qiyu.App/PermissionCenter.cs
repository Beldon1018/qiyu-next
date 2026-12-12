using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using Windows.ApplicationModel.Appointments;
using Windows.UI.Notifications.Management;

namespace Qiyu.Next;

internal enum QiyuPermissionKind
{
    Accessibility,
    ChatNotifications,
    ReminderNotifications,
    Calendar,
    ScreenRecording,
    MailCredentials
}

internal enum QiyuPermissionStatus : uint
{
    NotDetermined = 0,
    Authorized = 1,
    Denied = 2,
    Restricted = 3
}

internal enum QiyuPermissionAction : uint
{
    None = 0,
    Request = 1,
    OpenSettings = 2
}

internal sealed record QiyuPermissionRow(
    QiyuPermissionKind Kind,
    QiyuPermissionStatus Status,
    bool RequestAttempted,
    bool CanRequest,
    QiyuPermissionAction Action);

internal interface IQiyuPermissionStateStore
{
    bool WasAttempted(QiyuPermissionKind kind);
    void MarkAttempted(QiyuPermissionKind kind);
    QiyuPermissionStatus? LastStatus(QiyuPermissionKind kind);
    void RememberStatus(QiyuPermissionKind kind, QiyuPermissionStatus status);
}

internal sealed class WindowsPermissionStateStore : IQiyuPermissionStateStore
{
    private sealed record Persisted(
        HashSet<string> Attempted,
        Dictionary<string, uint> Statuses);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };
    private readonly object _gate = new();
    private readonly string _path = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "QiyuNext",
        "permissions.json");
    private Persisted _data;

    public WindowsPermissionStateStore()
    {
        _data = Load();
    }

    public bool WasAttempted(QiyuPermissionKind kind)
    {
        lock (_gate) return _data.Attempted.Contains(kind.ToString());
    }

    public void MarkAttempted(QiyuPermissionKind kind)
    {
        lock (_gate)
        {
            _data.Attempted.Add(kind.ToString());
            Save();
        }
    }

    public QiyuPermissionStatus? LastStatus(QiyuPermissionKind kind)
    {
        lock (_gate)
        {
            return _data.Statuses.TryGetValue(kind.ToString(), out var value) &&
                   Enum.IsDefined(typeof(QiyuPermissionStatus), value)
                ? (QiyuPermissionStatus)value
                : null;
        }
    }

    public void RememberStatus(QiyuPermissionKind kind, QiyuPermissionStatus status)
    {
        lock (_gate)
        {
            _data.Statuses[kind.ToString()] = (uint)status;
            Save();
        }
    }

    private Persisted Load()
    {
        try
        {
            var value = JsonSerializer.Deserialize<Persisted>(File.ReadAllText(_path), JsonOptions);
            if (value is not null) return value;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }
        return new Persisted(new HashSet<string>(), new Dictionary<string, uint>());
    }

    private void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            var temporary = _path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(_data, JsonOptions));
            File.Move(temporary, _path, true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Permission state is best-effort. In-memory state still prevents loops.
        }
    }
}

internal sealed class MemoryPermissionStateStore : IQiyuPermissionStateStore
{
    private readonly HashSet<QiyuPermissionKind> _attempted = new();
    private readonly Dictionary<QiyuPermissionKind, QiyuPermissionStatus> _statuses = new();

    public bool WasAttempted(QiyuPermissionKind kind) => _attempted.Contains(kind);

    public void MarkAttempted(QiyuPermissionKind kind) => _attempted.Add(kind);

    public QiyuPermissionStatus? LastStatus(QiyuPermissionKind kind) =>
        _statuses.TryGetValue(kind, out var value) ? value : null;

    public void RememberStatus(QiyuPermissionKind kind, QiyuPermissionStatus status) =>
        _statuses[kind] = status;
}

internal interface IQiyuPermissionProbe
{
    Task<QiyuPermissionStatus> StatusAsync(QiyuPermissionKind kind);
    bool CanRequest(QiyuPermissionKind kind);
    Task<QiyuPermissionStatus> RequestAsync(QiyuPermissionKind kind);
    void OpenSettings(QiyuPermissionKind kind);
}

internal sealed class WindowsPermissionProbe : IQiyuPermissionProbe
{
    public Task<QiyuPermissionStatus> StatusAsync(QiyuPermissionKind kind)
    {
        try
        {
            var status = kind switch
            {
                QiyuPermissionKind.Accessibility => QiyuPermissionStatus.Authorized,
                QiyuPermissionKind.ChatNotifications => MapAccess(
                    UserNotificationListener.Current.GetAccessStatus()),
                QiyuPermissionKind.ReminderNotifications => QiyuPermissionStatus.Authorized,
                QiyuPermissionKind.Calendar => QiyuPermissionStatus.NotDetermined,
                QiyuPermissionKind.ScreenRecording => QiyuPermissionStatus.Authorized,
                QiyuPermissionKind.MailCredentials => MailStatus(),
                _ => QiyuPermissionStatus.Restricted
            };
            return Task.FromResult(status);
        }
        catch
        {
            return Task.FromResult(QiyuPermissionStatus.Restricted);
        }
    }

    public bool CanRequest(QiyuPermissionKind kind) => kind switch
    {
        QiyuPermissionKind.ChatNotifications => true,
        QiyuPermissionKind.Calendar => true,
        QiyuPermissionKind.MailCredentials => true,
        _ => false
    };

    public async Task<QiyuPermissionStatus> RequestAsync(QiyuPermissionKind kind)
    {
        try
        {
            switch (kind)
            {
                case QiyuPermissionKind.ChatNotifications:
                    return MapAccess(await UserNotificationListener.Current.RequestAccessAsync());
                case QiyuPermissionKind.Calendar:
                    var store = await AppointmentManager.RequestStoreAsync(
                        AppointmentStoreAccessType.AllCalendarsReadOnly);
                    return store is null
                        ? QiyuPermissionStatus.Denied
                        : QiyuPermissionStatus.Authorized;
                case QiyuPermissionKind.MailCredentials:
                    return MailStatus();
                default:
                    return await StatusAsync(kind);
            }
        }
        catch
        {
            return QiyuPermissionStatus.Denied;
        }
    }

    public void OpenSettings(QiyuPermissionKind kind)
    {
        var uri = kind switch
        {
            QiyuPermissionKind.Accessibility => "ms-settings:easeofaccess",
            QiyuPermissionKind.ChatNotifications => "ms-settings:privacy-notifications",
            QiyuPermissionKind.ReminderNotifications => "ms-settings:notifications",
            QiyuPermissionKind.Calendar => "ms-settings:privacy-calendar",
            QiyuPermissionKind.ScreenRecording => "ms-settings:privacy",
            _ => null
        };
        if (uri is null) return;
        try
        {
            Process.Start(new ProcessStartInfo { FileName = uri, UseShellExecute = true });
        }
        catch
        {
            // Settings is optional. The permission list still shows the state.
        }
    }

    private static QiyuPermissionStatus MailStatus()
    {
        var account = QiyuSettingsStore.MailAccount;
        if (!account.IsConfigured) return QiyuPermissionStatus.NotDetermined;
        return string.IsNullOrEmpty(WindowsMailCredentialStore.LoadPassword(account.CredentialAccount))
            ? QiyuPermissionStatus.Denied
            : QiyuPermissionStatus.Authorized;
    }

    private static QiyuPermissionStatus MapAccess(
        UserNotificationListenerAccessStatus status) => status switch
    {
        UserNotificationListenerAccessStatus.Allowed => QiyuPermissionStatus.Authorized,
        UserNotificationListenerAccessStatus.Denied => QiyuPermissionStatus.Denied,
        UserNotificationListenerAccessStatus.Unspecified => QiyuPermissionStatus.NotDetermined,
        _ => QiyuPermissionStatus.Restricted
    };
}

internal sealed class QiyuPermissionCenter
{
    private static readonly Lazy<QiyuPermissionCenter> SharedCenter = new(() =>
    {
        var store = new WindowsPermissionStateStore();
        return new QiyuPermissionCenter(new WindowsPermissionProbe(), store);
    });

    public static QiyuPermissionCenter Shared => SharedCenter.Value;

    private readonly IQiyuPermissionProbe _probe;
    private readonly IQiyuPermissionStateStore _state;

    internal QiyuPermissionCenter(
        IQiyuPermissionProbe probe,
        IQiyuPermissionStateStore state)
    {
        _probe = probe;
        _state = state;
    }

    public bool WasAttempted(QiyuPermissionKind kind) => _state.WasAttempted(kind);

    public void RememberStatus(QiyuPermissionKind kind, QiyuPermissionStatus status) =>
        _state.RememberStatus(kind, status);

    public async Task<IReadOnlyList<QiyuPermissionRow>> GetRowsAsync()
    {
        var rows = await Task.WhenAll(
            Enum.GetValues<QiyuPermissionKind>().Select(kind => RowAsync(kind)));
        return rows;
    }

    public async Task<QiyuPermissionAction> ActionAsync(
        QiyuPermissionKind kind,
        bool userInitiated)
    {
        var row = await RowAsync(kind, userInitiated);
        return row.Action;
    }

    public async Task<QiyuPermissionStatus> StatusAsync(QiyuPermissionKind kind)
    {
        var row = await RowAsync(kind, false);
        return row.Status;
    }

    /// Only invokes a request. Denied or Restricted states are surfaced in the
    /// permission window and never cause System Settings to open automatically.
    public async Task<QiyuPermissionStatus> RequestIfNeededAsync(QiyuPermissionKind kind)
    {
        var row = await RowAsync(kind, true);
        if (row.Action != QiyuPermissionAction.Request) return row.Status;
        return await PerformAsync(kind);
    }

    public async Task<QiyuPermissionStatus> PerformAsync(QiyuPermissionKind kind)
    {
        if (kind == QiyuPermissionKind.MailCredentials)
        {
            return await StatusAsync(kind);
        }
        var row = await RowAsync(kind, true);
        switch (row.Action)
        {
            case QiyuPermissionAction.Request:
                _state.MarkAttempted(kind);
                var status = await _probe.RequestAsync(kind);
                _state.RememberStatus(kind, status);
                return status;
            case QiyuPermissionAction.OpenSettings:
                _probe.OpenSettings(kind);
                return row.Status;
            default:
                return row.Status;
        }
    }

    public void OpenSettings(QiyuPermissionKind kind)
    {
        if (kind == QiyuPermissionKind.MailCredentials) return;
        _state.MarkAttempted(kind);
        _probe.OpenSettings(kind);
    }

    private async Task<QiyuPermissionRow> RowAsync(
        QiyuPermissionKind kind,
        bool userInitiated = true)
    {
        var raw = await _probe.StatusAsync(kind);
        var remembered = _state.LastStatus(kind);
        var status = raw == QiyuPermissionStatus.NotDetermined && remembered is { } value
            ? value
            : raw;
        var attempted = _state.WasAttempted(kind);
        var canRequest = _probe.CanRequest(kind);
        return new QiyuPermissionRow(
            kind,
            status,
            attempted,
            canRequest,
            SharedAction(status, attempted, canRequest, userInitiated));
    }

    private static QiyuPermissionAction SharedAction(
        QiyuPermissionStatus status,
        bool attempted,
        bool canRequest,
        bool userInitiated)
    {
        var value = qiyu_permission_action(
            (uint)status,
            attempted ? 1u : 0u,
            canRequest ? 1u : 0u,
            userInitiated ? 1u : 0u);
        return Enum.IsDefined(typeof(QiyuPermissionAction), value)
            ? (QiyuPermissionAction)value
            : QiyuPermissionAction.None;
    }

    [DllImport("qiyu_ffi", CallingConvention = CallingConvention.Cdecl)]
    private static extern uint qiyu_permission_action(
        uint status,
        uint requestAttempted,
        uint canRequest,
        uint userInitiated);

    internal static bool SmokeTest()
    {
        var probe = new MockPermissionProbe();
        var state = new MemoryPermissionStateStore();
        var center = new QiyuPermissionCenter(probe, state);
        var startup = center.ActionAsync(QiyuPermissionKind.Accessibility, false).GetAwaiter().GetResult();
        if (startup != QiyuPermissionAction.None) return false;
        var explicitAction = center.ActionAsync(QiyuPermissionKind.Accessibility, true)
            .GetAwaiter().GetResult();
        if (explicitAction != QiyuPermissionAction.Request) return false;
        var first = center.PerformAsync(QiyuPermissionKind.Accessibility).GetAwaiter().GetResult();
        if (first != QiyuPermissionStatus.Denied || probe.RequestCount != 1) return false;
        var second = center.PerformAsync(QiyuPermissionKind.Accessibility).GetAwaiter().GetResult();
        if (second != QiyuPermissionStatus.Denied || probe.OpenSettingsCount != 1) return false;
        probe.Statuses[QiyuPermissionKind.Calendar] = QiyuPermissionStatus.Restricted;
        var restricted = center.ActionAsync(QiyuPermissionKind.Calendar, true)
            .GetAwaiter().GetResult();
        return restricted == QiyuPermissionAction.None;
    }
}

internal sealed class MockPermissionProbe : IQiyuPermissionProbe
{
    public Dictionary<QiyuPermissionKind, QiyuPermissionStatus> Statuses { get; } = new();
    public int RequestCount { get; private set; }
    public int OpenSettingsCount { get; private set; }

    public Task<QiyuPermissionStatus> StatusAsync(QiyuPermissionKind kind) =>
        Task.FromResult(Statuses.GetValueOrDefault(kind, QiyuPermissionStatus.NotDetermined));

    public bool CanRequest(QiyuPermissionKind kind) =>
        kind != QiyuPermissionKind.ChatNotifications;

    public Task<QiyuPermissionStatus> RequestAsync(QiyuPermissionKind kind)
    {
        RequestCount++;
        Statuses[kind] = QiyuPermissionStatus.Denied;
        return Task.FromResult(QiyuPermissionStatus.Denied);
    }

    public void OpenSettings(QiyuPermissionKind kind) => OpenSettingsCount++;
}
