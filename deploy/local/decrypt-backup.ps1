# Opens a locked backup (.enc) with the recovery key.
#
#   .\decrypt-backup.ps1 -File C:\Foodera\data\backups\foodera-TARIX.dump.enc -Key E:\IntegraERP-berpa-acari.xml
#
# The opened file is written next to it (without .enc). Delete it when it is no longer needed.
param(
    [Parameter(Mandatory)][string]$File,
    [Parameter(Mandatory)][string]$Key,
    [string]$Output
)

. (Join-Path $PSScriptRoot "common.ps1")

if (-not $Output) {
    if ($File -notlike "*.enc") { throw "Fayl .enc ilə bitməlidir." }
    $Output = $File.Substring(0, $File.Length - 4)
}
if (Test-Path $Output) { throw "Fayl artıq var: $Output" }
try { Unprotect-BackupFile $File $Key $Output }
catch { Remove-Item $Output -Force -ErrorAction SilentlyContinue; throw }
Write-Host "Açıldı: $Output" -ForegroundColor Green
