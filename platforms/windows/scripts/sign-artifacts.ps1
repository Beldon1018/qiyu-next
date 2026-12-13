param(
    [Parameter(Mandatory = $true)]
    [string[]]$Paths
)

$ErrorActionPreference = "Stop"
$certificateSha1 = $env:QIYU_WINDOWS_CERT_SHA1
if ([string]::IsNullOrWhiteSpace($certificateSha1)) {
    Write-Error "QIYU_WINDOWS_CERT_SHA1 is required"
    exit 78
}
$signtool = $env:QIYU_SIGNTOOL
if ([string]::IsNullOrWhiteSpace($signtool)) {
    $signtool = (Get-Command signtool.exe -ErrorAction Stop).Source
}

foreach ($path in $Paths) {
    if (!(Test-Path $path)) { throw "Artifact does not exist: $path" }
    & $signtool sign /sha1 $certificateSha1 /fd SHA256 `
        /tr "http://timestamp.digicert.com" /td SHA256 $path
    if ($LASTEXITCODE -ne 0) { throw "signtool failed for $path" }
    & $signtool verify /pa /v $path
    if ($LASTEXITCODE -ne 0) { throw "signature verification failed for $path" }
}
Write-Output "QIYU_WINDOWS_SIGN_OK"
