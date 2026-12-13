using System.Diagnostics;
using System.IO;
using System.Text.Json;

namespace Qiyu.Next;

internal static class WindowsLaunchRecovery
{
    private static string MarkerPath => Path.Combine(LocalStorage.Root, "launch-in-progress.json");

    public static void Begin()
    {
        try
        {
            Directory.CreateDirectory(LocalStorage.Root);
            if (File.Exists(MarkerPath))
            {
                Trace.TraceWarning("Previous Qiyu Next launch did not terminate cleanly.");
            }
            var payload = new
            {
                pid = Environment.ProcessId,
                startedAt = DateTimeOffset.UtcNow,
                version = QiyuAppInfo.Version
            };
            File.WriteAllText(MarkerPath, JsonSerializer.Serialize(payload));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Trace.TraceWarning("Launch recovery marker unavailable: {0}", error.Message);
        }
    }

    public static void Complete()
    {
        try
        {
            if (File.Exists(MarkerPath)) File.Delete(MarkerPath);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Trace.TraceWarning("Launch recovery marker could not be cleared: {0}", error.Message);
        }
    }
}
