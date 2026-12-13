using System.Text.Json;
using System.Text.Json.Serialization;

namespace Qiyu.Next;

internal sealed record QiyuMailAccountSettings(
    string Host,
    ushort Port,
    string Username,
    string Mailbox)
{
    public static QiyuMailAccountSettings Empty => new("", 993, "", "INBOX");

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(Host) && Port > 0 &&
        !string.IsNullOrWhiteSpace(Username) && !string.IsNullOrWhiteSpace(Mailbox);

    public string CredentialAccount => $"{Host.Trim()}|{Username.Trim()}";
}

internal enum QiyuMailState
{
    Disabled,
    NeedsSetup,
    Loading,
    Ready,
    Error
}

internal sealed record QiyuMailMessage(
    string Id,
    string From,
    string Subject,
    string Snippet,
    string ReceivedLabel,
    bool Unread,
    string? VerificationCode);

internal sealed record QiyuMailSnapshot(
    QiyuMailState State,
    string AccountLabel,
    List<QiyuMailMessage> Messages,
    string? VerificationCode,
    string? Error)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    public static QiyuMailSnapshot Disabled => new(
        QiyuMailState.Disabled,
        "",
        new List<QiyuMailMessage>(),
        null,
        null);

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);
}

internal sealed record QiyuMailFetchResult(
    string AccountLabel,
    List<QiyuMailMessage> Messages,
    string? VerificationCode);

internal sealed record QiyuMailFetchResponse(
    QiyuMailFetchResult? Result,
    string? Error);

internal sealed record QiyuMailFetchConfig(
    string Host,
    ushort Port,
    string Username,
    string Password,
    string? OAuthAccessToken,
    string Mailbox,
    int Limit);

internal sealed class WindowsMailManager : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    private System.Windows.Threading.DispatcherTimer? _timer;
    private bool _moduleEnabled;
    private bool _fetching;
    private int _generation;
    private QiyuMailSnapshot _published = QiyuMailSnapshot.Disabled;
    private string? _lastNotifiedCode;

    public event Action<QiyuMailSnapshot>? Changed;
    public event Action<string, string>? Reminder;

    public string? CurrentCode => _published.VerificationCode;

    public void Start()
    {
        StopTimer();
        _ = RefreshAsync(force: true);
        _timer = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromMinutes(2)
        };
        _timer.Tick += (_, _) => _ = RefreshAsync(force: false);
        _timer.Start();
    }

    public void SetModuleEnabled(bool enabled)
    {
        if (_moduleEnabled == enabled) return;
        _moduleEnabled = enabled;
        if (enabled)
        {
            Start();
        }
        else
        {
            StopTimer();
            _generation++;
            _fetching = false;
            Publish(QiyuMailSnapshot.Disabled);
        }
    }

    public void SettingsChanged()
    {
        _lastNotifiedCode = null;
        if (_moduleEnabled)
        {
            _ = RefreshAsync(force: true);
        }
        else
        {
            Publish(QiyuMailSnapshot.Disabled);
        }
    }

    public async Task<string?> TestConnectionAsync(
        QiyuMailAccountSettings settings,
        string password)
    {
        var configJson = BuildConfigJson(settings, password, 1);
        if (configJson is null) return "Unable to encode the mail account.";
        try
        {
            var response = await Task.Run(() => SceneBridge.MailFetch(configJson));
            return response?.Error;
        }
        catch (Exception error)
        {
            return error.Message;
        }
    }

    public void Refresh(bool force)
    {
        _ = RefreshAsync(force);
    }

    private async Task RefreshAsync(bool force)
    {
        if (!_moduleEnabled)
        {
            Publish(QiyuMailSnapshot.Disabled);
            return;
        }
        if (!force && _fetching) return;
        var settings = QiyuSettingsStore.MailAccount;
        var password = settings.IsConfigured
            ? WindowsMailCredentialStore.LoadPassword(settings.CredentialAccount)
            : null;
        var oauthToken = OAuthToken();
        if (!settings.IsConfigured ||
            (string.IsNullOrEmpty(password) && string.IsNullOrEmpty(oauthToken)))
        {
            Publish(new QiyuMailSnapshot(
                QiyuMailState.NeedsSetup,
                settings.Username,
                new List<QiyuMailMessage>(),
                null,
                null));
            return;
        }
        var configJson = BuildConfigJson(settings, password, 5);
        if (configJson is null)
        {
            PublishError("Unable to encode the mail account.");
            return;
        }
        _fetching = true;
        _generation++;
        var generation = _generation;
        Publish(new QiyuMailSnapshot(
            QiyuMailState.Loading,
            settings.Username,
            _published.Messages,
            _published.VerificationCode,
            null));
        QiyuMailFetchResponse? response;
        try
        {
            response = await Task.Run(() => SceneBridge.MailFetch(configJson));
        }
        catch (Exception error)
        {
            if (generation == _generation) PublishError(error.Message);
            return;
        }
        if (generation != _generation) return;
        _fetching = false;
        if (response is null)
        {
            PublishError("Mail bridge returned no response.");
            return;
        }
        if (!string.IsNullOrWhiteSpace(response.Error))
        {
            PublishError(response.Error);
            return;
        }
        if (response.Result is not { } result)
        {
            PublishError("Mail returned no result.");
            return;
        }
        Publish(new QiyuMailSnapshot(
            QiyuMailState.Ready,
            result.AccountLabel,
            result.Messages,
            result.VerificationCode,
            null));
        if (!string.IsNullOrWhiteSpace(result.VerificationCode) &&
            result.VerificationCode != _lastNotifiedCode)
        {
            _lastNotifiedCode = result.VerificationCode;
            Reminder?.Invoke(
                L10n.T("Verification code"),
                $"{L10n.T("Mail verification code")} {result.VerificationCode}");
        }
    }

    private void PublishError(string message)
    {
        _fetching = false;
        Publish(new QiyuMailSnapshot(
            QiyuMailState.Error,
            _published.AccountLabel,
            new List<QiyuMailMessage>(),
            null,
            message));
    }

    private void Publish(QiyuMailSnapshot snapshot)
    {
        if (SnapshotsEqual(snapshot, _published)) return;
        _published = snapshot;
        Changed?.Invoke(snapshot);
    }

    private static bool SnapshotsEqual(QiyuMailSnapshot current, QiyuMailSnapshot previous)
    {
        return current.State == previous.State &&
            current.AccountLabel == previous.AccountLabel &&
            current.VerificationCode == previous.VerificationCode &&
            current.Error == previous.Error &&
            current.Messages.SequenceEqual(previous.Messages);
    }

    private static string? BuildConfigJson(
        QiyuMailAccountSettings settings,
        string? password,
        int limit)
    {
        try
        {
            return JsonSerializer.Serialize(new QiyuMailFetchConfig(
                settings.Host.Trim(),
                settings.Port,
                settings.Username.Trim(),
                password ?? "",
                OAuthToken(),
                settings.Mailbox.Trim(),
                limit), JsonOptions);
        }
        catch
        {
            return null;
        }
    }

    private static string? OAuthToken()
    {
        var value = Environment.GetEnvironmentVariable("QIYU_MAIL_OAUTH_TOKEN")?.Trim();
        return string.IsNullOrEmpty(value) ? null : value;
    }

    private void StopTimer()
    {
        _timer?.Stop();
        _timer = null;
    }

    public void Dispose()
    {
        _moduleEnabled = false;
        StopTimer();
        _generation++;
    }
}
