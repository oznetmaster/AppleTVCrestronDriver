# Copyright (c) 2026 Neil Colvin. MIT with Commons Clause; see LICENSE.
[CmdletBinding()]
param([string]$Version = $env:RELEASE_VERSION)
$ErrorActionPreference = 'Stop'
if ($Version -cnotmatch '^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)-beta\.[1-9][0-9]*$') {
    throw 'Specify the version of a published Native V2 beta.'
}
$tag = "native-v2-v$Version"
if ($env:GITHUB_REF -cne "refs/tags/$tag") { throw 'Run this job from the matching Native V2 prerelease tag.' }
$id = 'CrestronHomeDriver.Apple.AppleTVNativeV2'
$payloadName = 'AppleTVCrestronNativeVideoDriver.pkg'
$packageName = "$id.$Version.nupkg"
$releaseJson = gh api "repos/$env:GITHUB_REPOSITORY/releases/tags/$tag"
if ($LASTEXITCODE -ne 0) { throw 'The public Native V2 prerelease could not be read.' }
$release = $releaseJson | ConvertFrom-Json
if ($release.tag_name -cne $tag -or $release.draft -or !$release.prerelease) {
    throw 'The requested GitHub release is not a published prerelease.'
}
$output = Join-Path $env:RUNNER_TEMP 'native-v2-nuget-prerelease'
$null = New-Item -Path $output -ItemType Directory
gh release download $tag --repo $env:GITHUB_REPOSITORY --dir $output --pattern $packageName --pattern $payloadName
if ($LASTEXITCODE -ne 0) { throw 'The frozen prerequisite assets could not be downloaded.' }
foreach ($file in $packageName, $payloadName) {
    $asset = @($release.assets | Where-Object name -CEQ $file)
    $hash = (Get-FileHash -LiteralPath (Join-Path $output $file)).Hash.ToLowerInvariant()
    if ($asset.Count -ne 1 -or $asset[0].digest -cne "sha256:$hash") { throw "The published asset differs for $file." }
}
$packagePath = Join-Path $output $packageName
$archive = [IO.Compression.ZipFile]::OpenRead($packagePath)
try {
    foreach ($entryName in @('crestron-driver-package.json','README.md','LICENSE',$payloadName,"$id.nuspec")) {
        if (@($archive.Entries | Where-Object FullName -CEQ $entryName).Count -ne 1) {
            throw "The NuGet archive is missing a unique $entryName."
        }
    }
    $reader = [IO.StreamReader]::new($archive.GetEntry('crestron-driver-package.json').Open())
    try { $manifest = $reader.ReadToEnd() | ConvertFrom-Json } finally { $reader.Dispose() }
    $reader = [IO.StreamReader]::new($archive.GetEntry("$id.nuspec").Open())
    try { [xml]$nuspec = $reader.ReadToEnd() } finally { $reader.Dispose() }
    $payload = $archive.GetEntry($payloadName).Open()
    try { $hash = (Get-FileHash -InputStream $payload).Hash.ToLowerInvariant() } finally { $payload.Dispose() }
    if ($manifest.packageId -cne $id -or $manifest.packageVersion -cne $Version -or $manifest.releaseChannel -cne 'beta' -or
        $nuspec.package.metadata.id -cne $id -or $nuspec.package.metadata.version -cne $Version -or
        $manifest.payloadFile -cne $payloadName -or $manifest.payloadSha256 -cne $hash -or
        (Get-FileHash -LiteralPath (Join-Path $output $payloadName)).Hash -ine $hash) {
        throw 'The NuGet wrapper does not match the listed version and standalone payload.'
    }
}
finally { $archive.Dispose() }
& (Join-Path $PSScriptRoot '../tools/Assert-PublicDriverArtifacts.ps1') -Path @($output)
"path=$packagePath" | Add-Content -LiteralPath $env:GITHUB_OUTPUT -Encoding utf8NoBOM
