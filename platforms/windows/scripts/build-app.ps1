$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..\..\..")
& (Join-Path $PSScriptRoot "build-rust.ps1")
dotnet build (Join-Path $root "platforms\windows\QiyuNext.sln") -c Release -p:Platform=x64
