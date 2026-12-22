# Sends the committed code to the central server and installs or updates it. Run on YOUR computer:
#
#   .\deploy\cloud\send.ps1 -Server 1.2.3.4 -FirstTime      (the first installation: the licence keys go too)
#   .\deploy\cloud\send.ps1 -Server 1.2.3.4                 (every later update)
#
# The server's password is asked for by ssh itself and is not kept anywhere.
param(
    [Parameter(Mandatory = $true)][string]$Server,
    [string]$User = "root",
    [string]$KeysFolder = "C:\keys",
    [switch]$FirstTime
)

$ErrorActionPreference = "Stop"
$repo = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
$to = "$User@$Server"

function Assert-Done { if ($LASTEXITCODE -ne 0) { throw "Alınmadı (kod $LASTEXITCODE)." } }

if (git -C $repo status --porcelain --untracked-files=no) {
    Write-Host "DİQQƏT: commit olunmamış dəyişikliklər serverə getməyəcək." -ForegroundColor Yellow
}
$archive = Join-Path $env:TEMP "foodera-cloud.tar.gz"
git -C $repo archive --format=tar.gz -o $archive HEAD; Assert-Done

$files = @($archive)
if ($FirstTime) {
    $key = Join-Path $KeysFolder "license-keys.txt"
    if (-not (Test-Path $key)) { throw "Fayl yoxdur: $key" }
    $files += $key
}
scp $files "${to}:/tmp/"; Assert-Done

$remote = "set -e; B=/opt/foodera; mkdir -p `$B; rm -rf `$B/src.new; mkdir `$B/src.new; tar -xzf /tmp/foodera-cloud.tar.gz -C `$B/src.new; rm -rf `$B/src; mv `$B/src.new `$B/src; rm /tmp/foodera-cloud.tar.gz"
if ($FirstTime) { $remote += "; install -d -m 700 `$B/incoming-keys; mv /tmp/license-keys.txt `$B/incoming-keys/" }
$remote += "; bash `$B/src/deploy/cloud/deploy.sh"
ssh -t $to $remote; Assert-Done
Remove-Item $archive
