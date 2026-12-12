using Qiyu.Next;

if (!QiyuPermissionCenter.SmokeTest())
{
    throw new InvalidOperationException("permission policy");
}
Console.WriteLine("QIYU_DOTNET_PERMISSION_OK");
