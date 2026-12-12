using System.Globalization;
using System.IO;
using System.Text.Json;

namespace Qiyu.Next;

internal sealed record QiyuProductivityTask(
    string Id,
    string Title,
    double? DueAtMs,
    string DueLabel,
    bool Completed,
    bool Reminded);

internal sealed record QiyuProductivityFocus(
    string Phase,
    ulong RemainingSeconds,
    ulong TotalSeconds);

internal sealed record QiyuProductivitySnapshot(
    List<QiyuProductivityTask> Tasks,
    QiyuProductivityFocus Focus)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);
}

internal sealed class WindowsProductivityManager : IDisposable
{
    private sealed class PersistedState
    {
        public List<PersistedTask> Tasks { get; set; } = new();
        public string FocusPhase { get; set; } = "idle";
        public string? FocusPausedFrom { get; set; }
        public double FocusRemainingSeconds { get; set; } = 25 * 60;
        public double FocusTotalSeconds { get; set; } = 25 * 60;
        public double? FocusEndsAt { get; set; }
        public bool WaterEnabled { get; set; }
        public bool StandEnabled { get; set; }
        public double LastWaterAt { get; set; } = NowSeconds;
        public double LastStandAt { get; set; } = NowSeconds;
    }

    private sealed class PersistedTask
    {
        public string Id { get; set; } = "";
        public string Title { get; set; } = "";
        public double? DueAt { get; set; }
        public bool Completed { get; set; }
        public bool Reminded { get; set; }
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    private readonly string _path = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "QiyuNext",
        "productivity.json");
    private readonly double _workSeconds;
    private readonly double _breakSeconds;
    private readonly double _waterInterval;
    private readonly double _standInterval;
    private PersistedState _state = new();
    private QiyuProductivitySnapshot? _lastPublished;
    private System.Windows.Threading.DispatcherTimer? _timer;

    public event Action<QiyuProductivitySnapshot>? Changed;
    public event Action<string, string>? Reminder;

    public WindowsProductivityManager()
    {
        _workSeconds = PositiveSeconds("QIYU_FOCUS_WORK_SECONDS", 25 * 60);
        _breakSeconds = PositiveSeconds("QIYU_FOCUS_BREAK_SECONDS", 5 * 60);
        _waterInterval = PositiveSeconds("QIYU_WATER_INTERVAL_SECONDS", 60 * 60);
        _standInterval = PositiveSeconds("QIYU_STAND_INTERVAL_SECONDS", 45 * 60);
        Load();
        _state.WaterEnabled = QiyuSettingsStore.WaterRemindersEnabled;
        _state.StandEnabled = QiyuSettingsStore.StandRemindersEnabled;
        if (_state.FocusPhase == "idle")
        {
            _state.FocusRemainingSeconds = _workSeconds;
            _state.FocusTotalSeconds = _workSeconds;
        }
    }

    public void Start()
    {
        Stop();
        Refresh();
        _timer = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _timer.Tick += (_, _) => Refresh();
        _timer.Start();
    }

    public void Stop()
    {
        _timer?.Stop();
        _timer = null;
    }

    public void SettingsChanged()
    {
        var now = NowSeconds;
        if (QiyuSettingsStore.WaterRemindersEnabled && !_state.WaterEnabled)
        {
            _state.LastWaterAt = now;
        }
        if (QiyuSettingsStore.StandRemindersEnabled && !_state.StandEnabled)
        {
            _state.LastStandAt = now;
        }
        _state.WaterEnabled = QiyuSettingsStore.WaterRemindersEnabled;
        _state.StandEnabled = QiyuSettingsStore.StandRemindersEnabled;
        Persist();
        Publish();
    }

    public void AddTask(string title, DateTimeOffset? dueAt)
    {
        var value = title.Trim();
        if (value.Length == 0) return;
        _state.Tasks.Insert(0, new PersistedTask
        {
            Id = Guid.NewGuid().ToString(),
            Title = value.Length > 120 ? value[..120] : value,
            DueAt = dueAt?.ToUnixTimeMilliseconds() / 1000.0,
            Completed = false,
            Reminded = false
        });
        Persist();
        Publish();
    }

    public void ToggleTask(string id)
    {
        var task = _state.Tasks.FirstOrDefault(item => item.Id == id);
        if (task is null) return;
        task.Completed = !task.Completed;
        task.Reminded = false;
        Persist();
        Publish();
    }

    public void DeleteTask(string id)
    {
        _state.Tasks.RemoveAll(item => item.Id == id);
        Persist();
        Publish();
    }

    public void ToggleFocus()
    {
        var now = NowSeconds;
        switch (_state.FocusPhase)
        {
            case "focus":
            case "break":
                _state.FocusRemainingSeconds = RemainingFocus(now);
                _state.FocusPausedFrom = _state.FocusPhase;
                _state.FocusPhase = "paused";
                _state.FocusEndsAt = null;
                break;
            case "paused":
                _state.FocusPhase = _state.FocusPausedFrom ?? "focus";
                _state.FocusEndsAt = now + _state.FocusRemainingSeconds;
                break;
            default:
                _state.FocusPhase = "focus";
                _state.FocusPausedFrom = null;
                _state.FocusTotalSeconds = _workSeconds;
                _state.FocusRemainingSeconds = _workSeconds;
                _state.FocusEndsAt = now + _workSeconds;
                break;
        }
        Persist();
        Publish();
    }

    public void ResetFocus()
    {
        _state.FocusPhase = "idle";
        _state.FocusPausedFrom = null;
        _state.FocusRemainingSeconds = _workSeconds;
        _state.FocusTotalSeconds = _workSeconds;
        _state.FocusEndsAt = null;
        Persist();
        Publish();
    }

    public QiyuProductivitySnapshot Snapshot() => BuildSnapshot(NowSeconds);

    public void Dispose() => Stop();

    private void Refresh()
    {
        var now = NowSeconds;
        var current = RemainingFocus(now);
        if (_state.FocusEndsAt is not null && current <= 0)
        {
            var finishedPhase = _state.FocusPhase;
            _state.FocusEndsAt = null;
            if (finishedPhase == "focus")
            {
                _state.FocusPhase = "break";
                _state.FocusPausedFrom = null;
                _state.FocusTotalSeconds = _breakSeconds;
                _state.FocusRemainingSeconds = _breakSeconds;
                _state.FocusEndsAt = now + _breakSeconds;
                Reminder?.Invoke(
                    L10n.T("Focus complete"),
                    L10n.T("Take a five minute break."));
            }
            else
            {
                _state.FocusPhase = "complete";
                _state.FocusPausedFrom = null;
                _state.FocusRemainingSeconds = 0;
                _state.FocusTotalSeconds = 0;
                Reminder?.Invoke(
                    L10n.T("Break complete"),
                    L10n.T("Ready for the next focus session."));
            }
            Persist();
        }
        CheckTaskReminders(now);
        CheckWellness(now);
        Publish(now);
    }

    private double RemainingFocus(double now) =>
        _state.FocusEndsAt is { } endsAt
            ? Math.Max(0, endsAt - now)
            : Math.Max(0, _state.FocusRemainingSeconds);

    private void CheckTaskReminders(double now)
    {
        foreach (var task in _state.Tasks)
        {
            if (task.Completed || task.Reminded || task.DueAt is not { } dueAt || dueAt > now)
            {
                continue;
            }
            task.Reminded = true;
            Persist();
            Reminder?.Invoke(L10n.T("Task reminder"), task.Title);
        }
    }

    private void CheckWellness(double now)
    {
        if (_state.WaterEnabled && now - _state.LastWaterAt >= _waterInterval)
        {
            _state.LastWaterAt = now;
            Persist();
            Reminder?.Invoke(
                L10n.T("Water break"),
                L10n.T("Take a sip and reset your attention."));
        }
        if (_state.StandEnabled && now - _state.LastStandAt >= _standInterval)
        {
            _state.LastStandAt = now;
            Persist();
            Reminder?.Invoke(
                L10n.T("Stand up"),
                L10n.T("Walk for a minute and relax your shoulders."));
        }
    }

    private void Publish(double? now = null)
    {
        var snapshot = BuildSnapshot(now ?? NowSeconds);
        if (SnapshotsEqual(snapshot, _lastPublished)) return;
        _lastPublished = snapshot;
        Changed?.Invoke(snapshot);
    }

    private static bool SnapshotsEqual(
        QiyuProductivitySnapshot current,
        QiyuProductivitySnapshot? previous)
    {
        if (previous is null) return false;
        if (current.Focus != previous.Focus ||
            current.Tasks.Count != previous.Tasks.Count)
        {
            return false;
        }
        for (var index = 0; index < current.Tasks.Count; index++)
        {
            if (current.Tasks[index] != previous.Tasks[index]) return false;
        }
        return true;
    }

    private QiyuProductivitySnapshot BuildSnapshot(double now)
    {
        var tasks = _state.Tasks.Select(task => new QiyuProductivityTask(
            task.Id,
            task.Title,
            task.DueAt * 1000,
            DueLabel(task.DueAt),
            task.Completed,
            task.Reminded)).ToList();
        var focus = new QiyuProductivityFocus(
            _state.FocusPhase,
            (ulong)Math.Max(0, Math.Floor(RemainingFocus(now))),
            (ulong)Math.Max(0, Math.Floor(_state.FocusTotalSeconds)));
        return new QiyuProductivitySnapshot(tasks, focus);
    }

    private static string DueLabel(double? dueAt)
    {
        if (dueAt is not { } value) return "";
        var local = DateTimeOffset.FromUnixTimeMilliseconds((long)(value * 1000)).LocalDateTime;
        var chinese = QiyuLocalization.Current == QiyuLocale.SimplifiedChinese;
        var format = local.Date == DateTime.Today
            ? (chinese ? "今天 HH:mm" : "'Today' HH:mm")
            : local.Date == DateTime.Today.AddDays(1)
                ? (chinese ? "明天 HH:mm" : "'Tomorrow' HH:mm")
                : (chinese ? "M月d日 HH:mm" : "MMM d HH:mm");
        return local.ToString(format, chinese
            ? CultureInfo.GetCultureInfo("zh-CN")
            : CultureInfo.GetCultureInfo("en-US"));
    }

    private void Load()
    {
        try
        {
            if (!File.Exists(_path)) return;
            var loaded = JsonSerializer.Deserialize<PersistedState>(
                File.ReadAllText(_path),
                JsonOptions);
            if (loaded is not null) _state = loaded;
        }
        catch
        {
            _state = new PersistedState();
        }
    }

    private void Persist()
    {
        try
        {
            var directory = Path.GetDirectoryName(_path);
            if (directory is not null) Directory.CreateDirectory(directory);
            File.WriteAllText(_path, JsonSerializer.Serialize(_state, JsonOptions));
        }
        catch
        {
            // Persistence is best-effort; the live session remains usable in memory.
        }
    }

    private static double NowSeconds =>
        DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;

    private static double PositiveSeconds(string key, double fallback)
    {
        return double.TryParse(
            Environment.GetEnvironmentVariable(key),
            NumberStyles.Float,
            CultureInfo.InvariantCulture,
            out var value) && value > 0
            ? value
            : fallback;
    }
}
