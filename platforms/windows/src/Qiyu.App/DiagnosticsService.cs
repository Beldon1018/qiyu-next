using System.IO;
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
    public static string Report(QiyuDiagnosticSnapshot snapshot)
    {
        return $"""
        Qiyu Next Diagnostics
        App Version: {QiyuAppInfo.Version} ({QiyuAppInfo.Build})
        FFI ABI: {SceneBridge.AbiVersion}
        Platform: {Environment.OSVersion}
        Architecture: {System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture}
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
        Primary Screen: {SystemParameters.PrimaryScreenWidth:0}x{SystemParameters.PrimaryScreenHeight:0}
        Virtual Screen: {SystemParameters.VirtualScreenWidth:0}x{SystemParameters.VirtualScreenHeight:0}
        """;
    }

    public static string? TemporaryFile(string report)
    {
        try
        {
            var path = Path.Combine(
                Path.GetTempPath(),
                $"qiyu-diagnostics-{DateTime.Now:yyyyMMdd-HHmmss}.txt");
            File.WriteAllText(path, report);
            return path;
        }
        catch
        {
            return null;
        }
    }
}
