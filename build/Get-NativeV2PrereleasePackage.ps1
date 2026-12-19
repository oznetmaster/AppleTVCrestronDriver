# Copyright (c) 2026 Neil Colvin. MIT with Commons Clause; see LICENSE.
[CmdletBinding()]
param([string]$Version = $env:RELEASE_VERSION, [string]$SourceCommit = $env:RELEASE_SOURCE_COMMIT)
$ErrorActionPreference = 'Stop'
if ($Version -cnotmatch '^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)-beta\.[1-9][0-9]*$') {
    throw 'Specify the version of a published Native V2 beta.'
}
$tag = "native-v2-v$Version"
if ($SourceCommit -cnotmatch '^[0-9a-f]{40}$' -or $env:GITHUB_REF -cne "refs/heads/$env:RELEASE_DEFAULT_BRANCH") {
    throw 'Run from the default branch with the full reviewed prerelease source commit.'
}
$remote = @(git ls-remote "https://github.com/$env:GITHUB_REPOSITORY.git" "refs/tags/$tag" "refs/tags/$tag^{}")
if ($LASTEXITCODE -ne 0 -or $remote.Count -notin 1,2) { throw 'The public prerelease tag could not be resolved.' }
$tagSha = if ($remote.Count -eq 2) { ($remote | Where-Object { $_.EndsWith("refs/tags/$tag^{}") }).Split()[0] } else { $remote[0].Split()[0] }
if ($tagSha -cne $SourceCommit) { throw 'The public tag does not match the reviewed source commit.' }
$id = 'CrestronHomeDriver.Apple.AppleTVCrestronDriverV2'
$payloadName = 'AppleTVCrestronNativeVideoDriver.pkg'
$packageName = "$id.$Version.nupkg"
$releaseJson = gh api "repos/$env:GITHUB_REPOSITORY/releases/tags/$tag"
if ($LASTEXITCODE -ne 0) { throw 'The public Native V2 prerelease could not be read.' }
$release = $releaseJson | ConvertFrom-Json
if ($release.tag_name -cne $tag -or $release.target_commitish -cne $SourceCommit -or $release.draft -or !$release.prerelease) {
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
    foreach ($entryName in @('crestron-driver-package.json','README.md','LICENSE','THIRD-PARTY-NOTICES.txt',$payloadName,"$id.nuspec")) {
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
    $notice = $archive.GetEntry('THIRD-PARTY-NOTICES.txt').Open()
    try { $wrapperNoticeHash = (Get-FileHash -InputStream $notice).Hash } finally { $notice.Dispose() }
    $raw = [IO.Compression.ZipFile]::OpenRead((Join-Path $output $payloadName))
    try {
        $entry = $raw.GetEntry('THIRD-PARTY-NOTICES.txt')
        if (!$entry) { throw 'Raw driver package is missing dependency notices.' }
        $notice = $entry.Open()
        try { $rawNoticeHash = (Get-FileHash -InputStream $notice).Hash } finally { $notice.Dispose() }
        if ($wrapperNoticeHash -ine $rawNoticeHash) { throw 'Wrapper notices differ from the raw driver package.' }
    } finally { $raw.Dispose() }
}
finally { $archive.Dispose() }
& (Join-Path $PSScriptRoot '../tools/Assert-PublicDriverArtifacts.ps1') -Path @($output)
"path=$packagePath" | Add-Content -LiteralPath $env:GITHUB_OUTPUT -Encoding utf8NoBOM
