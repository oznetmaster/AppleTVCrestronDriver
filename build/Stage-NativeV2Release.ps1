# Copyright (c) 2026 Neil Colvin. MIT with Commons Clause; see LICENSE.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Version,
    [string]$ManifestUtilPath,
    [string]$CecilPath,
    [string]$DevToolsConsole,
    [string]$ArtifactsDirectory,
    [string]$FrozenPackagePath,
    [switch]$Prerelease
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$config = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'native-v2-release.json') -Raw | ConvertFrom-Json
[xml]$metadata = Get-Content -LiteralPath (Join-Path $root $config.versionFile) -Raw
$versionPattern = '^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)'
$versionPattern += if ($Prerelease) { '-beta\.[1-9][0-9]*$' } else { '$' }
if ($Version -cnotmatch $versionPattern -or
    $metadata.SelectSingleNode($config.versionXPath).InnerText -cne $Version) {
    throw 'Use the maintained Native V2 version for the selected release channel.'
}
$spec = $config.packages[0]
$project = Get-Item -LiteralPath (Join-Path $root $spec.project)
$projectDirectory = $project.DirectoryName
$notesPath = if ($Prerelease) { Join-Path $projectDirectory 'RELEASE-NOTES.md' } else { Join-Path $root $config.notesFile.Replace('{version}', $Version) }
$notes = Get-Item -LiteralPath $notesPath
$artifacts = if ($ArtifactsDirectory) { [IO.Path]::GetFullPath($ArtifactsDirectory) } else { Join-Path $root 'artifacts' }
$scratch = Join-Path $artifacts 'native-v2-stage'
$out = Join-Path $artifacts 'release'
if ((Test-Path -LiteralPath $scratch) -or (Test-Path -LiteralPath $out)) {
    throw 'Stage in a clean checkout to keep existing release artifacts intact.'
}
$null = New-Item -ItemType Directory -Path $scratch, $out

$delivery = Get-Content -LiteralPath (Join-Path $projectDirectory 'crestron-driver-package.json') -Raw | ConvertFrom-Json -AsHashtable
if ($FrozenPackagePath) {
    $payload = Get-Item -LiteralPath $FrozenPackagePath
    if (!$Prerelease -or $delivery.packageVersion -cne $Version -or $payload.Name -cne $delivery.payloadFile -or
        (Get-FileHash -LiteralPath $payload.FullName).Hash -ine $delivery.payloadSha256) {
        throw 'A packaging-only prerelease requires the exact driver package specified in the maintained delivery manifest.'
    }
    $zip = [IO.Compression.ZipFile]::OpenRead($payload.FullName)
    try {
        $entry = $zip.GetEntry("$($spec.assembly).dat")
        if (!$entry) { throw 'Frozen package is missing its Crestron manifest.' }
        $reader = [IO.StreamReader]::new($entry.Open())
        try { $manifest = $reader.ReadToEnd() | ConvertFrom-Json } finally { $reader.Dispose() }
    } finally { $zip.Dispose() }
    if ($manifest.baseModel -cne $delivery.driverModel -or $manifest.driverId -ine $delivery.driverId -or
        $manifest.driverVersion -cne $delivery.driverVersion -or $manifest.sdkVersion -cne '30.0000.0000') {
        throw 'Frozen package model, driver ID, version or SDK differs from the reviewed delivery manifest.'
    }
    $receipt = @{ Package = $payload.FullName; Sha256 = $delivery.payloadSha256; Guid = $manifest.driverId; Model = $manifest.baseModel; Version = $manifest.driverVersion }
    dotnet restore $project.FullName
    if ($LASTEXITCODE -ne 0) { throw 'Native V2 wrapper restore failed.' }
} else {
    if (!$ManifestUtilPath) {
        $sdkPackage = 'crestron.devicedrivers.manifestutil'
        $sdkVersion = '30.0.9'
        $archive = Join-Path $scratch 'ManifestUtil.nupkg'
        Invoke-WebRequest "https://api.nuget.org/v3-flatcontainer/$sdkPackage/$sdkVersion/$sdkPackage.$sdkVersion.nupkg" -OutFile $archive
        $toolDirectory = Join-Path $scratch 'ManifestUtil'
        [IO.Compression.ZipFile]::ExtractToDirectory($archive, $toolDirectory)
        $ManifestUtilPath = Join-Path $toolDirectory 'tools/net8.0/any/ManifestUtil.dll'
    }
    if (!$DevToolsConsole) { throw 'Supply the DevTools console to build and verify dependency notices.' }
    $nativeOutput = Join-Path $scratch 'driver'
    $buildArgs = @{ OutputDirectory = $nativeOutput; ManifestUtilPath = (Get-Item -LiteralPath $ManifestUtilPath).FullName; CecilPath = $CecilPath; DevToolsConsole = $DevToolsConsole }
    if (!$Prerelease) { $buildArgs.ReleaseVersion = $Version }
    & (Join-Path $projectDirectory 'Build-LabPackage.ps1') @buildArgs
    $receipt = Get-Content -LiteralPath (Join-Path $nativeOutput 'Candidate.json') -Raw | ConvertFrom-Json
}
$payload = Get-Item -LiteralPath $receipt.Package
$payloadHash = (Get-FileHash -LiteralPath $payload.FullName).Hash.ToLowerInvariant()
if ($payloadHash -ine $receipt.Sha256 -or (!$Prerelease -and [version]$receipt.Version -ne [version]"$Version.0")) {
    throw 'Native V2 package differs from the verified build receipt.'
}
if ($Prerelease) {
    & (Join-Path $root 'tools/Assert-PublicDistributionVersion.ps1') -RegisterPath (Join-Path $projectDirectory 'driver-distributions.json') -DriverVersion $receipt.Version
}
Copy-Item -LiteralPath $payload.FullName -Destination $out
foreach ($document in $config.documents) {
    Copy-Item -LiteralPath (Join-Path $root $document) -Destination $out
}
Copy-Item -LiteralPath $notes.FullName -Destination (Join-Path $out 'RELEASE-NOTES.md')
$changelogDirectory = if ($Prerelease) { $projectDirectory } else { $root }
Copy-Item -LiteralPath (Join-Path $changelogDirectory 'CHANGELOG.md') -Destination $out

$driverArchive = [IO.Compression.ZipFile]::OpenRead($payload.FullName)
try {
    $entry = $driverArchive.GetEntry('THIRD-PARTY-NOTICES.txt')
    if (!$entry) { throw 'Raw driver package is missing reviewed dependency notices.' }
    $stream = $entry.Open()
    try { $embeddedNoticeHash = (Get-FileHash -InputStream $stream).Hash } finally { $stream.Dispose() }
    if ($embeddedNoticeHash -ine (Get-FileHash -LiteralPath (Join-Path $out 'THIRD-PARTY-NOTICES.txt')).Hash) {
        throw 'Wrapper notices differ from the raw driver package.'
    }
} finally { $driverArchive.Dispose() }

$deliveryPath = Join-Path $out 'crestron-driver-package.json'
$delivery.packageId = $spec.id
$delivery.packageVersion = $Version
$delivery.displayName = $config.name
$delivery.releaseChannel = if ($Prerelease) { 'beta' } else { 'stable' }
$delivery.payloadFile = $payload.Name
$delivery.payloadSha256 = $payloadHash
$delivery.driverId = $receipt.Guid
$delivery.driverModel = $receipt.Model
$delivery.driverVersion = $receipt.Version
$delivery | ConvertTo-Json | Set-Content -LiteralPath $deliveryPath -Encoding utf8NoBOM

[xml]$nuspec = Get-Content -LiteralPath (Join-Path $projectDirectory "$($spec.id).nuspec") -Raw
$nuspec.package.metadata.version = $Version
$nuspec.package.metadata.title = $delivery.displayName
$nuspec.package.metadata.readme = 'README.md'
$nuspec.package.metadata.description = "Combined Apple TV driver for Crestron Home. Requires Crestron Home OS $($delivery.minimumCrestronHomeOsVersion) $($delivery.minimumCrestronHomeOsChannel) or later."
$nuspec.package.metadata.releaseNotes = Get-Content -LiteralPath $notes.FullName -Raw
$nuspec.package.metadata.tags = 'crestron crestron-home driver pkg apple appletv video-server'
$nuspecFiles = $nuspec.DocumentElement.SelectSingleNode("*[local-name()='files']")
$nuspecFiles.RemoveAll()
foreach ($file in Get-ChildItem -LiteralPath $out -File) {
    $entry = $nuspec.CreateElement('file', $nuspec.package.NamespaceURI)
    $entry.SetAttribute('src', $file.Name)
    $entry.SetAttribute('target', $file.Name)
    $null = $nuspecFiles.AppendChild($entry)
}
$nuspecPath = Join-Path $scratch "$($spec.id).nuspec"
$nuspec.Save($nuspecPath)
dotnet pack $project.FullName --no-build -c Release --output $out '-p:IsPackable=true' "-p:NuspecFile=$nuspecPath" "-p:NuspecBasePath=$out"
if ($LASTEXITCODE -ne 0) { throw 'Native V2 NuGet wrapper packaging failed.' }
$wrapper = [IO.Compression.ZipFile]::OpenRead((Join-Path $out "$($spec.id).$Version.nupkg"))
try {
    foreach ($file in @($payload.Name, 'LICENSE', 'THIRD-PARTY-NOTICES.txt', 'README.md', 'HELP.md', 'crestron-driver-package.json')) {
        $entry = $wrapper.GetEntry($file)
        if (!$entry) { throw "Native V2 NuGet wrapper is missing $file." }
        $stream = $entry.Open()
        try { $hash = (Get-FileHash -InputStream $stream).Hash }
        finally { $stream.Dispose() }
        if ($hash -cne (Get-FileHash -LiteralPath (Join-Path $out $file)).Hash) { throw "Native V2 NuGet wrapper differs for $file." }
    }
} finally { $wrapper.Dispose() }

$installer = Join-Path $root 'tools/AppleTVNativeV2Sideload/Build-BetaInstaller.ps1'
$installerBuild = Join-Path $scratch 'installer'
$installerName = "$($config.name)-Installer"
$exe = Join-Path $installerBuild "$installerName.exe"
& $installer -PackagePath $payload.FullName -OutputDirectory $installerBuild -DeliveryManifestPath $deliveryPath
$verifyPath = Join-Path $scratch 'installer-verification.json'
$verify = Start-Process -FilePath $exe -ArgumentList @('--verify', ('"' + $verifyPath + '"')) -Wait -PassThru -WindowStyle Hidden
if ($verify.ExitCode -ne 0) { throw 'Installer payload verification failed.' }
$verified = Get-Content -LiteralPath $verifyPath -Raw | ConvertFrom-Json
if (!$verified.Valid -or $verified.Metadata.Sha256 -cne $payloadHash -or $verified.Metadata.Version -cne $receipt.Version) {
    throw 'Installer embeds a different Native V2 driver.'
}
$installerFiles = @($exe) + @('LICENSE', 'THIRD-PARTY-NOTICES.txt', 'HELP.md', 'crestron-driver-package.json' | ForEach-Object { Join-Path $out $_ })
$installerChecksums = Join-Path $installerBuild 'SHA256SUMS.txt'
$installerFiles | ForEach-Object {
    (Get-FileHash -LiteralPath $_).Hash.ToLowerInvariant() + '  ' + [IO.Path]::GetFileName($_)
} | Set-Content -LiteralPath $installerChecksums -Encoding utf8NoBOM
Compress-Archive -LiteralPath ($installerFiles + $installerChecksums) -DestinationPath (Join-Path $out "$installerName.zip")
& (Join-Path $root 'tools/Assert-PublicDriverArtifacts.ps1') -Path @($out)
if ($Prerelease) {
    Get-ChildItem -LiteralPath $out -File | Sort-Object Name | ForEach-Object {
        (Get-FileHash -LiteralPath $_.FullName).Hash.ToLowerInvariant() + '  ' + $_.Name
    } | Set-Content -LiteralPath (Join-Path $out 'SHA256SUMS.txt') -Encoding utf8NoBOM
}
