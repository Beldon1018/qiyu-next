using System.Diagnostics;
using System.IO;
using System.Text;

namespace Qiyu.Next;

internal static class QiyuDebugLog
{
    private const int MaximumCurrentBytes = 256 * 1024;
    private const int MaximumPreviousBytes = 256 * 1024;
    private const string FileName = "qiyu-diagnostics.log";
    private static readonly object Gate = new();
    private static string DirectoryPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "QiyuNext",
        "Logs");
    private static int _installed;

    public static void Install()
    {
        if (Interlocked.Exchange(ref _installed, 1) != 0) return;
        Trace.Listeners.Add(new BoundedTraceListener());
        Trace.AutoFlush = true;
        Trace.TraceInformation("QiyuNext started");
    }

    public static string? Excerpt(int maximumBytes)
    {
        lock (Gate)
        {
            try
            {
                var currentPath = Path.Combine(DirectoryPath, FileName);
                if (!File.Exists(currentPath)) return null;
                var bytes = File.ReadAllBytes(currentPath);
                if (bytes.Length == 0) return null;
                var slice = bytes.AsSpan(Math.Max(0, bytes.Length - maximumBytes));
                return Encoding.UTF8.GetString(slice);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return null;
            }
        }
    }

    internal static bool SmokeTest()
    {
        var directory = Path.Combine(
            Path.GetTempPath(),
            "qiyu-log-smoke-" + Guid.NewGuid().ToString("N"));
        var current = Path.Combine(directory, FileName);
        var previous = current + ".previous";
        try
        {
            Append(new string('x', MaximumCurrentBytes), directory);
            Append("rotate", directory);
            return File.Exists(current) &&
                   new FileInfo(current).Length <= MaximumCurrentBytes &&
                   File.Exists(previous) &&
                   new FileInfo(previous).Length <= MaximumPreviousBytes;
        }
        finally
        {
            try { Directory.Delete(directory, true); } catch { }
        }
    }

    private static void Append(string? text, string? directoryOverride = null)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        lock (Gate)
        {
            try
            {
                var directoryPath = directoryOverride ?? DirectoryPath;
                var currentPath = Path.Combine(directoryPath, FileName);
                var previousPath = currentPath + ".previous";
                Directory.CreateDirectory(directoryPath);
                var payload = Encoding.UTF8.GetBytes(text.TrimEnd() + Environment.NewLine);
                if (payload.Length > MaximumCurrentBytes)
                {
                    payload = payload.AsSpan(payload.Length - MaximumCurrentBytes).ToArray();
                }
                var currentSize = File.Exists(currentPath) ? new FileInfo(currentPath).Length : 0;
                if (currentSize + payload.Length > MaximumCurrentBytes)
                {
                    if (File.Exists(previousPath)) File.Delete(previousPath);
                    if (File.Exists(currentPath)) File.Move(currentPath, previousPath);
                    if (File.Exists(previousPath) &&
                        new FileInfo(previousPath).Length > MaximumPreviousBytes)
                    {
                        var previous = File.ReadAllBytes(previousPath);
                        File.WriteAllBytes(
                            previousPath,
                            previous.AsSpan(previous.Length - MaximumPreviousBytes).ToArray());
                    }
                }
                using var stream = new FileStream(
                    currentPath,
                    FileMode.Append,
                    FileAccess.Write,
                    FileShare.Read);
                stream.Write(payload);
                stream.Flush(true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Debug logging must never affect the shell.
            }
        }
    }

    private sealed class BoundedTraceListener : TraceListener
    {
        private readonly StringBuilder _line = new();

        public override void Write(string? message)
        {
            lock (_line)
            {
                if (_line.Length + (message?.Length ?? 0) > 2048)
                {
                    FlushLine();
                }
                _line.Append(message);
            }
        }

        public override void WriteLine(string? message)
        {
            Write(message);
            FlushLine();
        }

        public override void Flush()
        {
            FlushLine();
            base.Flush();
        }

        private void FlushLine()
        {
            lock (_line)
            {
                if (_line.Length == 0) return;
                var value = $"{DateTimeOffset.Now:O} {_line}";
                _line.Clear();
                Append(value);
            }
        }
    }
}
