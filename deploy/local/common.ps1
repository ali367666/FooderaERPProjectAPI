# Shared by setup.ps1, update.ps1 and backup.ps1. Dot-sourced, not run by itself.

$ErrorActionPreference = "Stop"

$PostgresService = "FooderaPostgres"
$ApiService = "FooderaApi"
$AgentService = "FooderaAgent"
$WebTask = "Foodera Web"
$BackupTask = "Foodera Backup"
$UpdateTask = "Foodera Update"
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
}

# The database keeps running: a backup and an update both need it.
function Stop-FooderaPrograms {
    param([string]$Root)
    Stop-ScheduledTask -TaskName $WebTask -ErrorAction SilentlyContinue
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

    # The API (LocalService) puts releases here; the task that installs them checks them again elsewhere.
    $inbox = Join-Path $Root "data\updates"
    New-Item -ItemType Directory -Force -Path $inbox | Out-Null
    Invoke-Tool icacls @($inbox, "/grant", "*S-1-5-19:(OI)(CI)M", "/Q")

    $config = Join-Path $Root "config\appsettings.Local.json"
    $settings = Get-Content $config -Raw -Encoding UTF8 | ConvertFrom-Json
    if (-not $settings.Updates) {
        $settings | Add-Member -NotePropertyName Updates -NotePropertyValue @{
            InboxPath = $inbox; VersionFile = (Join-Path $Root "version.txt")
        }
        [IO.File]::WriteAllText($config, ($settings | ConvertTo-Json -Depth 8), (New-Object Text.UTF8Encoding($false)))
    }

    if (-not (Get-ScheduledTask -TaskName $UpdateTask -ErrorAction SilentlyContinue)) {
        $action = New-ScheduledTaskAction -Execute "powershell.exe" -Argument "-NoProfile -ExecutionPolicy Bypass -File `"$Root\apply-update.ps1`" -Root `"$Root`""
        $trigger = New-ScheduledTaskTrigger -Daily -At 4am
        $principal = New-ScheduledTaskPrincipal -UserId "S-1-5-18" -LogonType ServiceAccount
        $options = New-ScheduledTaskSettingsSet -StartWhenAvailable -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit (New-TimeSpan -Hours 2)
        Register-ScheduledTask -TaskName $UpdateTask -Action $action -Trigger $trigger -Principal $principal -Settings $options -Force | Out-Null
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
