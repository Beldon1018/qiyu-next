param(
    [string]$Version = "0.1.0",
    [string]$OutputRoot = "",
    [string]$Publisher = "CN=Qiyu Next Development"
)

$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..\..\..\..")
if (-not $OutputRoot) {
    $OutputRoot = Join-Path $root "outputs\release\$Version"
}

& (Join-Path $root "platforms\windows\scripts\package-portable.ps1") `
    -Version $Version -OutputRoot $OutputRoot

$zip = Join-Path $OutputRoot "QiyuNext-$Version-windows-x64.zip"
$stage = Join-Path $OutputRoot "msix-stage"
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
Expand-Archive -Path $zip -DestinationPath $stage -Force

$assets = Join-Path $PSScriptRoot "Assets"
New-Item -ItemType Directory -Force -Path (Join-Path $stage "Assets") | Out-Null
Copy-Item (Join-Path $assets "*") (Join-Path $stage "Assets") -Recurse -Force
$template = Get-Content (Join-Path $PSScriptRoot "AppxManifest.template.xml") -Raw
$parts = $Version.Split(".")
while ($parts.Count -lt 4) { $parts += "0" }
$manifest = $template.Replace("__VERSION__", ($parts -join ".")).Replace("__PUBLISHER__", $Publisher)
Set-Content (Join-Path $stage "AppxManifest.xml") $manifest -Encoding utf8

$makeAppx = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin" `
    -Recurse -Filter MakeAppx.exe -ErrorAction SilentlyContinue |
    Where-Object { $_.FullName -match '\\x64\\MakeAppx\.exe$' } |
    Sort-Object FullName -Descending |
    Select-Object -First 1
if (-not $makeAppx) {
    throw "MakeAppx.exe was not found. Install the Windows 10/11 SDK."
}

$output = Join-Path $OutputRoot "QiyuNext-$Version-windows-x64.msix"
if (Test-Path $output) { Remove-Item $output -Force }
& $makeAppx.FullName pack /d $stage /p $output /o
if ($LASTEXITCODE -ne 0) { throw "MakeAppx failed with exit code $LASTEXITCODE" }

$hash = (Get-FileHash $output -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  $(Split-Path $output -Leaf)" | Set-Content "$output.sha256" -Encoding ascii
Write-Output "QIYU_WINDOWS_MSIX_OK $output"
