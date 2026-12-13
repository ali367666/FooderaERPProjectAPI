# Puts a new version over an installation. Run from the NEW package folder, as administrator, outside working hours:
#
#   powershell -ExecutionPolicy Bypass -File .\update.ps1
#
# The data (database, files, settings) is not touched. The previous programs are kept in <Root>\previous.
param([string]$Root = "C:\Foodera")

. (Join-Path $PSScriptRoot "common.ps1")
Assert-Administrator

if (-not (Test-Path (Join-Path $Root "config\appsettings.Local.json"))) { throw "Quraşdırma tapılmadı: $Root. İlk dəfə setup.ps1 işlədin." }
if ((Resolve-Path $PSScriptRoot).Path -eq (Resolve-Path $Root).Path) { throw "Skript yeni paketin qovluğundan işə salınmalıdır." }

Write-Host "Ehtiyat nüsxə alınır..." -ForegroundColor Cyan
& (Join-Path $PSScriptRoot "backup.ps1") -Root $Root

Write-Host "Proqram dayandırılır..." -ForegroundColor Cyan
Stop-FooderaPrograms $Root
Start-Sleep -Seconds 3

$previous = Join-Path $Root "previous"
if (Test-Path $previous) { Remove-Item $previous -Recurse -Force }
New-Item -ItemType Directory -Path $previous | Out-Null

# PostgreSQL itself is not replaced here: a new major version needs the data to be converted.
foreach ($folder in "api", "agent", "web", "node") {
    Move-Item (Join-Path $Root $folder) (Join-Path $previous $folder)
    Copy-Item (Join-Path $PSScriptRoot $folder) (Join-Path $Root $folder) -Recurse
}
# The devices plugged into this computer are written here by hand.
Copy-Item (Join-Path $previous "agent\appsettings.json") (Join-Path $Root "agent\appsettings.json") -Force
foreach ($script in "common.ps1", "backup.ps1") { Copy-Item (Join-Path $PSScriptRoot $script) $Root -Force }

Write-Host "Proqram açılır (baza özü yenilənir)..." -ForegroundColor Cyan
Start-Foodera $Root
if ((Test-Answer "http://localhost:$ApiPort/") -and (Test-Answer "http://localhost:$WebPort/")) {
    Write-Host "Yeniləndi." -ForegroundColor Green
}
else {
    Write-Host "Yeni versiya açılmadı. Log: $Root\data\logs" -ForegroundColor Red
    Write-Host "Köhnə proqram $previous qovluğundadır. Baza artıq yenilənmiş ola bilər, ona görə geri qaytarmaq üçün README-yə baxın." -ForegroundColor Yellow
    exit 1
}
