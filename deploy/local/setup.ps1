# First installation on a restaurant's computer. Run ONCE, from the package folder, as administrator:
#
#   powershell -ExecutionPolicy Bypass -File .\setup.ps1
#
# Afterwards everything starts by itself when the computer is switched on.
param(
    [string]$Root = "C:\Foodera",
    [int]$DbPort = 5432,
    # Only when a printer or scale is plugged into this computer by USB or COM.
    [switch]$WithDeviceAgent,
    # A server with no cloud (tests): makes a platform administrator on it. A real restaurant has none.
    [switch]$WithAdministrator,
    # The central panel's address and the one-time code made there; asked for when not given.
    [string]$CloudUrl,
    [string]$PairingCode,
    # For an unattended installation (tests); otherwise the administrator is asked for.
    [string]$AdminUser,
    [string]$AdminEmail,
    [string]$AdminName,
    [string]$AdminPassword
)

. (Join-Path $PSScriptRoot "common.ps1")
Assert-Administrator

$config = Join-Path $Root "config\appsettings.Local.json"
if (Test-Path $config) { throw "Integra ERP artıq quraşdırılıb ($Root). Yeni versiya üçün update.ps1 işlədin." }
foreach ($port in $DbPort, $ApiPort, $WebPort) {
    if (Get-NetTCPConnection -State Listen -LocalPort $port -ErrorAction SilentlyContinue) {
        throw "Port $port məşğuldur. Onu tutan proqramı dayandırın (baza portu üçün -DbPort verə bilərsiniz)."
    }
}

if (-not $WithAdministrator -and -not $AdminUser) {
    # No account is made here: the company, its administrator and everything else come from the cloud.
}
elseif ($AdminUser) {
    $adminUser = $AdminUser; $adminEmail = $AdminEmail; $adminName = $AdminName; $adminPassword = $AdminPassword
}
else {
    Write-Host "Bu serverin administrator hesabı yaradılacaq." -ForegroundColor Cyan
    $adminUser = Read-Host "İstifadəçi adı"
    $adminEmail = Read-Host "E-poçt"
    $adminName = Read-Host "Ad, soyad"
    $secure = Read-Host "Parol (ən azı 6 simvol, hərf və rəqəm)" -AsSecureString
    $adminPassword = (New-Object System.Net.NetworkCredential("", $secure)).Password
}
if (($WithAdministrator -or $AdminUser) -and (-not $adminUser -or -not $adminEmail -or $adminPassword.Length -lt 6 -or $adminPassword -notmatch "\d" -or $adminPassword -cnotmatch "[a-zəğıöşüç]")) {
    throw "Ad, e-poçt boş olmamalı; parolda ən azı 6 simvol, kiçik hərf və rəqəm olmalıdır."
}

function New-Secret {
    param([int]$Bytes = 32)
    $buffer = New-Object byte[] $Bytes
    [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($buffer)
    return ([Convert]::ToBase64String($buffer) -replace "[+/=]", "x")
}

Write-Host "Fayllar köçürülür..." -ForegroundColor Cyan
New-Item -ItemType Directory -Force -Path $Root | Out-Null
foreach ($folder in "api", "agent", "web", "node", "pgsql") {
    Copy-Item (Join-Path $PSScriptRoot $folder) (Join-Path $Root $folder) -Recurse -Force
}
foreach ($script in "common.ps1", "backup.ps1", "decrypt-backup.ps1", "new-backup-key.ps1", "connect-cloud.ps1", "https.ps1", "version.txt") { Copy-Item (Join-Path $PSScriptRoot $script) $Root -Force }

$data = Join-Path $Root "data"
$pgData = Join-Path $data "pg"
$files = Join-Path $data "files"
$keys = Join-Path $data "keys"
$logs = Join-Path $data "logs"
New-Item -ItemType Directory -Force -Path (Join-Path $Root "config"), $pgData, $files, $keys, $logs, (Join-Path $data "backups") | Out-Null

# Rights. A folder made under C:\ can by default be changed by every user, who could then swap a program a service runs.
# Well-known ids are used so that this also works on a Windows in another language.
$admins = "*S-1-5-32-544"; $system = "*S-1-5-18"; $users = "*S-1-5-32-545"
$localService = "*S-1-5-19"; $networkService = "*S-1-5-20"
$me = [Security.Principal.WindowsIdentity]::GetCurrent().Name
Invoke-Tool icacls @($Root, "/inheritance:r", "/grant:r", "${admins}:(OI)(CI)F", "${system}:(OI)(CI)F", "${users}:(OI)(CI)RX", "/Q")
# The database, the backups and the settings (they hold passwords) are closed to ordinary users.
foreach ($private in $data, (Join-Path $Root "config")) {
    Invoke-Tool icacls @($private, "/inheritance:r", "/grant:r", "${admins}:(OI)(CI)F", "${system}:(OI)(CI)F", "/Q")
}
# What the API itself may read and write is granted below (Protect-Installation), once its service exists.
Invoke-Tool icacls @($data, "/grant", "${networkService}:RX", "/Q")
# initdb drops the administrator rights of whoever runs it, so that account needs the folder by name.
Invoke-Tool icacls @($pgData, "/grant", "${networkService}:(OI)(CI)M", "${me}:(OI)(CI)F", "/Q")

Write-Host "Verilənlər bazası yaradılır..." -ForegroundColor Cyan
$dbPassword = New-Secret 24
$bin = Join-Path $Root "pgsql\bin"
$passwordFile = Join-Path $pgData "..\pw.tmp"
[IO.File]::WriteAllText($passwordFile, $dbPassword)
Invoke-Tool icacls @($passwordFile, "/grant", "${me}:R", "/Q")
try {
    # ICU so that upper and lower case of Azerbaijani letters are understood.
    # --locale: without it initdb takes Windows' own and refuses one with a non-ASCII name ("Turkish_Türkiye.1252").
    Invoke-Tool (Join-Path $bin "initdb.exe") @("-D", $pgData, "-U", "postgres", "--pwfile=$passwordFile",
        "--auth=scram-sha-256", "--encoding=UTF8", "--locale-provider=icu", "--icu-locale=en-US", "--locale=`"English_United States.1252`"")
}
finally {
    Remove-Item $passwordFile -Force
}
# Only this computer may connect to the database.
Add-Content (Join-Path $pgData "postgresql.conf") "`r`nlisten_addresses = 'localhost'`r`nport = $DbPort"
Invoke-Tool (Join-Path $bin "pg_ctl.exe") @("register", "-N", $PostgresService, "-D", $pgData, "-U", "NT AUTHORITY\NetworkService", "-S", "auto")
Start-Service $PostgresService

$env:PGPASSWORD = $dbPassword
try {
    $ready = $false
    foreach ($attempt in 1..30) {
        & (Join-Path $bin "pg_isready.exe") -h 127.0.0.1 -p $DbPort | Out-Null
        if ($LASTEXITCODE -eq 0) { $ready = $true; break }
        Start-Sleep -Seconds 2
    }
    if (-not $ready) { throw "Verilənlər bazası açılmadı. Windows Event Viewer-ə baxın." }
    Invoke-Tool (Join-Path $bin "createdb.exe") @("-h", "127.0.0.1", "-p", "$DbPort", "-U", "postgres", "foodera")
}
finally {
    Remove-Item Env:PGPASSWORD
}

$settings = [ordered]@{
    Urls              = "http://0.0.0.0:$ApiPort"
    ConnectionStrings = @{ DefaultConnection = "Host=127.0.0.1;Port=$DbPort;Database=foodera;Username=postgres;Password=$dbPassword" }
    Database          = @{ MigrateOnStartup = $true }
    Deployment        = @{ Mode = "Local" }
    Licensing         = @{ PublicKeyPem = (Get-Content (Join-Path $PSScriptRoot "license-public-key.pem") -Raw).ToString() }
    Jwt               = @{ Secret = (New-Secret 48) }
    DataProtection    = @{ KeysPath = $keys }
    Files             = @{ LocalPath = $files }
    Minio             = @{ Endpoint = "localhost"; PublicEndpoint = "{host}:$ApiPort"; Bucket = "foodera-files"; UseSSL = "false" }
    # Replaces the second log target of appsettings.json (a Seq server, which a restaurant does not have) with a file.
    Serilog           = @{ WriteTo = @{ "1" = @{ Name = "File"; Args = @{ path = (Join-Path $logs "api-.log"); rollingInterval = "Day"; retainedFileCountLimit = 14 } } } }
}
if ($adminPassword) {
    $settings.Seed = @{ SuperAdminUserName = $adminUser; SuperAdminEmail = $adminEmail; SuperAdminPassword = $adminPassword; SuperAdminFullName = $adminName }
}
[IO.File]::WriteAllText($config, ($settings | ConvertTo-Json -Depth 8), (New-Object Text.UTF8Encoding($false)))

Write-Host "Xidmətlər qurulur..." -ForegroundColor Cyan
Invoke-Tool sc.exe @("create", $ApiService, "binPath=", "`"$Root\api\API.exe`"", "start=", "auto",
    "obj=", "NT SERVICE\$ApiService", "depend=", $PostgresService, "DisplayName=", "Integra ERP API")
Invoke-Tool sc.exe @("failure", $ApiService, "reset=", "86400", "actions=", "restart/5000/restart/15000/restart/60000")

if ($WithDeviceAgent) {
    Invoke-Tool sc.exe @("create", $AgentService, "binPath=", "`"$Root\agent\Foodera.DeviceAgent.exe`"", "start=", "auto", "DisplayName=", "Integra ERP cihaz proqramı")
    Invoke-Tool sc.exe @("failure", $AgentService, "reset=", "86400", "actions=", "restart/5000/restart/15000/restart/60000")
}

Enable-Updates $Root $PSScriptRoot
Protect-Installation $Root

$action = New-ScheduledTaskAction -Execute "$Root\node\node.exe" -Argument "`"$Root\web\server.js`"" -WorkingDirectory "$Root\web"
$trigger = New-ScheduledTaskTrigger -AtStartup
$principal = New-ScheduledTaskPrincipal -UserId "S-1-5-19" -LogonType ServiceAccount
# Without "no time limit" Windows stops a task after three days.
$taskSettings = New-ScheduledTaskSettingsSet -ExecutionTimeLimit ([TimeSpan]::Zero) -RestartCount 10 -RestartInterval (New-TimeSpan -Minutes 1) -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries
Register-ScheduledTask -TaskName $WebTask -Action $action -Trigger $trigger -Principal $principal -Settings $taskSettings -Force | Out-Null

New-NetFirewallRule -DisplayName "Foodera" -Direction Inbound -Protocol TCP -LocalPort $ApiPort, $WebPort -Action Allow -Profile Private, Domain -RemoteAddress LocalSubnet | Out-Null

# The other monitors find this computer by its name: Windows answers to it only on a network marked private.
try {
    Get-NetConnectionProfile | Where-Object NetworkCategory -eq "Public" | Set-NetConnectionProfile -NetworkCategory Private
    # "Network Discovery", by its resource id so that any language of Windows finds it.
    Get-NetFirewallRule -Group "@FirewallAPI.dll,-32752" | Where-Object { "$($_.Profile)" -match "Private" } | Enable-NetFirewallRule
}
catch { Write-Host "DİQQƏT: kompüter yerli şəbəkədə adı ilə görünməyə bilər: $($_.Exception.Message)" -ForegroundColor Yellow }

try { Enable-Https $Root $PSScriptRoot }
catch { Write-Host "DİQQƏT: https qurulmadı: $($_.Exception.Message)" -ForegroundColor Yellow }

Start-Foodera $Root
if (-not (Test-Answer "http://localhost:$ApiPort/")) { throw "API açılmadı. Log: $logs" }
if (-not (Test-Answer "http://localhost:$WebPort/")) { throw "Veb tətbiq açılmadı." }

# The first administrator exists now; its password is not kept in the settings.
Remove-SeedPassword $Root

if (-not $adminPassword) {
    & (Join-Path $Root "connect-cloud.ps1") -CloudUrl $CloudUrl -Code $PairingCode
}

& (Join-Path $Root "new-backup-key.ps1") -Root $Root
& (Join-Path $Root "backup.ps1") -Schedule

$ip = (Get-NetIPConfiguration | Where-Object { $_.IPv4DefaultGateway } | Select-Object -First 1).IPv4Address.IPAddress
Write-Host ""
Write-Host "Hazırdır." -ForegroundColor Green
Write-Host "  Bu kompüterdə:  http://localhost:$WebPort"
if ($ip) {
    Write-Host "  Terminallardan: https://$ip   (bu IP-ni routerdə sabitləyin)"
    Write-Host "  Yeni cihazda BİR dəfə: http://${ip}:3080 açıb sertifikatı quraşdırın."
}
if (Get-NetConnectionProfile | Where-Object { $_.NetworkCategory -eq "Public" }) {
    Write-Host "  DİQQƏT: şəbəkə 'Public' seçilib, terminallar qoşula bilməyəcək. Windows ayarlarında 'Private' edin." -ForegroundColor Yellow
}
