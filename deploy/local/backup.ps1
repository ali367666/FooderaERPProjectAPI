# Foodera backup: the database, the uploaded files, the keys and the settings.
#   .\backup.ps1            -> one backup now into data\backups (keeps the last 14)
#   .\backup.ps1 -Schedule  -> a daily Windows task at 03:00, also run at the next start if the computer was off
# Files are locked with the public key in config\backup-public-key.xml (see new-backup-key.ps1) and end in .enc.
param(
    [switch]$Schedule,
    # Leaves the files readable as well (an update needs the dump to put the old version back).
    [switch]$KeepPlain,
    [string]$Root = $PSScriptRoot
)

. (Join-Path $PSScriptRoot "common.ps1")
Assert-Administrator

if ($Schedule) {
    $action = New-ScheduledTaskAction -Execute "powershell.exe" -Argument "-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`""
    $trigger = New-ScheduledTaskTrigger -Daily -At 3am
    $principal = New-ScheduledTaskPrincipal -UserId "S-1-5-18" -LogonType ServiceAccount
    $settings = New-ScheduledTaskSettingsSet -StartWhenAvailable -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries
    Register-ScheduledTask -TaskName $BackupTask -Action $action -Trigger $trigger -Principal $principal -Settings $settings -Force | Out-Null
    Write-Host "Gündəlik ehtiyat nüsxə saat 03:00 üçün quruldu." -ForegroundColor Green
    return
}

$config = Get-Content (Join-Path $Root "config\appsettings.Local.json") -Raw | ConvertFrom-Json
$db = @{}
foreach ($part in $config.ConnectionStrings.DefaultConnection -split ";") {
    $name, $value = $part -split "=", 2
    $db[$name] = $value
}

$backups = Join-Path $Root "data\backups"
$stamp = Get-Date -Format "yyyyMMdd-HHmmss"
$env:PGPASSWORD = $db["Password"]
try {
    Invoke-Tool (Join-Path $Root "pgsql\bin\pg_dump.exe") @("-h", $db["Host"], "-p", $db["Port"], "-U", $db["Username"],
        "-Fc", "-f", (Join-Path $backups "foodera-$stamp.dump"), $db["Database"])
}
finally {
    Remove-Item Env:PGPASSWORD
}
# Without the keys the saved mail passwords cannot be read, without the files the pictures are lost.
Compress-Archive -Path (Join-Path $Root "data\files"), (Join-Path $Root "data\keys"), (Join-Path $Root "config") `
    -DestinationPath (Join-Path $backups "foodera-$stamp.zip")

$publicKey = Join-Path $Root $BackupKeyFile
if (Test-Path $publicKey) {
    foreach ($name in "foodera-$stamp.dump", "foodera-$stamp.zip") {
        $file = Join-Path $backups $name
        if ($KeepPlain) { Copy-Item $file "$file.tmp"; [void](Protect-BackupFile "$file.tmp" $publicKey); Move-Item "$file.tmp.enc" "$file.enc" -Force }
        else { [void](Protect-BackupFile $file $publicKey) }
    }
}
else {
    Write-Host "DİQQƏT: ehtiyat nüsxə şifrələnmədi (config\backup-public-key.xml yoxdur). new-backup-key.ps1 işlədin." -ForegroundColor Yellow
}

# Keep the newest 14 of each kind.
foreach ($kind in "*.dump", "*.zip", "*.dump.enc", "*.zip.enc") {
    Get-ChildItem $backups -Filter "foodera-$kind" | Sort-Object Name -Descending |
        Select-Object -Skip 14 | Remove-Item -Force
}

Write-Host "Ehtiyat nüsxə: $backups\foodera-$stamp" -ForegroundColor Green
