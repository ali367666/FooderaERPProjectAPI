# Shared by setup.ps1, update.ps1 and backup.ps1. Dot-sourced, not run by itself.

$ErrorActionPreference = "Stop"

$PostgresService = "FooderaPostgres"
$ApiService = "FooderaApi"
$AgentService = "FooderaAgent"
$WebTask = "Foodera Web"
$BackupTask = "Foodera Backup"
$UpdateTask = "Foodera Update"
$BackupKeyFile = "config\backup-public-key.xml"
$HttpsTask = "Foodera HTTPS"
$ApiPort = 5167
$WebPort = 3000

function Assert-Administrator {
    $principal = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
    if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
        throw "Bu skript administrator kimi işə salınmalıdır (PowerShell -> Run as administrator)."
    }
}

# A native program that fails must stop the script; PowerShell does not do that by itself.
function Invoke-Tool {
    param([string]$File, [string[]]$Arguments)
    & $File @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$([IO.Path]::GetFileName($File)) alınmadı (kod $LASTEXITCODE)." }
}

function Start-Foodera {
    param([string]$Root)
    Start-Service $PostgresService
    Start-Service $ApiService
    if (Get-Service $AgentService -ErrorAction SilentlyContinue) { Start-Service $AgentService }
    Start-ScheduledTask -TaskName $WebTask
    if (Get-ScheduledTask -TaskName $HttpsTask -ErrorAction SilentlyContinue) { Start-ScheduledTask -TaskName $HttpsTask }
}

# The database keeps running: a backup and an update both need it.
function Stop-FooderaPrograms {
    param([string]$Root)
    Stop-ScheduledTask -TaskName $WebTask -ErrorAction SilentlyContinue
    Stop-ScheduledTask -TaskName $HttpsTask -ErrorAction SilentlyContinue
    # Only this installation's own node.exe, never another program that happens to use Node.
    $node = Join-Path $Root "node\node.exe"
    Get-Process node -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $node } | Stop-Process -Force
    Stop-Service $ApiService -ErrorAction SilentlyContinue
    if (Get-Service $AgentService -ErrorAction SilentlyContinue) { Stop-Service $AgentService }
}

function Test-Answer {
    param([string]$Url, [int]$Seconds = 120)
    $until = (Get-Date).AddSeconds($Seconds)
    while ((Get-Date) -lt $until) {
        try {
            Invoke-WebRequest -Uri $Url -UseBasicParsing -TimeoutSec 5 | Out-Null
            return $true
        }
        catch {
            # Any answer from the server, "not found" included, means it is up.
            if ($_.Exception.Response) { return $true }
            Start-Sleep -Seconds 3
        }
    }
    return $false
}

# A release is genuine when its description carries the developer's signature and the package is the one described.
function Test-Release {
    param([string]$Folder, [string]$PublicKeyFile)
    $description = Join-Path $Folder "release.json"
    $rsa = New-Object Security.Cryptography.RSACryptoServiceProvider
    $rsa.FromXmlString((Get-Content $PublicKeyFile -Raw))
    $signature = [Convert]::FromBase64String((Get-Content (Join-Path $Folder "release.sig") -Raw).Trim())
    if (-not $rsa.VerifyData([IO.File]::ReadAllBytes($description), "SHA256", $signature)) {
        throw "Yeniləmənin imzası düz deyil."
    }
    $release = Get-Content $description -Raw | ConvertFrom-Json
    if ((Get-FileHash (Join-Path $Folder "package.zip") -Algorithm SHA256).Hash -ne $release.sha256) {
        throw "Yeniləmə paketi imzalanmış paket deyil."
    }
    return $release
}

# Lets an installation fetch and install releases by itself. Does nothing for a package built without an update key.
function Enable-Updates {
    param([string]$Root, [string]$Package)
    $key = Join-Path $Package "update-public-key.xml"
    if (-not (Test-Path $key)) { return }

    Copy-Item $key $Root -Force
    Copy-Item (Join-Path $Package "apply-update.ps1") $Root -Force

    # The API puts releases here; the task that installs them checks them again elsewhere.
    $inbox = Join-Path $Root "data\updates"
    New-Item -ItemType Directory -Force -Path $inbox | Out-Null
    Invoke-Tool icacls @($inbox, "/grant", "*$(Get-ApiSid):(OI)(CI)M", "/Q")

    $config = Join-Path $Root "config\appsettings.Local.json"
    $settings = Get-Content $config -Raw -Encoding UTF8 | ConvertFrom-Json
    if (-not $settings.Updates) {
        $settings | Add-Member -NotePropertyName Updates -NotePropertyValue @{
            InboxPath = $inbox; VersionFile = (Join-Path $Root "version.txt")
        }
        [IO.File]::WriteAllText($config, ($settings | ConvertTo-Json -Depth 8), (New-Object Text.UTF8Encoding($false)))
    }

    # A server set up before the panel had the button has a task that runs once a night: it is replaced too.
    $task = Get-ScheduledTask -TaskName $UpdateTask -ErrorAction SilentlyContinue
    if (-not $task -or $task.Triggers[0].Repetition.Interval -ne "PT1M") {
        $action = New-ScheduledTaskAction -Execute "powershell.exe" -Argument "-NoProfile -ExecutionPolicy Bypass -File `"$Root\apply-update.ps1`" -Root `"$Root`""
        # Every minute, so that "update now" in the panel is acted on; the script itself leaves at once otherwise.
        $trigger = New-ScheduledTaskTrigger -Once -At (Get-Date) -RepetitionInterval (New-TimeSpan -Minutes 1)
        $principal = New-ScheduledTaskPrincipal -UserId "S-1-5-18" -LogonType ServiceAccount
        $options = New-ScheduledTaskSettingsSet -StartWhenAvailable -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit (New-TimeSpan -Hours 2)
        Register-ScheduledTask -TaskName $UpdateTask -Action $action -Trigger $trigger -Principal $principal -Settings $options -Force | Out-Null
    }
}

# The https address of the server (see https.ps1). Safe to run again; called by setup, updates and https-yenile.cmd.
# Without it the system still works over http, only devices cannot install the app.
function Enable-Https {
    param([string]$Root, [string]$Package)
    . (Join-Path $Package "https.ps1")

    $folder = Join-Path $Root "https"
    New-Item -ItemType Directory -Force -Path $folder | Out-Null
    $script = Join-Path $Package "https-proxy.js"
    if ((Resolve-Path $Package).Path -ne (Resolve-Path $folder).Path) { Copy-Item $script $folder -Force }

    if (-not (Test-Path (Join-Path $folder "server.pfx"))) {
        New-ServerCertificate $folder | Out-Null
    }
    # The server computer trusts its own authority.
    Import-Certificate -FilePath (Join-Path $folder "integra-ca.crt") -CertStoreLocation Cert:\LocalMachine\Root | Out-Null

    # The keys here are for this program and administrators only.
    Invoke-Tool icacls @($folder, "/inheritance:r", "/grant:r", "*S-1-5-18:(OI)(CI)F", "*S-1-5-32-544:(OI)(CI)F", "*S-1-5-19:(OI)(CI)RX", "/Q")

    # Without this every https caller would look like the server computer itself to the API.
    $config = Join-Path $Root "config\appsettings.Local.json"
    $settings = Get-Content $config -Raw -Encoding UTF8 | ConvertFrom-Json
    if (-not $settings.ForwardedHeaders) {
        $settings | Add-Member -NotePropertyName ForwardedHeaders -NotePropertyValue @{ KnownProxies = @("127.0.0.1") }
        [IO.File]::WriteAllText($config, ($settings | ConvertTo-Json -Depth 8), (New-Object Text.UTF8Encoding($false)))
    }

    $action = New-ScheduledTaskAction -Execute "$Root\node\node.exe" -Argument "`"$folder\https-proxy.js`"" -WorkingDirectory $folder
    $trigger = New-ScheduledTaskTrigger -AtStartup
    $principal = New-ScheduledTaskPrincipal -UserId "S-1-5-19" -LogonType ServiceAccount
    $options = New-ScheduledTaskSettingsSet -ExecutionTimeLimit ([TimeSpan]::Zero) -RestartCount 10 -RestartInterval (New-TimeSpan -Minutes 1) -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries
    Register-ScheduledTask -TaskName $HttpsTask -Action $action -Trigger $trigger -Principal $principal -Settings $options -Force | Out-Null

    if (-not (Get-NetFirewallRule -DisplayName $HttpsTask -ErrorAction SilentlyContinue)) {
        New-NetFirewallRule -DisplayName $HttpsTask -Direction Inbound -Protocol TCP -LocalPort 443, 3080 -Action Allow -Profile Private, Domain -RemoteAddress LocalSubnet | Out-Null
    }
}

# Puts the database back as it was in a dump made by backup.ps1.
function Restore-Database {
    param([string]$Root, [string]$Dump)
    $settings = Get-Content (Join-Path $Root "config\appsettings.Local.json") -Raw -Encoding UTF8 | ConvertFrom-Json
    $db = @{}
    foreach ($part in $settings.ConnectionStrings.DefaultConnection -split ";") {
        $name, $value = $part -split "=", 2
        $db[$name] = $value
    }
    $bin = Join-Path $Root "pgsql\bin"
    $server = @("-h", $db["Host"], "-p", $db["Port"], "-U", $db["Username"])
    $env:PGPASSWORD = $db["Password"]
    try {
        Invoke-Tool (Join-Path $bin "dropdb.exe") ($server + @("--force", $db["Database"]))
        Invoke-Tool (Join-Path $bin "createdb.exe") ($server + @($db["Database"]))
        Invoke-Tool (Join-Path $bin "pg_restore.exe") ($server + @("-d", $db["Database"], "--exit-on-error", $Dump))
    }
    finally { Remove-Item Env:PGPASSWORD }
}

# The API runs under its own account (a "virtual service account", made by Windows from the service's name), so that the
# web program, which faces the network and runs as LocalService, cannot read the passwords in config or the keys.
function Get-ApiSid {
    $name = [Text.Encoding]::Unicode.GetBytes($ApiService.ToUpperInvariant())
    $hash = [Security.Cryptography.SHA1]::Create().ComputeHash($name)
    $parts = 0..4 | ForEach-Object { [BitConverter]::ToUInt32($hash, $_ * 4) }
    return "S-1-5-80-" + ($parts -join "-")
}

# Safe to run again: used by setup and by every update, so older installations get the same protection.
function Protect-Installation {
    param([string]$Root)
    $api = "*$(Get-ApiSid)"
    $localService = "*S-1-5-19"; $networkService = "*S-1-5-20"
    Invoke-Tool sc.exe @("config", $ApiService, "obj=", "NT SERVICE\$ApiService")

    $data = Join-Path $Root "data"
    Invoke-Tool icacls @((Join-Path $Root "config"), "/grant", "${api}:(OI)(CI)R", "/Q")
    Invoke-Tool icacls @($data, "/grant", "${api}:RX", "${networkService}:RX", "/Q")
    foreach ($writable in "files", "keys", "logs", "updates") {
        $folder = Join-Path $data $writable
        if (-not (Test-Path $folder)) { continue }
        Invoke-Tool icacls @($folder, "/grant", "${api}:(OI)(CI)M", "/Q")
    }
    # What the web program (LocalService) was once given: it needs none of it.
    foreach ($folder in "config", "data", "data\files", "data\keys", "data\logs", "data\updates") {
        $path = Join-Path $Root $folder
        if (Test-Path $path) { & icacls $path "/remove:g" $localService "/Q" | Out-Null }
    }

    # Only devices of the restaurant's own network, not everything that can reach the Wi-Fi.
    if (Get-NetFirewallRule -DisplayName "Foodera" -ErrorAction SilentlyContinue) {
        Set-NetFirewallRule -DisplayName "Foodera" -RemoteAddress LocalSubnet
    }
}

# The first administrator's password is needed only once. Call after the API has started for the first time.
function Remove-SeedPassword {
    param([string]$Root)
    $config = Join-Path $Root "config\appsettings.Local.json"
    $settings = Get-Content $config -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($settings.Seed -and $settings.Seed.PSObject.Properties["SuperAdminPassword"]) {
        $settings.Seed.PSObject.Properties.Remove("SuperAdminPassword")
        [IO.File]::WriteAllText($config, ($settings | ConvertTo-Json -Depth 8), (New-Object Text.UTF8Encoding($false)))
    }
}

# A backup holds every sale, customer and password hash, and the keys and settings beside them. Each file is locked
# with a one-time key, which in turn is locked with the PUBLIC key kept here: this computer can make backups but
# cannot read them. Only the owner of the recovery key (kept away from this computer) can.
function Protect-BackupFile {
    param([string]$Path, [string]$PublicKeyFile)
    $rsa = New-Object Security.Cryptography.RSACryptoServiceProvider
    $rsa.FromXmlString((Get-Content $PublicKeyFile -Raw))
    $aes = [Security.Cryptography.Aes]::Create()
    $aes.KeySize = 256; $aes.GenerateKey(); $aes.GenerateIV()
    $macKey = New-Object byte[] 32
    [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($macKey)
    $wrapped = $rsa.Encrypt([byte[]]($aes.Key + $macKey), $true)

    $target = "$Path.enc"
    $out = [IO.File]::Create($target)
    $crypto = $null
    try {
        $out.Write([Text.Encoding]::ASCII.GetBytes("FBK1"), 0, 4)
        $out.Write([BitConverter]::GetBytes([int]$wrapped.Length), 0, 4)
        $out.Write($wrapped, 0, $wrapped.Length)
        $out.Write($aes.IV, 0, 16)
        $crypto = New-Object Security.Cryptography.CryptoStream($out, $aes.CreateEncryptor(), [Security.Cryptography.CryptoStreamMode]::Write)
        $in = [IO.File]::OpenRead($Path)
        try { $in.CopyTo($crypto, 1MB) } finally { $in.Dispose() }
        $crypto.FlushFinalBlock()
    }
    finally {
        if ($crypto) { $crypto.Dispose() } else { $out.Dispose() }
    }
    # The tag over everything before it: a changed backup is refused instead of being restored.
    $mac = New-Object Security.Cryptography.HMACSHA256 -ArgumentList (, $macKey)
    $read = [IO.File]::OpenRead($target)
    try { $tag = $mac.ComputeHash($read) } finally { $read.Dispose() }
    $append = [IO.File]::Open($target, [IO.FileMode]::Append)
    try { $append.Write($tag, 0, 32) } finally { $append.Dispose() }
    Remove-Item $Path -Force
    return $target
}

function Unprotect-BackupFile {
    param([string]$Path, [string]$PrivateKeyFile, [string]$Output)
    $rsa = New-Object Security.Cryptography.RSACryptoServiceProvider
    $rsa.FromXmlString((Get-Content $PrivateKeyFile -Raw))
    $in = [IO.File]::OpenRead($Path)
    try {
        $head = New-Object byte[] 8
        if ($in.Read($head, 0, 8) -ne 8 -or [Text.Encoding]::ASCII.GetString($head, 0, 4) -ne "FBK1") { throw "Bu Integra ERP ehtiyat nüsxəsi deyil." }
        $wrapped = New-Object byte[] ([BitConverter]::ToInt32($head, 4))
        [void]$in.Read($wrapped, 0, $wrapped.Length)
        $iv = New-Object byte[] 16
        [void]$in.Read($iv, 0, 16)
        $keys = $rsa.Decrypt($wrapped, $true)
        $start = $in.Position
        $end = $in.Length - 32

        $mac = New-Object Security.Cryptography.HMACSHA256 -ArgumentList (, [byte[]]$keys[32..63])
        $in.Position = 0
        $buffer = New-Object byte[] 1MB
        $left = $end
        while ($left -gt 0) {
            $n = $in.Read($buffer, 0, [int][Math]::Min($buffer.Length, $left))
            if ($n -le 0) { throw "Fayl yarımçıqdır." }
            [void]$mac.TransformBlock($buffer, 0, $n, $null, 0)
            $left -= $n
        }
        [void]$mac.TransformFinalBlock((New-Object byte[] 0), 0, 0)
        $tag = New-Object byte[] 32
        [void]$in.Read($tag, 0, 32)
        $same = 0
        for ($i = 0; $i -lt 32; $i++) { $same = $same -bor ($mac.Hash[$i] -bxor $tag[$i]) }
        if ($same -ne 0) { throw "Nüsxə dəyişdirilib və ya açar yanlışdır." }

        $aes = [Security.Cryptography.Aes]::Create()
        $aes.Key = [byte[]]$keys[0..31]; $aes.IV = $iv
        $target = [IO.File]::Create($Output)
        $crypto = New-Object Security.Cryptography.CryptoStream($target, $aes.CreateDecryptor(), [Security.Cryptography.CryptoStreamMode]::Write)
        try {
            $in.Position = $start
            $left = $end - $start
            while ($left -gt 0) {
                $n = $in.Read($buffer, 0, [int][Math]::Min($buffer.Length, $left))
                $crypto.Write($buffer, 0, $n)
                $left -= $n
            }
            $crypto.FlushFinalBlock()
        }
        finally { $crypto.Dispose() }
    }
    finally { $in.Dispose() }
}

# Removes the readable copies of backups that exist in a locked form too (never the only copy).
function Remove-PlainBackups {
    param([string]$Root)
    Get-ChildItem (Join-Path $Root "data\backups") -File -ErrorAction SilentlyContinue |
        Where-Object { $_.Extension -in ".dump", ".zip" -and (Test-Path "$($_.FullName).enc") } |
        Remove-Item -Force
}

