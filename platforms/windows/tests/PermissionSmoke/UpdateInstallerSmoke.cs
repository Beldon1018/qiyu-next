using System.Security.Cryptography;
using System.IO;

namespace Qiyu.Next;

internal static class QiyuUpdateInstallerSmoke
{
    public static async Task<bool> RunAsync()
    {
        var path = Path.Combine(Path.GetTempPath(), $"qiyu-update-smoke-{Guid.NewGuid():N}.zip");
        try
        {
            var bytes = "qiyu-update-smoke"u8.ToArray();
            await File.WriteAllBytesAsync(path, bytes);
            var hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
            var manifest = new QiyuUpdateManifest(
                "0.2.0",
                "https://github.com/example/qiyu/releases/download/v0.2.0/Qiyu.zip",
                null,
                hash,
                (ulong)bytes.Length);
            await WindowsUpdateInstaller.VerifyAsync(path, manifest);
            var bad = manifest with { Sha256 = new string('0', 64) };
            try
            {
                await WindowsUpdateInstaller.VerifyAsync(path, bad);
                return false;
            }
            catch (InvalidDataException)
            {
                return true;
            }
        }
        catch
        {
            return false;
        }
        finally
        {
            try { File.Delete(path); } catch { }
        }
    }
}
