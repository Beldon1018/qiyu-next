using Qiyu.Next;

if (!QiyuPermissionCenter.SmokeTest())
{
    throw new InvalidOperationException("permission policy");
}
if (!QiyuNetworkPolicy.SmokeTest())
{
    throw new InvalidOperationException("network policy");
}
Console.WriteLine("QIYU_DOTNET_PERMISSION_OK");
Console.WriteLine("QIYU_DOTNET_NETWORK_OK");
