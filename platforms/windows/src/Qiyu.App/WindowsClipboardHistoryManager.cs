using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;

namespace Qiyu.Next;

internal sealed record QiyuClipboardItem(
    string Id,
    string Text,
    bool Pinned,
    double CreatedAt);

internal sealed record QiyuShelfSnapshot(List<QiyuClipboardItem> Items)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);
}

internal sealed class WindowsClipboardHistoryManager : IDisposable
{
    private sealed class PersistedState
    {
        public List<QiyuClipboardItem> Items { get; set; } = new();
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    [DllImport("user32.dll")]
    private static extern uint GetClipboardSequenceNumber();

    private readonly string _path;
    private readonly int _maximumItems = 100;
    private readonly int _maximumTextLength = 20_000;
    private List<QiyuClipboardItem> _items = new();
    private System.Windows.Threading.DispatcherTimer? _timer;
    private bool _monitoringEnabled;
    private uint _lastSequence;
    private QiyuShelfSnapshot? _lastPublished;

    public event Action<QiyuShelfSnapshot>? Changed;

    public WindowsClipboardHistoryManager(string? persistencePath = null)
    {
        _path = persistencePath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "QiyuNext",
            "clipboard.json");
        Load();
    }

    public void Start()
    {
        if (!_monitoringEnabled) return;
        StopTimer();
        _lastSequence = GetClipboardSequenceNumber();
        Publish(force: true);
        _timer = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(750)
        };
        _timer.Tick += (_, _) => CaptureCurrentClipboard();
        _timer.Start();
    }

    public void SetMonitoringEnabled(bool enabled)
    {
        if (_monitoringEnabled == enabled) return;
        _monitoringEnabled = enabled;
        if (enabled)
        {
            Start();
        }
        else
        {
            StopTimer();
        }
    }

    public void CopyItem(string id)
    {
        var item = _items.FirstOrDefault(candidate => candidate.Id == id);
        if (item is null) return;
        try
        {
            Clipboard.SetText(item.Text);
            _lastSequence = GetClipboardSequenceNumber();
            Ingest(item.Text, item.Pinned);
        }
        catch
        {
            // Another process can hold the clipboard lock briefly.
        }
    }

    public void TogglePin(string id)
    {
        var index = _items.FindIndex(item => item.Id == id);
        if (index < 0) return;
        _items[index] = _items[index] with { Pinned = !_items[index].Pinned };
        NormalizeOrder();
        Persist();
        Publish(force: true);
    }

    public void DeleteItem(string id)
    {
        _items.RemoveAll(item => item.Id == id);
        Persist();
        Publish(force: true);
    }

    public void ClearUnpinned()
    {
        _items.RemoveAll(item => !item.Pinned);
        Persist();
        Publish(force: true);
    }

    public QiyuShelfSnapshot Snapshot() => new(_items.ToList());

    public void IngestForTesting(string text) => Ingest(text, false);

    public void Dispose()
    {
        StopTimer();
    }

    public static bool SmokeTest()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"qiyu-clipboard-smoke-{Guid.NewGuid():N}");
        var file = Path.Combine(directory, "clipboard.json");
        try
        {
            var manager = new WindowsClipboardHistoryManager(file);
            manager.IngestForTesting("beta");
            manager.IngestForTesting("alpha");
            manager.IngestForTesting("beta");
            var alpha = manager.Snapshot().Items.FirstOrDefault(item => item.Text == "alpha");
            if (manager.Snapshot().Items.Count != 2 ||
                manager.Snapshot().Items[0].Text != "beta" || alpha is null)
            {
                return false;
            }
            manager.TogglePin(alpha.Id);
            manager.ClearUnpinned();
            var restored = new WindowsClipboardHistoryManager(file);
            var ok = restored.Snapshot().Items.Count == 1 &&
                restored.Snapshot().Items[0].Text == "alpha" &&
                restored.Snapshot().Items[0].Pinned;
            manager.Dispose();
            restored.Dispose();
            return ok;
        }
        finally
        {
            try
            {
                if (Directory.Exists(directory)) Directory.Delete(directory, true);
            }
            catch
            {
                // Smoke cleanup is best-effort.
            }
        }
    }

    private void CaptureCurrentClipboard()
    {
        if (!_monitoringEnabled) return;
        var sequence = GetClipboardSequenceNumber();
        if (sequence == _lastSequence) return;
        _lastSequence = sequence;
        try
        {
            var data = Clipboard.GetDataObject();
            if (data is null || IsPrivateClipboard(data)) return;
            if (!Clipboard.ContainsText(TextDataFormat.UnicodeText)) return;
            var text = Clipboard.GetText(TextDataFormat.UnicodeText);
            if (!string.IsNullOrWhiteSpace(text)) Ingest(text, false);
        }
        catch
        {
            // Clipboard access is transient; the next timer tick retries.
        }
    }

    private static bool IsPrivateClipboard(IDataObject data)
    {
        if (data.GetDataPresent("ExcludeClipboardContentFromMonitorProcessing")) return true;
        if (data.GetDataPresent("CanIncludeInClipboardHistory") &&
            data.GetData("CanIncludeInClipboardHistory") is bool canInclude &&
            !canInclude)
        {
            return true;
        }
        return false;
    }

    private void Ingest(string rawText, bool pinned)
    {
        var text = rawText.Replace("\0", "");
        if (string.IsNullOrWhiteSpace(text) || text.Length > _maximumTextLength) return;
        var existingPinned = _items.FirstOrDefault(item => item.Text == text)?.Pinned ?? false;
        _items.RemoveAll(item => item.Text == text);
        _items.Insert(0, new QiyuClipboardItem(
            Guid.NewGuid().ToString(),
            text,
            pinned || existingPinned,
            DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0));
        NormalizeOrder();
        Persist();
        Publish(force: true);
    }

    private void NormalizeOrder()
    {
        _items = _items
            .OrderByDescending(item => item.Pinned)
            .ThenByDescending(item => item.CreatedAt)
            .Take(_maximumItems)
            .ToList();
    }

    private void Publish(bool force = false)
    {
        var snapshot = Snapshot();
        if (!force && SnapshotsEqual(snapshot, _lastPublished)) return;
        _lastPublished = snapshot;
        Changed?.Invoke(snapshot);
    }

    private static bool SnapshotsEqual(QiyuShelfSnapshot current, QiyuShelfSnapshot? previous)
    {
        if (previous is null || current.Items.Count != previous.Items.Count) return false;
        for (var index = 0; index < current.Items.Count; index++)
        {
            if (current.Items[index] != previous.Items[index]) return false;
        }
        return true;
    }

    private void StopTimer()
    {
        _timer?.Stop();
        _timer = null;
    }

    private void Load()
    {
        try
        {
            if (!File.Exists(_path)) return;
            var persisted = JsonSerializer.Deserialize<PersistedState>(
                File.ReadAllText(_path),
                JsonOptions);
            if (persisted is not null) _items = persisted.Items;
            NormalizeOrder();
        }
        catch
        {
            _items = new List<QiyuClipboardItem>();
        }
    }

    private void Persist()
    {
        try
        {
            var directory = Path.GetDirectoryName(_path);
            if (directory is not null) Directory.CreateDirectory(directory);
            File.WriteAllText(_path, JsonSerializer.Serialize(new PersistedState { Items = _items }, JsonOptions));
        }
        catch
        {
            // Clipboard persistence must never block normal copy/paste.
        }
    }
}
