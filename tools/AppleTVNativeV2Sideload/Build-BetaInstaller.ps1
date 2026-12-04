# Copyright (c) 2026 Neil Colvin. See LICENSE in the repository root.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$PackagePath,
    [Parameter(Mandatory)][string]$OutputDirectory,
    [switch]$NoRestore
)

$ErrorActionPreference = 'Stop'
$release = Join-Path $PSScriptRoot '../../AppleTVCrestronNativeVideoDriver'
$manifest = Get-Content -LiteralPath (Join-Path $release 'crestron-driver-package.json') -Raw | ConvertFrom-Json
$package = Get-Item -LiteralPath $PackagePath
if ($package.Name -cne $manifest.payloadFile -or
    (Get-FileHash -LiteralPath $package.FullName -Algorithm SHA256).Hash -ine $manifest.payloadSha256) {
    throw 'Use the exact tested package named by the beta delivery manifest.'
}

$output = [IO.Path]::GetFullPath($OutputDirectory)
$executableName = 'Apple-TV-Native-V2-Beta-Installer.exe'
$executable = Join-Path $output $executableName
if (Test-Path -LiteralPath $executable) { throw 'An installer already exists at the output path.' }
$null = New-Item -Path $output -ItemType Directory -Force
$metadataPath = Join-Path $output 'embedded-payload.json'
[ordered]@{
    FileName = $manifest.payloadFile
    Model = $manifest.driverModel
    DriverId = $manifest.driverId
    Version = $manifest.driverVersion
    Sha256 = $manifest.payloadSha256
} | ConvertTo-Json | Set-Content -LiteralPath $metadataPath -Encoding utf8NoBOM

$project = Join-Path $PSScriptRoot 'AppleTVNativeV2Sideload.csproj'
$notices = Join-Path $release 'THIRD-PARTY-NOTICES.txt'
[string[]]$restoreOption = if ($NoRestore) { '--no-restore' } else { @() }
dotnet build $project -c Release @restoreOption "-p:PayloadPath=$($package.FullName)" "-p:PayloadMetadataPath=$metadataPath" "-p:NoticesPath=$notices" "-p:Version=$($manifest.packageVersion)"
if ($LASTEXITCODE -ne 0) { throw 'Beta installer build failed.' }
Copy-Item -LiteralPath (Join-Path $PSScriptRoot "bin/Release/net472/$executableName") -Destination $executable
Write-Output $executable
