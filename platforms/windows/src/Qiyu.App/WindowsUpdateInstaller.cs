using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;

namespace Qiyu.Next;

internal abstract record QiyuWindowsUpdateInstallResult
{
    public sealed record Installed : QiyuWindowsUpdateInstallResult;
    public sealed record Unavailable : QiyuWindowsUpdateInstallResult;
    public sealed record Failed(string Message) : QiyuWindowsUpdateInstallResult;
}

internal static class WindowsUpdateInstaller
{
    public static bool CanInstall(QiyuUpdateManifest manifest) =>
        !string.IsNullOrWhiteSpace(manifest.Sha256)
        && manifest.Sha256.Length == 64
        && manifest.Sha256.All(Uri.IsHexDigit)
        && manifest.Url.EndsWith(".zip", StringComparison.OrdinalIgnoreCase);

    public static async Task<QiyuWindowsUpdateInstallResult> InstallAsync(
        QiyuUpdateManifest manifest)
    {
        if (!CanInstall(manifest)
            || !Uri.TryCreate(manifest.Url, UriKind.Absolute, out var packageUri)
            || !QiyuNetworkPolicy.IsAllowed(packageUri, QiyuNetworkPurpose.Update))
        {
            return new QiyuWindowsUpdateInstallResult.Unavailable();
        }

        try
        {
            var work = Path.Combine(Path.GetTempPath(), $"qiyu-update-{Guid.NewGuid():N}");
            Directory.CreateDirectory(work);
            var package = Path.Combine(work, Path.GetFileName(packageUri.LocalPath));
            using (var client = QiyuNetworkPolicy.CreateHttpClient(TimeSpan.FromSeconds(30)))
            using (var response = await client.GetAsync(
                       packageUri,
                       HttpCompletionOption.ResponseHeadersRead))
            {
                response.EnsureSuccessStatusCode();
                if (response.RequestMessage?.RequestUri is not { } finalUri
                    || !QiyuNetworkPolicy.IsAllowed(finalUri, QiyuNetworkPurpose.Update))
                {
                    throw new InvalidOperationException("update redirect was not allowed");
                }
                await using var input = await response.Content.ReadAsStreamAsync();
                await using var output = File.Create(package);
                await input.CopyToAsync(output);
            }

            await VerifyAsync(package, manifest);
            var stage = Path.Combine(work, "stage");
            ZipFile.ExtractToDirectory(package, stage, overwriteFiles: true);
            if (!File.Exists(Path.Combine(stage, "QiyuNext.exe")))
            {
                throw new InvalidOperationException("QiyuNext.exe is missing from the update");
            }

            var target = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
            var helper = Path.Combine(work, "install-update.ps1");
            await File.WriteAllTextAsync(helper, HelperScript);
            var info = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                UseShellExecute = true,
                WindowStyle = ProcessWindowStyle.Hidden
            };
            info.ArgumentList.Add("-NoProfile");
            info.ArgumentList.Add("-ExecutionPolicy");
            info.ArgumentList.Add("Bypass");
            info.ArgumentList.Add("-File");
            info.ArgumentList.Add(helper);
            info.ArgumentList.Add("-ProcessId");
            info.ArgumentList.Add(Environment.ProcessId.ToString());
            info.ArgumentList.Add("-Stage");
            info.ArgumentList.Add(stage);
            info.ArgumentList.Add("-Target");
            info.ArgumentList.Add(target);
            info.ArgumentList.Add("-Work");
            info.ArgumentList.Add(work);
            Process.Start(info);
            return new QiyuWindowsUpdateInstallResult.Installed();
        }
        catch (Exception error)
        {
            return new QiyuWindowsUpdateInstallResult.Failed(error.Message);
        }
    }

    internal static async Task VerifyAsync(string file, QiyuUpdateManifest manifest)
    {
        var size = (ulong)new FileInfo(file).Length;
        if (manifest.Size is { } expectedSize && size != expectedSize)
        {
            throw new InvalidDataException("download size mismatch");
        }
        if (string.IsNullOrWhiteSpace(manifest.Sha256)
            || manifest.Sha256.Length != 64
            || !manifest.Sha256.All(Uri.IsHexDigit))
        {
            throw new InvalidDataException("manifest hash is invalid");
        }
        await using var stream = File.OpenRead(file);
        var digest = await SHA256.HashDataAsync(stream);
        var actual = Convert.ToHexString(digest).ToLowerInvariant();
        if (!string.Equals(actual, manifest.Sha256, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("download hash mismatch");
        }
    }

    private const string HelperScript = """
        param(
            [int]$ProcessId,
            [string]$Stage,
            [string]$Target,
            [string]$Work
        )
        $ErrorActionPreference = "Stop"
        while (Get-Process -Id $ProcessId -ErrorAction SilentlyContinue) {
            Start-Sleep -Milliseconds 250
        }
        $backup = "$Target.previous-$PID"
        Move-Item -Path $Target -Destination $backup
        try {
            New-Item -ItemType Directory -Force -Path $Target | Out-Null
            Copy-Item -Path (Join-Path $Stage "*") -Destination $Target -Recurse -Force
            Start-Process -FilePath (Join-Path $Target "QiyuNext.exe")
            Remove-Item -Path $backup -Recurse -Force
            Remove-Item -Path $Work -Recurse -Force
        }
        catch {
            if (-not (Test-Path $Target)) {
                Move-Item -Path $backup -Destination $Target
            }
            throw
        }
        """;
}
