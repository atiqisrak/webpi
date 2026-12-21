# Builds a Contwist release into dist\:
#   dist\Contwist.exe                single-file app, runs on any Windows 10/11 x64 PC
#   dist\Contwist-<ver>-portable.zip   the same exe, zipped for sharing
#   dist\Contwist-Setup-<ver>.exe      installer (only if Inno Setup 6 is installed)
#
#   powershell -ExecutionPolicy Bypass -File build.ps1 [-SkipTests]

param([switch]$SkipTests)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

$version = ([xml](Get-Content Directory.Build.props)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
$dist = Join-Path $PSScriptRoot 'dist'

if (-not $SkipTests) {
    Write-Host "Running tests..." -ForegroundColor Cyan
    dotnet test --project tests/WebPi.Core.Tests/WebPi.Core.Tests.csproj -p:Platform=x64
    if ($LASTEXITCODE) { throw "Tests failed" }
}

Write-Host "Publishing Contwist $version..." -ForegroundColor Cyan
if (Test-Path $dist) { Remove-Item $dist -Recurse -Force }
dotnet publish src/WebPi.App/WebPi.App.csproj -c Release -p:Platform=x64 -o $dist
if ($LASTEXITCODE) { throw "Publish failed" }

$zip = Join-Path $dist "Contwist-$version-portable.zip"
Compress-Archive -Path (Join-Path $dist 'Contwist.exe') -DestinationPath $zip -CompressionLevel Optimal

$iscc = @(
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
) | Where-Object { Test-Path $_ } | Select-Object -First 1

if ($iscc) {
    Write-Host "Building installer..." -ForegroundColor Cyan
    & $iscc /Q "/DAppVersion=$version" installer\WebPi.iss
    if ($LASTEXITCODE) { throw "Installer build failed" }
} else {
    Write-Host "Inno Setup 6 not found - skipping installer (winget install JRSoftware.InnoSetup)" -ForegroundColor Yellow
}

Write-Host "`nDone:" -ForegroundColor Green
Get-ChildItem $dist -File | ForEach-Object { "  {0,-32} {1,8:N1} MB" -f $_.Name, ($_.Length / 1MB) }
