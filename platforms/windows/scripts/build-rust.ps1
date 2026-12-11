$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..\..\..")
Push-Location $root
try {
    cargo build --locked -p qiyu-ffi --release --target x86_64-pc-windows-msvc
    $runtime = Join-Path $PSScriptRoot "..\src\Qiyu.App\runtime\win-x64"
    New-Item -ItemType Directory -Force -Path $runtime | Out-Null
    Copy-Item "target\x86_64-pc-windows-msvc\release\qiyu_ffi.dll" (Join-Path $runtime "qiyu_ffi.dll") -Force
}
finally {
    Pop-Location
}
