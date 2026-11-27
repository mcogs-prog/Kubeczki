$ErrorActionPreference = "Stop"
$projDir = $PSScriptRoot
Set-Location $projDir

Write-Host ">>> [1/3] Kompilacja KUBECZKI 4.0.0 (win-x64)..." -ForegroundColor Cyan
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o "$projDir\publish"

$isccPaths = @(
    "C:\Program Files (x86)\Inno Setup 7\ISCC.exe",
    "C:\Program Files\Inno Setup 7\ISCC.exe",
    "C:\Program Files (x86)\Inno Setup 6\ISCC.exe",
    "C:\Program Files\Inno Setup 6\ISCC.exe"
)
$iscc = $isccPaths | Where-Object { Test-Path $_ } | Select-Object -First 1

if ($iscc) {
    Write-Host ">>> [2/3] Budowanie instalatora Inno Setup 4.0.0..." -ForegroundColor Green
    & $iscc "$projDir\Kubeczki_Setup.iss"
}

Write-Host ">>> [3/3] Tworzenie paczki Portable ZIP..." -ForegroundColor Cyan
New-Item -ItemType Directory -Path "$projDir\Installer" -Force | Out-Null
$zipPath = Join-Path $projDir "Installer\Kubeczki-4.0.0-Portable-x64.zip"
if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
Compress-Archive -Path "$projDir\publish\*" -DestinationPath $zipPath

Write-Host "`nGOTOWE! Instalator: $projDir\Installer\Kubeczki-Setup-4.0.0-x64.exe" -ForegroundColor Yellow
