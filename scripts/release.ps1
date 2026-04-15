param(
    [ValidateSet("win-x64", "win-x86", "win-arm64")]
    [string]$Rid = "win-x64",
    [switch]$SkipSmoke
)

$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
$projectPath = Join-Path $repoRoot "src\AiteProfiles.csproj"
$appConfigPath = Join-Path $repoRoot "src\Core\Configuration\AppConfig.cs"

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw ".NET SDK is not installed or dotnet is not in PATH."
}

$platform = switch ($Rid) {
    "win-x64" { "x64" }
    "win-x86" { "x86" }
    "win-arm64" { "ARM64" }
    default { throw "Unsupported RID: $Rid" }
}

$versionLine = Select-String -Path $appConfigPath -Pattern 'AppVersion = "([^"]+)"' | Select-Object -First 1
if (-not $versionLine) {
    throw "Unable to read AppVersion from $appConfigPath"
}

$version = $versionLine.Matches[0].Groups[1].Value
$publishDir = Join-Path $repoRoot "artifacts\publish\$Rid"
$releasesBaseDir = Join-Path $repoRoot ".release"
$releaseRoot = Join-Path $repoRoot ".release\$version\$Rid"
$packageRoot = Join-Path $releaseRoot "app"
$tempRoot = Join-Path $env:TEMP "aiteprofiles_release_$Rid"
$stagePublishDir = Join-Path $tempRoot "publish"
$objDir = Join-Path $tempRoot "obj\"
$binDir = Join-Path $tempRoot "bin\"
$zipPath = Join-Path $releaseRoot "AiteProfiles-$version-$Rid-portable.zip"
$manifestPath = Join-Path $releaseRoot "release.json"
$smokeScript = Join-Path $PSScriptRoot "smoke_release.ps1"

Write-Host "Stopping running AiteProfiles.exe if present..."
Get-Process AiteProfiles -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 800

if (Test-Path $tempRoot) {
    Remove-Item -LiteralPath $tempRoot -Recurse -Force
}

if (Test-Path $releaseRoot) {
    Remove-Item -LiteralPath $releaseRoot -Recurse -Force
}

New-Item -ItemType Directory -Path $tempRoot -Force | Out-Null
if (-not (Test-Path $releasesBaseDir)) {
    New-Item -ItemType Directory -Path $releasesBaseDir -Force | Out-Null
}
New-Item -ItemType Directory -Path $releaseRoot -Force | Out-Null

Write-Host "Publishing release for $Rid..."
dotnet publish $projectPath `
    -c Release `
    -r $Rid `
    -p:PublishProfile=$Rid `
    -p:Platform=$platform `
    -p:MSBuildProjectExtensionsPath="$objDir" `
    -p:IntermediateOutputPath="$objDir" `
    -p:OutputPath="$binDir" `
    -p:PublishDir="$stagePublishDir\"

if (-not (Test-Path (Join-Path $stagePublishDir "AiteProfiles.exe"))) {
    throw "Publish completed but AiteProfiles.exe was not found in $stagePublishDir"
}

Write-Host "Preparing portable package..."
New-Item -ItemType Directory -Path $packageRoot -Force | Out-Null
Copy-Item -Path (Join-Path $stagePublishDir "*") -Destination $packageRoot -Recurse -Force

Write-Host "Refreshing publish folder..."
Get-Process AiteProfiles -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 800
if (Test-Path $publishDir) {
    try {
        Remove-Item -LiteralPath $publishDir -Recurse -Force
    }
    catch {
        Write-Warning "Could not fully clear $publishDir. Existing locked files may remain until the next run."
    }
}
New-Item -ItemType Directory -Path $publishDir -Force | Out-Null
Copy-Item -Path (Join-Path $stagePublishDir "*") -Destination $publishDir -Recurse -Force

$manifest = [ordered]@{
    app = "AiteProfiles"
    version = $version
    rid = $Rid
    platform = $platform
    publishedAt = (Get-Date).ToString("s")
    exe = "app\AiteProfiles.exe"
}
$manifest | ConvertTo-Json | Set-Content -Path $manifestPath -Encoding UTF8

if (Test-Path $zipPath) {
    Remove-Item -LiteralPath $zipPath -Force
}
Compress-Archive -Path (Join-Path $packageRoot "*") -DestinationPath $zipPath -CompressionLevel Optimal

if (-not $SkipSmoke) {
    Write-Host "Running smoke check..."
    & $smokeScript -ExePath (Join-Path $packageRoot "AiteProfiles.exe")
}

Write-Host ""
Write-Host "Release ready:"
Write-Host "  Publish: $publishDir"
Write-Host "  Portable: $packageRoot"
Write-Host "  Zip: $zipPath"
Write-Host "  Manifest: $manifestPath"
