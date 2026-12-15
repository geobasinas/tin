# Publishes Tin for one architecture and builds its installer.
#   pwsh build/package.ps1 -Arch x64 -Version 1.0.0
# Needs the .NET SDK and, for the installer, Inno Setup 6 (iscc).
param(
    [ValidateSet('x64', 'arm64')] [string] $Arch = 'x64',
    [string] $Version = '1.0.0',
    [string] $UpdateUrl = '',
    [switch] $SkipInstaller
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$platform = if ($Arch -eq 'arm64') { 'ARM64' } else { 'x64' }
$out = Join-Path $root "artifacts\publish\$Arch"

if (Test-Path $out) { Remove-Item $out -Recurse -Force }
dotnet publish (Join-Path $root 'src\Tin.App\Tin.App.csproj') -c Release -r "win-$Arch" "-p:Platform=$platform" `
    "-p:Version=$Version" "-p:TinUpdateUrl=$UpdateUrl" -o $out
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed.' }

if ($SkipInstaller) { return }

$iscc = (Get-Command iscc -ErrorAction SilentlyContinue).Source
if (-not $iscc) {
    $iscc = @("${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe") |
        Where-Object { Test-Path $_ } | Select-Object -First 1
}
if (-not $iscc) { throw 'Inno Setup 6 (iscc) was not found.' }

& $iscc "/DAppVersion=$Version" "/DArch=$Arch" "/DSourceDir=$out" (Join-Path $root 'installer\Tin.iss')
if ($LASTEXITCODE -ne 0) { throw 'Inno Setup failed.' }
