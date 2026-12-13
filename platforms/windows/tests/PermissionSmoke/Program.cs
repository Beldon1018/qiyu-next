using Qiyu.Next;

if (!QiyuPermissionCenter.SmokeTest())
{
    throw new InvalidOperationException("permission policy");
}
if (!QiyuNetworkPolicy.SmokeTest())
{
    throw new InvalidOperationException("network policy");
}
if (!QiyuDiagnosticsSmoke.Run())
{
    throw new InvalidOperationException("diagnostics sanitizer");
}
if (!QiyuDebugLog.SmokeTest())
{
    throw new InvalidOperationException("bounded debug log");
}
if (!QiyuUpdateManifestSmoke.Run())
{
    throw new InvalidOperationException("update manifest validation");
}
if (!WindowsSessionMonitor.SmokeTest())
{
    throw new InvalidOperationException("Windows session/fullscreen policy");
}
if (!await QiyuUpdateInstallerSmoke.RunAsync())
{
    throw new InvalidOperationException("Windows update verifier");
}
Console.WriteLine("QIYU_DOTNET_PERMISSION_OK");
Console.WriteLine("QIYU_DOTNET_NETWORK_OK");
Console.WriteLine("QIYU_DOTNET_DIAGNOSTICS_OK");
Console.WriteLine("QIYU_DOTNET_DEBUGLOG_OK");
Console.WriteLine("QIYU_DOTNET_UPDATE_MANIFEST_OK");
Console.WriteLine("QIYU_DOTNET_SESSION_OK");
Console.WriteLine("QIYU_DOTNET_UPDATE_INSTALLER_OK");
