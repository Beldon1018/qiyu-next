param([switch]$Release)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$native = Join-Path $root 'platforms\windows-shell\crates\qiyu-backend-bridge\native'
$profileName = if ($Release) { 'release' } else { 'debug' }
Push-Location $root
try {
    if ($Release) {
        cargo build --release --locked -p qiyu-ffi
    } else {
        cargo build --locked -p qiyu-ffi
    }
    if ($LASTEXITCODE -ne 0) { throw 'qiyu-ffi build failed' }
    $candidates = @(
        (Join-Path $root "target\x86_64-pc-windows-msvc\$profileName"),
        (Join-Path $root "target\$profileName")
    )
    $dir = $candidates | Where-Object { Test-Path -LiteralPath (Join-Path $_ 'qiyu_ffi.dll') -PathType Leaf } | Select-Object -First 1
    if (-not $dir) { throw 'qiyu_ffi.dll was not produced; Windows MSVC target is required' }
    $dll = Join-Path $dir 'qiyu_ffi.dll'
    $importLib = Join-Path $dir 'qiyu_ffi.dll.lib'
    if (-not (Test-Path -LiteralPath $importLib -PathType Leaf)) {
        $importLib = Join-Path $dir 'qiyu_ffi.lib'
    }
    if (-not (Test-Path -LiteralPath $importLib -PathType Leaf)) { throw 'qiyu_ffi import library was not produced' }
    if ((Get-Item -LiteralPath $dll).Length -eq 0) { throw 'qiyu_ffi.dll is empty' }
    New-Item -ItemType Directory -Force -Path $native | Out-Null
    Copy-Item -LiteralPath $dll -Destination (Join-Path $native 'qiyu_ffi.dll') -Force
    Copy-Item -LiteralPath $importLib -Destination (Join-Path $native 'qiyu_ffi.lib') -Force
    Write-Output "Native bridge ready: $native"
}
finally { Pop-Location }
