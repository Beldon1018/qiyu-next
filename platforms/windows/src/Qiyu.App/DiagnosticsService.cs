using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Windows;

namespace Qiyu.Next;

internal sealed record QiyuDiagnosticSnapshot(
    string Theme,
    string Dock,
    double Scale,
    QiyuReduceMotionMode Motion,
    QiyuMascotPreference Mascot,
    QiyuLanguageMode Language,
    bool Visible,
    string Modules,
    bool ClipboardEnabled,
    bool MailConfigured);

internal static class QiyuDiagnosticsService
{
    private sealed record Sanitized(string Text, bool Truncated, bool Redacted);

    private const int MaximumBundleBytes = 256 * 1024;
    private const int MaximumReportBytes = 64 * 1024;
    private const int MaximumLogEntryBytes = 16 * 1024;

    public static string Report(QiyuDiagnosticSnapshot snapshot) =>
        Sanitize(RawReport(snapshot), MaximumReportBytes).Text;

    public static byte[]? Bundle(QiyuDiagnosticSnapshot snapshot)
    {
        var report = Sanitize(RawReport(snapshot), MaximumReportBytes);
        var logText = QiyuDebugLog.Excerpt(MaximumLogEntryBytes);
        var logs = new List<Dictionary<string, object?>>();
        if (!string.IsNullOrEmpty(logText))
        {
            var sanitized = Sanitize(logText, MaximumLogEntryBytes);
            logs.Add(new Dictionary<string, object?>
            {
                ["name"] = "qiyu-diagnostics.log",
                ["originalBytes"] = Encoding.UTF8.GetByteCount(logText),
                ["truncated"] = sanitized.Truncated,
                ["redacted"] = sanitized.Redacted,
                ["text"] = sanitized.Text
            });
        }
        var root = new Dictionary<string, object?>
        {
            ["format"] = "qiyu-next-diagnostics",
            ["schemaVersion"] = 1,
            ["generatedAt"] = DateTimeOffset.UtcNow.ToString("O"),
            ["report"] = report.Text,
            ["reportTruncated"] = report.Truncated,
            ["reportRedacted"] = report.Redacted,
            ["logs"] = logs,
            ["limits"] = new Dictionary<string, int>
            {
                ["bundleBytes"] = MaximumBundleBytes,
                ["logEntryBytes"] = MaximumLogEntryBytes
            }
        };
        var data = Encode(root);
        if (data is null || data.Length <= MaximumBundleBytes) return data;
        root["logs"] = new List<object>();
        root["logsDroppedForSize"] = true;
        data = Encode(root);
        return data is { Length: <= MaximumBundleBytes } ? data : null;
    }

    public static string? TemporaryFile(byte[] bundle)
    {
        try
        {
            var path = Path.Combine(
                Path.GetTempPath(),
                $"qiyu-diagnostics-{DateTime.Now:yyyyMMdd-HHmmss}.qiyudiag.json");
            File.WriteAllBytes(path, bundle);
            return path;
        }
        catch
        {
            return null;
        }
    }

    private static string RawReport(QiyuDiagnosticSnapshot snapshot)
    {
        return $"""
        Qiyu Next Diagnostics
        App Version: {QiyuAppInfo.Version} ({QiyuAppInfo.Build})
        FFI ABI: {SceneBridge.AbiVersion}
        Platform: {Environment.OSVersion}
        Architecture: {RuntimeInformation.ProcessArchitecture}
        Locale: {QiyuLocalization.Current}
        Language Mode: {snapshot.Language}
        Theme: {snapshot.Theme}
        Dock: {snapshot.Dock}
        Scale: {snapshot.Scale * 100:0}%
        Motion: {snapshot.Motion}
        Mascot: {snapshot.Mascot}
        Modules: {snapshot.Modules}
        Clipboard Capture: {snapshot.ClipboardEnabled}
        Mail Account Configured: {snapshot.MailConfigured}
        Visible: {snapshot.Visible}
        Update Feed Configured: {QiyuUpdateService.FeedUrl is not null}
        Crash Reporting Opt-In: {Environment.GetEnvironmentVariable("QIYU_CRASH_REPORTING") == "1"}
        Primary Screen: {SystemParameters.PrimaryScreenWidth:0}x{SystemParameters.PrimaryScreenHeight:0}
        Virtual Screen: {SystemParameters.VirtualScreenWidth:0}x{SystemParameters.VirtualScreenHeight:0}
        """;
    }

    private static Sanitized Sanitize(string text, int maximumBytes)
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var homes = JsonSerializer.Serialize(new[] { home });
        var pointer = qiyu_diagnostics_sanitize(text, homes, (uint)maximumBytes);
        if (pointer == IntPtr.Zero)
        {
            return new Sanitized(text, Encoding.UTF8.GetByteCount(text) > maximumBytes, true);
        }
        try
        {
            var json = Marshal.PtrToStringUTF8(pointer);
            return json is null
                ? new Sanitized("", true, true)
                : JsonSerializer.Deserialize<Sanitized>(
                    json,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                    ?? new Sanitized("", true, true);
        }
        finally
        {
            qiyu_string_free(pointer);
        }
    }

    private static byte[]? Encode(Dictionary<string, object?> root)
    {
        try
        {
            return JsonSerializer.SerializeToUtf8Bytes(
                root,
                new JsonSerializerOptions
                {
                    WriteIndented = true,
                    Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
                });
        }
        catch
        {
            return null;
        }
    }

    [DllImport("qiyu_ffi", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr qiyu_diagnostics_sanitize(
        [MarshalAs(UnmanagedType.LPUTF8Str)] string text,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string homePathsJson,
        uint maximumBytes);

    [DllImport("qiyu_ffi", CallingConvention = CallingConvention.Cdecl)]
    private static extern void qiyu_string_free(IntPtr pointer);
}
