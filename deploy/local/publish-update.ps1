# Makes a signed release out of a built package. Run on the developer's computer:
#
#   .\build-package.ps1 ... -Output C:\build\package
#   .\publish-update.ps1 -Package C:\build\package -PrivateKeyFile C:\keys\update-private-key.xml -Output C:\build\release
#
# Then put the three files of -Output into the cloud server's Updates:Path folder (the cloud is updated FIRST).
param(
    [Parameter(Mandatory = $true)][string]$Package,
    [Parameter(Mandatory = $true)][string]$PrivateKeyFile,
    [Parameter(Mandatory = $true)][string]$Output
)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.IO.Compression.FileSystem

$versionFile = Join-Path $Package "version.txt"
if (-not (Test-Path $versionFile)) { throw "Bu qovluq paket deyil (version.txt yoxdur): $Package" }
$version = (Get-Content $versionFile -Raw).Trim()
if (Test-Path $Output) { throw "Qovluq artıq var: $Output" }
New-Item -ItemType Directory -Path $Output | Out-Null

# PostgreSQL is left out: an update does not replace it, and it is most of the size.
$zip = Join-Path $Output "package.zip"
$base = (Resolve-Path $Package).Path.TrimEnd('\')
$archive = [IO.Compression.ZipFile]::Open($zip, "Create")
try {
    foreach ($file in Get-ChildItem $base -Recurse -File -Force) {
        $name = $file.FullName.Substring($base.Length + 1).Replace('\', '/')
        if ($name.StartsWith("pgsql/")) { continue }
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $file.FullName, $name) | Out-Null
    }
}
finally { $archive.Dispose() }

$manifest = @{ version = $version; sha256 = (Get-FileHash $zip -Algorithm SHA256).Hash } | ConvertTo-Json -Compress
$description = Join-Path $Output "release.json"
[IO.File]::WriteAllText($description, $manifest, (New-Object Text.UTF8Encoding($false)))

$rsa = New-Object Security.Cryptography.RSACryptoServiceProvider
$rsa.PersistKeyInCsp = $false
$rsa.FromXmlString((Get-Content $PrivateKeyFile -Raw))
$signature = $rsa.SignData([IO.File]::ReadAllBytes($description), "SHA256")
[IO.File]::WriteAllText((Join-Path $Output "release.sig"), [Convert]::ToBase64String($signature))

Write-Host "Buraxılış $version hazırdır: $Output" -ForegroundColor Green
