param(
    [string]$Version = '0.1.0-shell3',
    [string]$OutputRoot,
    [string]$Executable,
    [string]$Dll,
    [switch]$Build,
    [switch]$FastRelease
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$shell = Join-Path $root 'platforms\windows-shell'
if (-not $OutputRoot) { $OutputRoot = Join-Path $root "outputs\release\$Version" }
$OutputRoot = [IO.Path]::GetFullPath($OutputRoot)
$releaseRoot = [IO.Path]::GetFullPath((Join-Path $root 'outputs\release'))
if (-not $OutputRoot.StartsWith($releaseRoot + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
    throw "Refusing to replace a staging directory outside outputs\release: $OutputRoot"
}
if ($Build) {
    & (Join-Path $PSScriptRoot 'prepare-windows-shell-backend.ps1') -Release
    if ($LASTEXITCODE -ne 0) { throw 'Backend bridge preparation failed' }
    Push-Location $shell
    try {
        $argsList = @('build', '--release', '--locked', '--bin', 'qiyu')
        if ($FastRelease) { $argsList += @('--config', 'profile.release.lto=false', '--config', 'profile.release.codegen-units=16') }
        & cargo @argsList
        if ($LASTEXITCODE -ne 0) { throw 'Windows shell release build failed' }
    }
    finally { Pop-Location }
}
if (-not $Executable) { $Executable = Join-Path $shell 'target\release\qiyu.exe' }
if (-not $Dll) {
    $Dll = Join-Path $shell 'crates\qiyu-backend-bridge\native\qiyu_ffi.dll'
    if (-not (Test-Path -LiteralPath $Dll -PathType Leaf)) { $Dll = Join-Path $root 'target\release\qiyu_ffi.dll' }
}
foreach ($file in @($Executable, $Dll)) {
    if (-not (Test-Path -LiteralPath $file -PathType Leaf)) { throw "Missing file: $file" }
    if ((Get-Item -LiteralPath $file).Length -eq 0) { throw "Empty file: $file" }
}
$stage = Join-Path $OutputRoot 'windows-x64'
$publish = Join-Path $stage 'publish'
if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
New-Item -ItemType Directory -Force -Path $publish | Out-Null
Copy-Item -LiteralPath $Executable -Destination (Join-Path $publish 'qiyu.exe') -Force
Copy-Item -LiteralPath $Dll -Destination (Join-Path $publish 'qiyu_ffi.dll') -Force
foreach ($item in @(
    @{ Source = (Join-Path $shell 'README.md'); Name = 'README.md' },
    @{ Source = (Join-Path $shell 'CHANGELOG.md'); Name = 'CHANGELOG.md' },
    @{ Source = (Join-Path $shell 'LICENSE'); Name = 'LICENSE' },
    @{ Source = (Join-Path $shell 'THIRD_PARTY_NOTICES.txt'); Name = 'THIRD_PARTY_NOTICES.txt' },
    @{ Source = (Join-Path $root 'LICENSE-MIT'); Name = 'LICENSE-MIT' },
    @{ Source = (Join-Path $root 'LICENSE-APACHE'); Name = 'LICENSE-APACHE' },
    @{ Source = (Join-Path $root 'sbom/qiyu-next.cdx.json'); Name = 'qiyu-next.cdx.json' }
)) {
    if (Test-Path -LiteralPath $item.Source -PathType Leaf) { Copy-Item -LiteralPath $item.Source -Destination (Join-Path $publish $item.Name) -Force }
}
$readme = @"
栖屿 Qiyu Next $Version (Windows x64)

启动：qiyu.exe（同目录必须携带 qiyu_ffi.dll，即 qiyu-next 新后端 C ABI）。
若系统托盘里仍有旧版栖屿在运行，请先从托盘「退出旧版」，再启动本版本。

本版完成（迁移阶段 3-5）：
- UI 保持 jarvis-desktop 原版观感：玻璃/皮肤/刘海、宠物动画、全部页面。
- 设置与备份继续经 qiyu_ffi.dll 写入 qiyu-next SQLite（%LOCALAPPDATA%\QiyuNext）。
- 邮件传输接入 qiyu-mail：TLS 1.2+、证书与主机名校验、网易 ID 握手、验证码共享识别。
- 主岛与独立设置窗口接入 AccessKit（Windows UIA），支持 Narrator 读取与键盘/读屏激活。
- 更新元数据与下载前校验使用 qiyu-next 的 SHA-256 清单规则；尚无独立发布通道，不连接上游更新源。

维护命令：
  qiyu.exe --next-backup  <备份文件.json>   导出新后端备份
  qiyu.exe --next-restore <备份文件.json>   从备份恢复
  qiyu.exe --next-selftest [目录]           契约级自测
  qiyu.exe --next-sync-test                 壳设置保存/读回自测

关闭同步开关：设置环境变量 QIYU_NEXT_SYNC=0。
"@
Set-Content -LiteralPath (Join-Path $publish 'PORTABLE-README.txt') -Value $readme -Encoding utf8
$zip = Join-Path $OutputRoot "QiyuNext-$Version-windows-x64.zip"
if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip -Force }
Compress-Archive -Path (Join-Path $publish '*') -DestinationPath $zip -CompressionLevel Optimal
$hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  $(Split-Path $zip -Leaf)" | Set-Content -LiteralPath "$zip.sha256" -Encoding ascii
Write-Output "QIYU_WINDOWS_SHELL_ZIP_OK $zip"
