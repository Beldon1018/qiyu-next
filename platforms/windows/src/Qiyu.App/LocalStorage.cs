using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace Qiyu.Next;

internal static class LocalStorage
{
    private static readonly HashSet<string> Failures = new();
    public static event Action? StatusChanged;
    public static bool HasFailures { get { lock (Failures) return Failures.Count != 0; } }

    internal static void Report(string kind, bool failed)
    {
        bool changed;
        lock (Failures) changed = failed ? Failures.Add(kind) : Failures.Remove(kind);
        if (changed) StatusChanged?.Invoke();
    }

    internal static readonly string Root = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "QiyuNext");
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    [DllImport("qiyu_ffi", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr qiyu_storage_json(
        [MarshalAs(UnmanagedType.LPUTF8Str)] string root,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string request);

    [DllImport("qiyu_ffi", CallingConvention = CallingConvention.Cdecl)]
    private static extern void qiyu_string_free(IntPtr ptr);

    internal sealed record Reply<T>(long? Revision, T? Value, string? Error);

    internal static Reply<T> Request<T>(string root, object body)
    {
        var pointer = qiyu_storage_json(root, JsonSerializer.Serialize(body, Options));
        if (pointer == IntPtr.Zero) throw new InvalidDataException();
        try
        {
            return JsonSerializer.Deserialize<Reply<T>>(Marshal.PtrToStringUTF8(pointer)!, Options)
                ?? throw new InvalidDataException();
        }
        finally { qiyu_string_free(pointer); }
    }

    internal static object LegacyFile(string path, object fallback)
    {
        try { return JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(path)); }
        catch (FileNotFoundException) { return fallback; }
        catch (DirectoryNotFoundException) { return fallback; }
    }
}

// Load once per owner. Revision zero is reserved for the first valid import.
internal sealed class StoredDocument<T> where T : class
{
    private readonly string _root;
    private readonly string _kind;
    private readonly object _gate = new();
    private long? _revision;
    public T Value { get; private set; }
    public bool IsPersistent => _revision.HasValue;

    public StoredDocument(string kind, T fallback, string? root = null)
    {
        _kind = kind;
        _root = root ?? LocalStorage.Root;
        Value = fallback;
        try
        {
            var load = new { op = "load", kind };
            var reply = LocalStorage.Request<T>(_root, load);
            if (reply.Revision == 0 && reply.Error is null)
            {
                var value = LocalStorage.LegacyFile(Path.Combine(_root, kind + ".json"), fallback);
                reply = LocalStorage.Request<T>(_root, new { op = "save", kind, revision = 0, value });
                if (reply.Error == "conflict") reply = LocalStorage.Request<T>(_root, load);
            }
            if (reply.Revision is not > 0 || reply.Value is null || reply.Error is not null)
                throw new InvalidDataException();
            _revision = reply.Revision;
            Value = reply.Value;
            LocalStorage.Report(kind, false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {
            LocalStorage.Report(kind, true);
            Trace.TraceWarning("Qiyu storage unavailable for {0}. Changes will stay in memory.", kind);
        }
    }

    public bool Save(T value)
    {
        lock (_gate)
        {
            Value = value;
            if (_revision is null) return false;
            try
            {
                var reply = LocalStorage.Request<T>(_root,
                    new { op = "save", kind = _kind, revision = _revision, value });
                if (reply.Error is null && reply.Revision > _revision)
                {
                    _revision = reply.Revision;
                    LocalStorage.Report(_kind, false);
                    return true;
                }
            }
            catch (Exception ex) when (ex is JsonException or InvalidDataException) { }
            LocalStorage.Report(_kind, true);
            Trace.TraceWarning("Qiyu storage could not save {0}. Changes remain in memory.", _kind);
            return false;
        }
    }
}
