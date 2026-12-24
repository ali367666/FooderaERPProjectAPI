# Builds the ready-to-install Foodera folder. Run on the DEVELOPER's computer, never in a restaurant.
#
#   .\build-package.ps1 -LicensePublicKeyFile C:\keys\foodera-public.pem
#
# Needs: .NET 8 SDK (or newer), Node.js, and a PostgreSQL folder with bin, lib and share
# (an installed one, or the unpacked "binaries" zip). The restaurant's computer needs none of these.
param(
    [Parameter(Mandatory = $true)][string]$LicensePublicKeyFile,
    [string]$PostgresDir = "C:\Program Files\PostgreSQL\18",
    [string]$NodeExe = (Get-Command node).Source,
    [string]$Output = (Join-Path $PSScriptRoot "package"),
    # The public half of the key releases are signed with (new-update-key.ps1). Without it no automatic updates.
    [string]$UpdatePublicKeyFile,
    # Must grow with every release: restaurants only move to a larger number.
    [string]$Version = (Get-Date -Format "yyyy.M.d.HHmm")
)

$ErrorActionPreference = "Stop"
$repo = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
$web = Join-Path $repo "FrontEndCode"

function Invoke-Step {
    param([string]$Title, [scriptblock]$Command)
    Write-Host "== $Title" -ForegroundColor Cyan
    & $Command
    if ($LASTEXITCODE -ne 0) { throw "$Title alınmadı." }
}

if (-not (Test-Path $LicensePublicKeyFile)) { throw "Açıq açar faylı tapılmadı: $LicensePublicKeyFile" }
if ((Get-Content $LicensePublicKeyFile -Raw) -match "PRIVATE KEY") { throw "Bu GİZLİ açardır. Pakete yalnız açıq (public) açar qoyulur." }
foreach ($part in "bin\initdb.exe", "bin\pg_ctl.exe", "bin\pg_dump.exe", "lib", "share") {
    if (-not (Test-Path (Join-Path $PostgresDir $part))) { throw "PostgreSQL qovluğunda '$part' tapılmadı: $PostgresDir" }
}
if ($UpdatePublicKeyFile) {
    if (-not (Test-Path $UpdatePublicKeyFile)) { throw "Yeniləmə açarı tapılmadı: $UpdatePublicKeyFile" }
    if ((Get-Content $UpdatePublicKeyFile -Raw) -match "<D>") { throw "Bu GİZLİ açardır. Pakete yalnız açıq (public) açar qoyulur." }
}
[void][version]$Version
if (Test-Path $Output) { throw "Qovluq artıq var, silin və ya başqa -Output verin: $Output" }

Invoke-Step "API" { dotnet publish (Join-Path $repo "src\API\API.csproj") -c Release -r win-x64 --self-contained -o (Join-Path $Output "api") --nologo -v quiet }
Invoke-Step "DeviceAgent" { dotnet publish (Join-Path $repo "src\DeviceAgent\DeviceAgent.csproj") -c Release -r win-x64 --self-contained -o (Join-Path $Output "agent") --nologo -v quiet }

# The developer's secrets must never leave this computer.
if (Get-ChildItem $Output -Recurse -Filter "appsettings.Development.json") { throw "Paketdə appsettings.Development.json var - yığım dayandırıldı." }

Push-Location $web
try {
    # {host} is replaced in the browser by the address the app was opened with, so every terminal finds the API.
    $env:FOODERA_STANDALONE = "1"
    $env:NEXT_PUBLIC_API_URL = "http://{host}:5167/api"
    if (-not (Test-Path "node_modules")) { Invoke-Step "npm ci" { npm ci --no-audit --no-fund } }
    Invoke-Step "Veb tətbiq" { npm run build }
}
finally {
    Remove-Item Env:FOODERA_STANDALONE, Env:NEXT_PUBLIC_API_URL -ErrorAction SilentlyContinue
    Pop-Location
}

$webOut = Join-Path $Output "web"
$standalone = Join-Path $web ".next\standalone"
Copy-Item $standalone $webOut -Recurse
# Next leaves these two out of the standalone folder on purpose.
Copy-Item (Join-Path $web ".next\static") (Join-Path $webOut ".next\static") -Recurse
Copy-Item (Join-Path $web "public") (Join-Path $webOut "public") -Recurse
Get-ChildItem $webOut -Force -Filter ".env*" | Remove-Item -Force

New-Item -ItemType Directory -Force -Path (Join-Path $Output "node"), (Join-Path $Output "pgsql") | Out-Null
Copy-Item $NodeExe (Join-Path $Output "node\node.exe")
foreach ($folder in "bin", "lib", "share") {
    Copy-Item (Join-Path $PostgresDir $folder) (Join-Path $Output "pgsql\$folder") -Recurse
}

# PostgreSQL needs the Visual C++ runtime, which a freshly installed Windows may lack: it travels beside its programs.
foreach ($dll in "vcruntime140.dll", "vcruntime140_1.dll", "msvcp140.dll") {
    Copy-Item (Join-Path $env:SystemRoot "System32\$dll") (Join-Path $Output "pgsql\bin") -Force
}

Copy-Item $LicensePublicKeyFile (Join-Path $Output "license-public-key.pem")
if ($UpdatePublicKeyFile) { Copy-Item $UpdatePublicKeyFile (Join-Path $Output "update-public-key.xml") }
Set-Content (Join-Path $Output "version.txt") -Encoding Ascii -Value $Version
foreach ($script in "common.ps1", "setup.ps1", "update.ps1", "apply-update.ps1", "backup.ps1", "decrypt-backup.ps1", "new-backup-key.ps1", "connect-cloud.ps1", "https.ps1", "https-proxy.js", "uninstall.ps1", "pos-exit.ps1", "README.md") {
    Copy-Item (Join-Path $PSScriptRoot $script) $Output
}

# So that nobody has to type a command in a restaurant: double click and answer "Yes" to Windows.
Set-Content (Join-Path $Output "qurasdir.cmd") -Encoding Ascii -Value @(
    "@echo off",
    "net session >nul 2>&1 || (powershell -NoProfile -Command `"Start-Process -FilePath '%~f0' -Verb RunAs`" & exit /b)",
    "powershell -NoProfile -ExecutionPolicy Bypass -NoExit -File `"%~dp0setup.ps1`""
)

Set-Content (Join-Path $Output "yenile.cmd") -Encoding Ascii -Value @(
    "@echo off",
    "net session >nul 2>&1 || (powershell -NoProfile -Command `"Start-Process -FilePath '%~f0' -Verb RunAs`" & exit /b)",
    "powershell -NoProfile -ExecutionPolicy Bypass -File `"%~dp0update.ps1`"",
    "pause"
)

# For when the cloud could not be reached during the installation.
Set-Content (Join-Path $Output "buluda-qos.cmd") -Encoding Ascii -Value @(
    "@echo off",
    "net session >nul 2>&1 || (powershell -NoProfile -Command `"Start-Process -FilePath '%~f0' -Verb RunAs`" & exit /b)",
    "powershell -NoProfile -ExecutionPolicy Bypass -File `"%~dp0connect-cloud.ps1`"",
    "pause"
)

# After the server's IP address has changed: a new server certificate. The devices keep trusting the same authority.
Set-Content (Join-Path $Output "https-yenile.cmd") -Encoding Ascii -Value @(
    "@echo off",
    "net session >nul 2>&1 || (powershell -NoProfile -Command `"Start-Process -FilePath '%~f0' -Verb RunAs`" & exit /b)",
    "powershell -NoProfile -ExecutionPolicy Bypass -Command `". '%~dp0common.ps1'; Remove-Item 'C:\Foodera\https\server.pfx' -ErrorAction SilentlyContinue; Stop-ScheduledTask -TaskName `$HttpsTask; Enable-Https 'C:\Foodera' '%~dp0.'; Start-ScheduledTask -TaskName `$HttpsTask`"",
    "pause"
)

# Run on every till, by the user who works there: no administrator, or it would be set up for the wrong user.
Set-Content (Join-Path $Output "kassa-cixis.cmd") -Encoding Ascii -Value @(
    "@echo off",
    "powershell -NoProfile -ExecutionPolicy Bypass -File `"%~dp0pos-exit.ps1`"",
    "pause"
)

Set-Content (Join-Path $Output "sil.cmd") -Encoding Ascii -Value @(
    "@echo off",
    "cd /d %TEMP%",
    "powershell -NoProfile -ExecutionPolicy Bypass -NoExit -File `"%~dp0uninstall.ps1`""
)

Write-Host ""
Write-Host "Paket hazırdır: $Output" -ForegroundColor Green
