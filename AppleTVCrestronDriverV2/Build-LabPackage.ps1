[CmdletBinding(DefaultParameterSetName='Driver')]
param(
    [Parameter(ParameterSetName='Simulation')][switch]$Simulation,
    [Parameter(ParameterSetName='PairVerify')][switch]$PairVerify,
    [Parameter(ParameterSetName='Driver')][string]$ReleaseVersion,
    [string]$ManifestUtilPath = (Join-Path $env:USERPROFILE '.nuget/packages/crestron.devicedrivers.manifestutil/30.0.9/tools/net8.0/any/ManifestUtil.dll'),
    [string]$CecilPath,
    [string]$OutputDirectory,
    [Parameter(Mandatory)][string]$DevToolsConsole,
    [switch]$NoRestore,
    [switch]$NoBuild
)
$ErrorActionPreference = 'Stop'
$name = if ($Simulation) { 'AppleTVCrestronNativeVideoSimulation' } elseif ($PairVerify) { 'AppleTVCrestronNativeVideoPairVerify' } else { 'AppleTVCrestronNativeVideoDriver' }
$manifestName = if ($Simulation -or $PairVerify) { "$name.json" } else { 'AppleTVCrestronDriverV2.json' }
$sourceManifest = Join-Path $PSScriptRoot $manifestName
$general = (Get-Content -LiteralPath $sourceManifest -Raw | ConvertFrom-Json).GeneralInformation
$model = $general.BaseModel
$version = $general.DriverVersion
$repo = Split-Path $PSScriptRoot -Parent
$scripts = Join-Path $repo 'AppleTVCrestronDriver'
$legacyExtension = Join-Path $repo 'AppleTVCrestronExtensionDriver'
$bin = Join-Path $PSScriptRoot 'bin/Release/net472'
$output = if ($OutputDirectory) { $OutputDirectory } else { Join-Path $PSScriptRoot "artifacts/$name" }
$references = 'C:/Program Files (x86)/Reference Assemblies/Microsoft/Framework/.NETFramework/v4.7.2'
$framework = 'C:/Windows/Microsoft.NET/Framework64/v4.0.30319'
[string[]]$restoreOption = if ($NoRestore) { '--no-restore' } else { @() }
$versionArgs = @()
if ($ReleaseVersion) {
    if ($ReleaseVersion -cnotmatch '^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)$') { throw 'Use a three-part stable Native V2 version.' }
    $version = "$ReleaseVersion.0"
    if ([version]$version -le [version]$general.DriverVersion) { throw 'The release must be newer than the checked-in Native V2 driver.' }
    $stamped = Get-Content -LiteralPath $sourceManifest -Raw | ConvertFrom-Json
    $stamped.GeneralInformation.DriverVersion = $version
    $generatedManifest = Join-Path ([IO.Directory]::CreateDirectory((Join-Path $PSScriptRoot 'obj/native-v2-release')).FullName) "$name.json"
    $stamped | ConvertTo-Json -Depth 100 | Set-Content -LiteralPath $generatedManifest -Encoding utf8NoBOM
    $versionArgs = @("-p:NativeVideoManifest=$generatedManifest", "-p:Version=$ReleaseVersion")
}
if ($NoBuild) {
    if ($Simulation -or $PairVerify -or $ReleaseVersion) { throw 'Use an inspected existing Release driver build only.' }
} else {
    dotnet build (Join-Path $PSScriptRoot 'AppleTVCrestronDriverV2.csproj') -c Release --no-incremental @restoreOption @versionArgs "-p:LabSimulation=$($Simulation.IsPresent)" "-p:LabPairVerify=$($PairVerify.IsPresent)"
    if ($LASTEXITCODE) { throw 'Native Video Server compile failed.' }
}

$input = Join-Path $bin "$name.dll"
$dependencies = Get-ChildItem -LiteralPath $bin -Filter '*.dll' | Where-Object Name -match '^(HomePlaybackProtection|Renci\.SshNet|Microsoft\.Extensions\.(Logging|DependencyInjection)\.Abstractions|System\.(Formats\.Asn1|Diagnostics\.DiagnosticSource)|Google\.Protobuf|AppleTvControlLibrary(\.Discovery|\.Mrp)?|AppleTv\.Hap|BouncyCastle\.Cryptography|plist-cil|Microsoft\.Bcl\.(AsyncInterfaces|Memory)|System\.(Buffers|Memory|Numerics\.Vectors|Runtime\.CompilerServices\.Unsafe|Threading\.Tasks\.Extensions)|Hafner\.Compatibility\..+)\.dll$'
if (@($dependencies | Where-Object Name -in 'AppleTvControlLibrary.dll','AppleTvControlLibrary.Discovery.dll','AppleTv.Hap.dll').Count -ne 3) {
    throw 'The maintained Apple TV session libraries are missing.'
}
$list = Join-Path $bin 'merge_inputs.txt'
[IO.File]::WriteAllLines($list, [string[]](@($input) + @($dependencies.FullName)))
$snapshot=New-Item -ItemType Directory -Path (Join-Path $bin ('review-'+[guid]::NewGuid().ToString('N'))) -Force
$raw=Join-Path $snapshot.FullName "$name.dll"
Copy-Item -LiteralPath $input -Destination $raw -Force
$reviewList=Join-Path $snapshot.FullName 'original-inputs.txt'
[IO.File]::WriteAllLines($reviewList,[string[]](@($raw)+@($dependencies.FullName)))
$noticeArgs=@('--manifest',"$PSScriptRoot/dependency-notices.json",'--merge-inputs',$reviewList,'--driver-assembly',$raw,'--receipt',"$($snapshot.FullName)/receipt.json")
& $DevToolsConsole submission dependency-notices stage @noticeArgs --include-directory $snapshot.FullName
if($LASTEXITCODE){throw 'Notice verification failed'}
& "$scripts/ILRepackMerge.ps1" -TargetPath $input -InputListFile $list -LibDir $bin -FxRefDir $references -FxRuntimeDir $framework
if ($LASTEXITCODE) { throw 'Native Video Server merge failed.' }

$patched = Join-Path $bin 'patched'
$payload = Join-Path $patched "$name.dll"
& "$scripts/PatchMergedAssembly.ps1" -AssemblyPath $input -OutputPath $payload -ReferenceAssemblyDirectory $references -SdkLibDir $bin -CecilPath $CecilPath
if ($LASTEXITCODE) { throw 'Native Video Server compatibility patch failed.' }
foreach ($folder in @('Translations', 'UiDefinitions')) {
    $resources = Join-Path $patched "IncludeInPkg/$folder"
    New-Item -ItemType Directory -Path $resources -Force | Out-Null
    Get-ChildItem -LiteralPath (Join-Path $legacyExtension "IncludeInPkg/$folder") -File |
        Where-Object Extension -in '.json','.xml' | Copy-Item -Destination $resources -Force
}
New-Item -ItemType Directory -Path $output -Force | Out-Null
Copy-Item -LiteralPath "$($snapshot.FullName)/THIRD-PARTY-NOTICES.txt" -Destination "$patched/IncludeInPkg" -Force
dotnet exec --roll-forward LatestMajor $ManifestUtilPath --file $payload --lib $bin --output $output
if ($LASTEXITCODE) { throw 'ManifestUtil 30 failed.' }
$package = Join-Path $output "$name.pkg"
& "$scripts/FixPkgPathSeparators.ps1" -PkgPath $package
& $DevToolsConsole submission dependency-notices verify @noticeArgs --package $package --report "$output/packaged-notices.json"
if($LASTEXITCODE){throw 'Invalid package notices'}
$zip = [IO.Compression.ZipFile]::OpenRead($package)
try {
    $entry = $zip.GetEntry("$name.dat")
    if ($null -eq $entry) { throw 'The package has no native driver manifest.' }
    $reader = [IO.StreamReader]::new($entry.Open())
    try { $manifest = $reader.ReadToEnd() | ConvertFrom-Json }
    finally { $reader.Dispose() }
    if ($manifest.sdkVersion -ne '30.0000.0000' -or $manifest.deviceType -ne 'Video Server' -or
        $manifest.baseModel -cne $model -or [guid]$manifest.driverId -ne [guid]$general.Guid -or
        [version]$manifest.driverVersion -ne [version]$version) {
        throw 'Unexpected Native V2 package identity.'
    }
    if (@($zip.Entries | Where-Object { $_.FullName -match '(?i)credentials|\.(pdf|dpapi)$' }).Count) {
        throw 'Unexpected private or submission file in the lab package.'
    }
    [ordered]@{
        Model = $manifest.baseModel
        Guid = $manifest.driverId
        Version = $manifest.driverVersion
        ManifestSdk = $manifest.sdkVersion
        Package = $package
        Sha256 = (Get-FileHash -LiteralPath $package).Hash.ToLowerInvariant()
    } | ConvertTo-Json | Set-Content (Join-Path $output 'Candidate.json')
}
finally { $zip.Dispose() }
Get-Content (Join-Path $output 'Candidate.json')
