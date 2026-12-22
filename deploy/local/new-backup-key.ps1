# Makes the recovery key for backups. Run once, as administrator (setup.ps1 does it).
#
#   .\new-backup-key.ps1
#
# This computer keeps only the PUBLIC half, with which backups are locked. The PRIVATE half, needed to read a backup,
# is saved once into a file on the desktop: move it to a USB stick or another computer and delete it from here.
# Whoever has that file can read every backup, and without it no backup can be opened.
param(
    [string]$Root = $PSScriptRoot,
    [string]$Output = (Join-Path ([Environment]::GetFolderPath("Desktop")) "IntegraERP-berpa-acari.xml"),
    [switch]$Replace
)

. (Join-Path $PSScriptRoot "common.ps1")
Assert-Administrator

$public = Join-Path $Root $BackupKeyFile
if ((Test-Path $public) -and -not $Replace) {
    Write-Host "Bərpa açarı artıq var. Yenisini yaratmaq üçün -Replace yazın (köhnə nüsxələr köhnə açarla açılır)." -ForegroundColor Yellow
    return
}

$rsa = New-Object Security.Cryptography.RSACryptoServiceProvider(3072)
try {
    [IO.File]::WriteAllText($public, $rsa.ToXmlString($false), (New-Object Text.UTF8Encoding($false)))
    [IO.File]::WriteAllText($Output, $rsa.ToXmlString($true), (New-Object Text.UTF8Encoding($false)))
}
finally { $rsa.Dispose() }

Write-Host ""
Write-Host "Ehtiyat nüsxələrin bərpa açarı yaradıldı: $Output" -ForegroundColor Green
Write-Host "  1. Bu faylı USB-yə və ya başqa kompüterə köçürün." -ForegroundColor Yellow
Write-Host "  2. Sonra bu kompüterdən SİLİN. Faylı tapan hər kəs nüsxələri oxuya bilər." -ForegroundColor Yellow
Write-Host "  3. İtirsəniz, nüsxələri heç kim aça bilməz." -ForegroundColor Yellow
