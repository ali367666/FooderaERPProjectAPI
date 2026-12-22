# Removes Integra ERP from this computer. Run from the PACKAGE folder, as administrator:
#
#   powershell -ExecutionPolicy Bypass -File .\uninstall.ps1
#
# DELETES the database and everything else under <Root>. First a last backup is put on the desktop.
param(
    [string]$Root = "C:\Foodera",
    # Only when nothing is worth keeping, or a half-made installation cannot be backed up.
    [switch]$NoBackup
)

. (Join-Path $PSScriptRoot "common.ps1")
Assert-Administrator

# Never delete a folder that is not a Foodera installation (a mistyped -Root, a whole drive).
if (-not (Test-Path $Root)) { Write-Host "Qovluq yoxdur: $Root. Yalnız xidmətlər silinəcək." -ForegroundColor Yellow }
elseif (-not ((Test-Path (Join-Path $Root "pgsql\bin\pg_ctl.exe")) -or (Test-Path (Join-Path $Root "api\API.exe")))) {
    throw "Bu qovluq Integra ERP quraşdırmasına oxşamır, heç nə silinmədi: $Root"
}
$full = [IO.Path]::GetFullPath($Root).TrimEnd('\')
if ((Get-Location).Path.StartsWith($full, [StringComparison]::OrdinalIgnoreCase) -or $PSScriptRoot.StartsWith($full, [StringComparison]::OrdinalIgnoreCase)) {
    throw "Skript $Root qovluğunun içindən yox, paket qovluğundan işə salınmalıdır."
}

Write-Host "Bu kompüterdən Integra ERP BÜTÜN MƏLUMATLARI ilə silinəcək: $Root" -ForegroundColor Red
if ((Read-Host "Davam etmək üçün SIL yazın") -cne "SIL") { Write-Host "Heç nə silinmədi."; return }

# A half-removed installation (its database service already gone) cannot be backed up: go on and remove the rest.
if (-not $NoBackup -and -not (Get-Service $PostgresService -ErrorAction SilentlyContinue)) {
    Write-Host "Verilənlər bazası xidməti yoxdur: ehtiyat nüsxə alınmır, qalan hissə silinir." -ForegroundColor Yellow
    $NoBackup = $true
}
if (-not $NoBackup -and (Test-Path (Join-Path $Root "config\appsettings.Local.json"))) {
    Write-Host "Son ehtiyat nüsxə alınır..." -ForegroundColor Cyan
    Start-Service $PostgresService
    & (Join-Path $PSScriptRoot "backup.ps1") -Root $Root -KeepPlain
    # It holds the settings with their passwords: delete it once it is no longer needed.
    $desktop = Join-Path ([Environment]::GetFolderPath("Desktop")) "IntegraERP-son-nusxe"
    New-Item -ItemType Directory -Force -Path $desktop | Out-Null
    foreach ($kind in "foodera-*.dump", "foodera-*.zip") {
        Get-ChildItem (Join-Path $Root "data\backups") -Filter $kind | Sort-Object Name -Descending |
            Select-Object -First 1 | Copy-Item -Destination $desktop
    }
    Write-Host "Nüsxə masaüstündədir: $desktop" -ForegroundColor Green
}

Write-Host "Xidmətlər silinir..." -ForegroundColor Cyan
foreach ($task in $WebTask, $BackupTask, $UpdateTask, $HttpsTask) {
    Stop-ScheduledTask -TaskName $task -ErrorAction SilentlyContinue
    Unregister-ScheduledTask -TaskName $task -Confirm:$false -ErrorAction SilentlyContinue
}
$node = Join-Path $full "node\node.exe"
Get-Process node -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $node } | Stop-Process -Force
# The database last: the API uses it.
foreach ($service in $ApiService, $AgentService, $PostgresService) {
    if (Get-Service $service -ErrorAction SilentlyContinue) {
        Stop-Service $service -Force -ErrorAction SilentlyContinue
        Invoke-Tool sc.exe @("delete", $service)
    }
}
Remove-NetFirewallRule -DisplayName "Foodera" -ErrorAction SilentlyContinue
Remove-NetFirewallRule -DisplayName $HttpsTask -ErrorAction SilentlyContinue
# The authority this installation made is no longer trusted by this computer.
Get-ChildItem Cert:\LocalMachine\My, Cert:\LocalMachine\Root |
    Where-Object { $_.Subject -eq "CN=Integra ERP $($env:COMPUTERNAME.ToLowerInvariant()) CA" } |
    Remove-Item -ErrorAction SilentlyContinue

if (Test-Path $Root) {
    Write-Host "Fayllar silinir..." -ForegroundColor Cyan
    # A stopped program may hold its files for a few seconds more.
    foreach ($attempt in 1..10) {
        Remove-Item $Root -Recurse -Force -ErrorAction SilentlyContinue
        if (-not (Test-Path $Root)) { break }
        Start-Sleep -Seconds 3
    }
    if (Test-Path $Root) { throw "Bəzi fayllar silinmədi: $Root. Kompüteri yenidən başladıb skripti təkrar işə salın." }
}

Write-Host ""
Write-Host "Integra ERP silindi." -ForegroundColor Green
