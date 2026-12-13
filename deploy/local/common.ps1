# Shared by setup.ps1, update.ps1 and backup.ps1. Dot-sourced, not run by itself.

$ErrorActionPreference = "Stop"

$PostgresService = "FooderaPostgres"
$ApiService = "FooderaApi"
$AgentService = "FooderaAgent"
$WebTask = "Foodera Web"
$BackupTask = "Foodera Backup"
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
