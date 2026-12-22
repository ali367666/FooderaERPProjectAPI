# Makes (or renews) the certificate of this restaurant's server. Dot-sourced by common.ps1; also run by https-yenile.cmd
# after the server's IP address has changed. Devices trust the authority once; a renewed server certificate needs nothing.

# Name constraints (DER): the authority can vouch for this server and private network addresses only, so that its key,
# even if stolen, cannot be used to pose as a bank or any other site to the devices that trust it.
function Get-NameConstraints {
    param([string[]]$Names)
    function Wrap([byte]$tag, [byte[]]$content) {
        $length = if ($content.Length -lt 128) { , [byte]$content.Length }
        elseif ($content.Length -lt 256) { [byte[]](0x81, $content.Length) }
        else { [byte[]](0x82, ($content.Length -shr 8), ($content.Length -band 0xFF)) }
        return , ([byte[]](@($tag) + @($length) + @($content)))
    }
    $trees = @()
    foreach ($name in $Names) { $trees += Wrap 0x30 (Wrap 0x82 ([Text.Encoding]::ASCII.GetBytes($name))) }
    # 10/8, 172.16/12, 192.168/16 and this computer itself.
    foreach ($range in @(10, 0, 0, 0, 255, 0, 0, 0), @(172, 16, 0, 0, 255, 240, 0, 0), @(192, 168, 0, 0, 255, 255, 0, 0), @(127, 0, 0, 0, 255, 0, 0, 0)) {
        $trees += Wrap 0x30 (Wrap 0x87 ([byte[]]$range))
    }
    $all = Wrap 0x30 (Wrap 0xA0 ([byte[]]$trees))
    return ($all | ForEach-Object { $_.ToString("x2") }) -join ""
}

function Get-ServerAddresses {
    return @(Get-NetIPAddress -AddressFamily IPv4 |
        Where-Object { $_.IPAddress -match "^(10\.|192\.168\.|172\.(1[6-9]|2\d|3[01])\.)" } |
        Select-Object -ExpandProperty IPAddress)
}

# Writes server.pfx, integra-ca.crt and the certificate's password into proxy.json in $Folder.
function New-ServerCertificate {
    param([string]$Folder, [string]$Store = "Cert:\LocalMachine\My")

    $computer = $env:COMPUTERNAME.ToLowerInvariant()
    $ca = Get-ChildItem $Store | Where-Object { $_.FriendlyName -eq "Integra ERP CA" -and $_.HasPrivateKey -and $_.NotAfter -gt (Get-Date).AddDays(830) } |
        Select-Object -First 1
    if (-not $ca) {
        $ca = New-SelfSignedCertificate -Type Custom -Subject "CN=Integra ERP $computer CA" -FriendlyName "Integra ERP CA" `
            -CertStoreLocation $Store -KeyUsage CertSign, CRLSign -KeyExportPolicy NonExportable `
            -KeyAlgorithm RSA -KeyLength 3072 -HashAlgorithm SHA256 -NotAfter (Get-Date).AddYears(10) `
            -TextExtension @("2.5.29.19={critical}{text}CA=true&pathlength=0", "2.5.29.30={hex}$(Get-NameConstraints @("localhost", $computer))")
    }

    $names = @("DNS=localhost", "DNS=$computer", "IPAddress=127.0.0.1") + @(Get-ServerAddresses | ForEach-Object { "IPAddress=$_" })
    # 825 days is the longest every device accepts.
    $server = New-SelfSignedCertificate -Type Custom -Subject "CN=$computer" -Signer $ca -CertStoreLocation $Store `
        -KeyExportPolicy Exportable -KeyUsage DigitalSignature, KeyEncipherment -KeyAlgorithm RSA -KeyLength 2048 `
        -HashAlgorithm SHA256 -NotAfter (Get-Date).AddDays(825) `
        -TextExtension @("2.5.29.17={text}$($names -join '&')", "2.5.29.37={text}1.3.6.1.5.5.7.3.1")
    try {
        $buffer = New-Object byte[] 24
        [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($buffer)
        $password = [Convert]::ToBase64String($buffer)
        $secure = ConvertTo-SecureString $password -AsPlainText -Force
        # The older default encryption of a .pfx is one that Node refuses.
        Export-PfxCertificate -Cert $server -FilePath (Join-Path $Folder "server.pfx") -Password $secure `
            -CryptoAlgorithmOption AES256_SHA256 -Force | Out-Null
        Export-Certificate -Cert $ca -FilePath (Join-Path $Folder "integra-ca.crt") -Force | Out-Null

        $settings = @{ password = $password; httpsPort = 443; helpPort = 3080; apiPort = 5167; webPort = 3000 }
        [IO.File]::WriteAllText((Join-Path $Folder "proxy.json"), ($settings | ConvertTo-Json), (New-Object Text.UTF8Encoding($false)))
    }
    finally {
        Remove-Item (Join-Path $Store $server.Thumbprint) -DeleteKey -ErrorAction SilentlyContinue
    }
    return $ca
}
