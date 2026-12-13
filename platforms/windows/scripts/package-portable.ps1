param(
    [string]$Version = "0.1.0",
    [string]$OutputRoot = "",
    [switch]$SkipBuild
)
$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..\..\..")
if (-not $OutputRoot) {
    $OutputRoot = Join-Path $root "outputs\release\$Version"
}
$stage = Join-Path $OutputRoot "windows-x64"
$publish = Join-Path $stage "publish"
if (Test-Path $stage) {
    Remove-Item $stage -Recurse -Force
}
New-Item -ItemType Directory -Force -Path $publish | Out-Null
if (-not $SkipBuild) {
    & (Join-Path $PSScriptRoot "build-app.ps1")
}
$runtimeDll = Join-Path $root "platforms\windows\src\Qiyu.App\runtime\win-x64\qiyu_ffi.dll"
if (-not (Test-Path $runtimeDll) -or (Get-Item $runtimeDll).Length -eq 0) {
    throw "qiyu_ffi.dll is missing or empty; build the Windows Rust target first"
}
dotnet publish (Join-Path $root "platforms\windows\src\Qiyu.App\Qiyu.App.csproj") `
    -c Release -r win-x64 --self-contained true `
    -p:Platform=x64 -p:PublishSingleFile=false `
    -o $publish
Get-ChildItem $publish -Filter *.pdb -File | Remove-Item -Force
Copy-Item (Join-Path $root "README.md") $publish -Force
Copy-Item (Join-Path $root "NOTICE") $publish -Force
Copy-Item (Join-Path $root "LICENSE-MIT") $publish -Force
Copy-Item (Join-Path $root "LICENSE-APACHE") $publish -Force
Copy-Item (Join-Path $root "sbom\qiyu-next.cdx.json") $publish -Force
Copy-Item (Join-Path $root "docs\SUPPLY-CHAIN.md") $publish -Force
@"
Qiyu Next $Version portable Windows x64
Launch: QiyuNext.exe
This build is self-contained and does not require a separate .NET runtime.
Signing status: unsigned development build.
"@ | Set-Content (Join-Path $publish "PORTABLE-README.txt") -Encoding utf8
$zip = Join-Path $OutputRoot "QiyuNext-$Version-windows-x64.zip"
if (Test-Path $zip) { Remove-Item $zip -Force }
Push-Location $publish
try {
    Compress-Archive -Path * -DestinationPath $zip -CompressionLevel Optimal
}
finally {
    Pop-Location
}
$hash = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  $(Split-Path $zip -Leaf)" | Set-Content "$zip.sha256" -Encoding ascii
Copy-Item (Join-Path $root "sbom\qiyu-next.cdx.json") $OutputRoot -Force
Write-Output "QIYU_WINDOWS_ZIP_OK $zip"
