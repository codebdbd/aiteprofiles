param(
    [Parameter(Mandatory = $true)]
    [string]$ExePath
)

$ErrorActionPreference = "Stop"

if (-not (Test-Path $ExePath)) {
    throw "Smoke check failed: executable not found at $ExePath"
}

Get-Process AiteProfiles -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 500

$process = Start-Process -FilePath $ExePath -PassThru
Start-Sleep -Seconds 5

$alive = Get-Process -Id $process.Id -ErrorAction SilentlyContinue
if (-not $alive) {
    throw "Smoke check failed: AiteProfiles.exe exited during startup."
}

Write-Host "Smoke check passed. PID: $($process.Id)"
Stop-Process -Id $process.Id -Force
