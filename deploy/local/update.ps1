# Puts a new version over an installation. Run from the NEW package folder, as administrator, outside working hours:
#
#   powershell -ExecutionPolicy Bypass -File .\update.ps1
#
# A copy of the data is taken first. If the new version does not start, the programs and the database are put back.
# The previous programs are kept in <Root>\previous.
param([string]$Root = "C:\Foodera")

. (Join-Path $PSScriptRoot "common.ps1")
Assert-Administrator

if (-not (Test-Path (Join-Path $Root "config\appsettings.Local.json"))) { throw "Quraşdırma tapılmadı: $Root. İlk dəfə setup.ps1 işlədin." }
if ((Resolve-Path $PSScriptRoot).Path -eq (Resolve-Path $Root).Path) { throw "Skript yeni paketin qovluğundan işə salınmalıdır." }

Write-Host "Proqram dayandırılır..." -ForegroundColor Cyan
Stop-FooderaPrograms $Root
Start-Sleep -Seconds 3

# Taken with the programs stopped, so putting it back loses no sale.
Write-Host "Ehtiyat nüsxə alınır..." -ForegroundColor Cyan
try {
    & (Join-Path $PSScriptRoot "backup.ps1") -Root $Root -KeepPlain
}
catch {
    Start-Foodera $Root
    throw
}
$dump = Get-ChildItem (Join-Path $Root "data\backups") -Filter "foodera-*.dump" | Sort-Object Name -Descending | Select-Object -First 1

$previous = Join-Path $Root "previous"
if (Test-Path $previous) { Remove-Item $previous -Recurse -Force }
New-Item -ItemType Directory -Path $previous | Out-Null

$moved = @()
$started = $false
try {
    # PostgreSQL itself is not replaced here: a new major version needs the data to be converted.
    foreach ($folder in "api", "agent", "web", "node") {
        Move-Item (Join-Path $Root $folder) (Join-Path $previous $folder)
        $moved += $folder
        Copy-Item (Join-Path $PSScriptRoot $folder) (Join-Path $Root $folder) -Recurse
    }
    # The devices plugged into this computer are written here by hand.
    Copy-Item (Join-Path $previous "agent\appsettings.json") (Join-Path $Root "agent\appsettings.json") -Force
    Enable-Updates $Root $PSScriptRoot
    try { Enable-Https $Root $PSScriptRoot }
    catch { Write-Host "DİQQƏT: https qurulmadı: $($_.Exception.Message)" -ForegroundColor Yellow }
    Protect-Installation $Root

    Write-Host "Proqram açılır (baza özü yenilənir)..." -ForegroundColor Cyan
    $started = $true
    Start-Foodera $Root
    if (-not ((Test-Answer "http://localhost:$ApiPort/") -and (Test-Answer "http://localhost:$WebPort/"))) {
        throw "Yeni versiya açılmadı."
    }
}
catch {
    Write-Host "Alınmadı: $($_.Exception.Message) Köhnə versiya qaytarılır..." -ForegroundColor Red
    Stop-FooderaPrograms $Root
    Start-Sleep -Seconds 3
    foreach ($folder in $moved) {
        Remove-Item (Join-Path $Root $folder) -Recurse -Force -ErrorAction SilentlyContinue
        Move-Item (Join-Path $previous $folder) (Join-Path $Root $folder)
    }
    # The new version may have changed the tables before it failed.
    if ($started) { Restore-Database $Root $dump.FullName }
    Start-Foodera $Root
    Remove-PlainBackups $Root
    Write-Host "Köhnə versiya qaytarıldı. Log: $Root\data\logs" -ForegroundColor Yellow
    exit 1
}

Remove-SeedPassword $Root
# The copy kept for putting the old version back is no longer needed; the locked backup stays.
Remove-PlainBackups $Root
foreach ($script in "common.ps1", "backup.ps1", "decrypt-backup.ps1", "new-backup-key.ps1", "connect-cloud.ps1", "https.ps1") { Copy-Item (Join-Path $PSScriptRoot $script) $Root -Force }
$version = Join-Path $PSScriptRoot "version.txt"
if (Test-Path $version) { Copy-Item $version $Root -Force }
Write-Host "Yeniləndi." -ForegroundColor Green
exit 0
