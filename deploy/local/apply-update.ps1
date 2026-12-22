# Run every minute by the "Foodera Update" task: installs a release the API has downloaded, when the administrator
# pressed "update now" in the panel, or else in the night once the release has waited a week.
param([string]$Root = "C:\Foodera")

$inbox = Join-Path $Root "data\updates"
$request = Join-Path $inbox "install-now"
$asked = Test-Path $request
# One try for each press of the button.
if ($asked) { Remove-Item $request -Force }
$description = Join-Path $inbox "release.json"
if (-not (Test-Path $description) -or -not (Test-Path (Join-Path $inbox "package.zip"))) { return }

if (-not $asked) {
    $hour = (Get-Date).Hour
    if ($hour -lt 4 -or $hour -ge 6 -or (Get-Item $description).LastWriteTime -gt (Get-Date).AddDays(-7)) { return }
    # Once a night: a shift left open would otherwise be asked about every minute.
    $tried = Join-Path $Root "data\logs\update-tried.txt"
    $today = (Get-Date).ToString("yyyy-MM-dd")
    if ((Test-Path $tried) -and (Get-Content $tried -Raw).Trim() -eq $today) { return }
    Set-Content $tried $today -Encoding Ascii
}

. (Join-Path $Root "common.ps1")
Assert-Administrator

$log = Join-Path $Root "data\logs\update.log"
function Write-Log { param([string]$Text) Add-Content $log -Encoding UTF8 -Value "$(Get-Date -Format s)  $Text" }

# Checked and unpacked in a folder that only administrators can change, never where the download arrived.
$staging = Join-Path $Root "staging"
try {
    if (Test-Path $staging) { Remove-Item $staging -Recurse -Force }
    New-Item -ItemType Directory -Path $staging | Out-Null
    foreach ($file in "release.json", "release.sig", "package.zip") { Copy-Item (Join-Path $inbox $file) $staging }

    $release = Test-Release $staging (Join-Path $Root "update-public-key.xml")

    $current = Join-Path $Root "version.txt"
    if ((Test-Path $current) -and ([version]$release.version -le [version](Get-Content $current -Raw).Trim())) {
        Remove-Item (Join-Path $inbox "package.zip") -Force
        return
    }

    # A restaurant in the middle of a shift is not interrupted: the next night tries again.
    $settings = Get-Content (Join-Path $Root "config\appsettings.Local.json") -Raw -Encoding UTF8 | ConvertFrom-Json
    $db = @{}
    foreach ($part in $settings.ConnectionStrings.DefaultConnection -split ";") {
        $name, $value = $part -split "=", 2
        $db[$name] = $value
    }
    $query = Join-Path $staging "open-shifts.sql"
    [IO.File]::WriteAllText($query, 'SELECT count(*) FROM "Shifts" WHERE "IsOpen"')
    $env:PGPASSWORD = $db["Password"]
    try {
        $open = & (Join-Path $Root "pgsql\bin\psql.exe") -h $db["Host"] -p $db["Port"] -U $db["Username"] -d $db["Database"] -t -A -f $query
        if ($LASTEXITCODE -ne 0) { throw "Növbələr yoxlanmadı." }
    }
    finally { Remove-Item Env:PGPASSWORD }
    if ([int]"$open".Trim() -gt 0) { Write-Log "$($release.version): növbə açıqdır, sonraya qaldı."; return }

    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $package = Join-Path $staging "package"
    [IO.Compression.ZipFile]::ExtractToDirectory((Join-Path $staging "package.zip"), $package)

    Write-Log "$($release.version): quraşdırılır."
    # One try per release: the description stays, so the same release is not downloaded again and again.
    Remove-Item (Join-Path $inbox "package.zip") -Force
    # A process of its own, so that its messages can be kept and its failure does not end this script.
    $out = Join-Path $staging "out.txt"
    $err = Join-Path $staging "err.txt"
    $run = Start-Process powershell.exe -Wait -PassThru -NoNewWindow -RedirectStandardOutput $out -RedirectStandardError $err `
        -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File `"$(Join-Path $package 'update.ps1')`" -Root `"$Root`""
    Get-Content $out, $err | Add-Content $log -Encoding UTF8
    if ($run.ExitCode -ne 0) { throw "Yeni versiya quraşdırılmadı." }
    Write-Log "$($release.version): quraşdırıldı."
}
catch {
    Write-Log "Alınmadı: $($_.Exception.Message)"
    # A release that fails the checks is thrown away.
    Remove-Item (Join-Path $inbox "package.zip") -Force -ErrorAction SilentlyContinue
    exit 1
}
finally {
    Remove-Item $staging -Recurse -Force -ErrorAction SilentlyContinue
}
