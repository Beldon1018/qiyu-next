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
Console.WriteLine("QIYU_DOTNET_PERMISSION_OK");
Console.WriteLine("QIYU_DOTNET_NETWORK_OK");
Console.WriteLine("QIYU_DOTNET_DIAGNOSTICS_OK");
Console.WriteLine("QIYU_DOTNET_DEBUGLOG_OK");
