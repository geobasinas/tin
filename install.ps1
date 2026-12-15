# Installs the latest Tin release for the current user. No administrator rights needed.
#   irm https://raw.githubusercontent.com/geobasinas/tin/main/install.ps1 | iex
$ErrorActionPreference = 'Stop'
$repo = 'geobasinas/tin'

$isArm = $env:PROCESSOR_ARCHITECTURE -eq 'ARM64' -or $env:PROCESSOR_ARCHITEW6432 -eq 'ARM64'
$arch = if ($isArm) { 'arm64' } else { 'x64' }

$release = Invoke-RestMethod "https://api.github.com/repos/$repo/releases/latest" -Headers @{ 'User-Agent' = 'tin-installer' }
$asset = $release.assets | Where-Object { $_.name -like "Tin-*-$arch-setup.exe" } | Select-Object -First 1
if (-not $asset) { throw "No $arch installer found in release $($release.tag_name)." }

$setup = Join-Path $env:TEMP $asset.name
Write-Host "Downloading $($asset.name)..."
Invoke-WebRequest $asset.browser_download_url -OutFile $setup -UseBasicParsing

Write-Host 'Installing...'
$process = Start-Process $setup -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART' -Wait -PassThru
Remove-Item $setup -ErrorAction SilentlyContinue
if ($process.ExitCode -ne 0) { throw "Installer exited with code $($process.ExitCode)." }
Write-Host "Tin $($release.tag_name) is installed. Press Shift twice to open it."
