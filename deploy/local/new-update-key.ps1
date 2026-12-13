# Run ONCE on the developer's computer. Makes the key pair that releases are signed with.
#
#   .\new-update-key.ps1 -Folder C:\keys
#
# update-private-key.xml signs releases: keep it safe, never copy it to the cloud or a restaurant, never commit it.
# If it is lost, restaurants no longer accept updates until they are given the new public key by hand.
param([Parameter(Mandatory = $true)][string]$Folder)

$ErrorActionPreference = "Stop"
New-Item -ItemType Directory -Force -Path $Folder | Out-Null
$private = Join-Path $Folder "update-private-key.xml"
$public = Join-Path $Folder "update-public-key.xml"
if ((Test-Path $private) -or (Test-Path $public)) { throw "Açar artıq var: $Folder. Üstündən yazılmır." }

$rsa = New-Object Security.Cryptography.RSACryptoServiceProvider 3072
$rsa.PersistKeyInCsp = $false
[IO.File]::WriteAllText($private, $rsa.ToXmlString($true))
[IO.File]::WriteAllText($public, $rsa.ToXmlString($false))
Write-Host "Hazırdır: $private (gizli), $public (paketə qoyulur)" -ForegroundColor Green
