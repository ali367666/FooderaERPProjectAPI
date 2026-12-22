# Joins this restaurant's server to the central panel with the one-time code made there
# (Bulud bağlantısı > Qoşulma kodu yarat). Run on the server computer.
param([string]$CloudUrl, [string]$Code)

. (Join-Path $PSScriptRoot "common.ps1")

while ($true) {
    if (-not $CloudUrl) { $CloudUrl = Read-Host "Mərkəzi panelin ünvanı (https://...), sonraya saxlamaq üçün boş buraxın" }
    if (-not $CloudUrl) {
        Write-Host "Server buluda qoşulmadı. Sonra buluda-qos.cmd işlədin: o vaxta qədər heç kim daxil ola bilməyəcək." -ForegroundColor Yellow
        return
    }
    if (-not $Code) { $Code = Read-Host "Qoşulma kodu" }

    $body = @{ cloudUrl = $CloudUrl.Trim(); code = $Code.Trim(); serverName = $env:COMPUTERNAME } | ConvertTo-Json
    try {
        $status = Invoke-RestMethod -Method Post -Uri "http://localhost:$ApiPort/api/sync/setup" -ContentType "application/json; charset=utf-8" `
            -Body ([Text.Encoding]::UTF8.GetBytes($body)) -TimeoutSec 600
        Write-Host "Server buluda qoşuldu." -ForegroundColor Green
        if ($status.lastDownloadError) {
            Write-Host "Datalar hələ enməyib, avtomatik yenidən yoxlanacaq: $($status.lastDownloadError)" -ForegroundColor Yellow
        }
        return
    }
    catch {
        $message = $_.Exception.Message
        try { $message = ($_.ErrorDetails.Message | ConvertFrom-Json).message } catch { }
        Write-Host "Alınmadı: $message" -ForegroundColor Red
        $CloudUrl = $null
        $Code = $null
    }
}
