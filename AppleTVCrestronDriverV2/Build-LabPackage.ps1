[CmdletBinding(DefaultParameterSetName='Driver')]
param(
    [Parameter(ParameterSetName='Simulation')][switch]$Simulation,
    [Parameter(ParameterSetName='PairVerify')][switch]$PairVerify,
    [Parameter(ParameterSetName='Driver')][string]$ReleaseVersion,
    [string]$ManifestUtilPath = (Join-Path $env:USERPROFILE '.nuget/packages/crestron.devicedrivers.manifestutil/29.0.10/tools/net8.0/any/ManifestUtil.dll'),
    [string]$CecilPath,
    [string]$OutputDirectory,
    [string]$NoticeConsolePath,
    [switch]$NoRestore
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
dotnet build (Join-Path $PSScriptRoot 'AppleTVCrestronDriverV2.csproj') -c Release --no-incremental @restoreOption @versionArgs "-p:LabSimulation=$($Simulation.IsPresent)" "-p:LabPairVerify=$($PairVerify.IsPresent)"
if ($LASTEXITCODE) { throw 'Native Video Server compile failed.' }

$input = Join-Path $bin "$name.dll"
$dependencies = Get-ChildItem -LiteralPath $bin -Filter '*.dll' | Where-Object Name -match '^(AppleTvControlLibrary(\.Discovery)?|AppleTv\.Hap|BouncyCastle\.Cryptography|plist-cil|Microsoft\.Bcl\.(AsyncInterfaces|Memory)|System\.(Buffers|Memory|Numerics\.Vectors|Runtime\.CompilerServices\.Unsafe|Threading\.Tasks\.Extensions)|Hafner\.Compatibility\..+)\.dll$'
if (@($dependencies | Where-Object Name -in 'AppleTvControlLibrary.dll','AppleTvControlLibrary.Discovery.dll','AppleTv.Hap.dll').Count -ne 3) {
    throw 'The maintained Apple TV session libraries are missing.'
}
$list = Join-Path $bin 'merge_inputs.txt'
[IO.File]::WriteAllLines($list, [string[]](@($input) + @($dependencies.FullName)))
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
$noticeDirectory = Join-Path $patched 'IncludeInPkg'
$reportDirectory = (New-Item -ItemType Directory -Path (Join-Path $output ('notice-verification-' + [Guid]::NewGuid().ToString('N')))).FullName
$receipt = Join-Path $reportDirectory 'notices-stage.json'
$report = Join-Path $reportDirectory 'packaged-notices.json'
$console = & (Join-Path $repo 'tools/Get-DependencyNoticeConsole.ps1') -ConsolePath $NoticeConsolePath -ToolDirectory (Join-Path $repo 'artifacts/notice-console')
$inventory = Join-Path $repo 'dependency-notices.json'
$notice = Join-Path $noticeDirectory 'THIRD-PARTY-NOTICES.txt'
if (Test-Path -LiteralPath $notice) { Remove-Item -LiteralPath $notice }
& $console submission dependency-notices stage --manifest $inventory --merge-inputs $list --driver-assembly $input --include-directory $noticeDirectory --receipt $receipt
if ($LASTEXITCODE) { throw 'Dependency notices staging failed.' }
dotnet exec --roll-forward LatestMajor $ManifestUtilPath --file $payload --lib $bin --output $output
if ($LASTEXITCODE) { throw 'ManifestUtil 29 failed.' }
$package = Join-Path $output "$name.pkg"
& "$scripts/FixPkgPathSeparators.ps1" -PkgPath $package
& $console submission dependency-notices verify --manifest $inventory --merge-inputs $list --driver-assembly $input --receipt $receipt --package $package --report $report
if ($LASTEXITCODE) { throw 'Packaged dependency notices verification failed.' }
$zip = [IO.Compression.ZipFile]::OpenRead($package)
try {
    $entry = $zip.GetEntry("$name.dat")
    if ($null -eq $entry) { throw 'The package has no native driver manifest.' }
    $reader = [IO.StreamReader]::new($entry.Open())
    try { $manifest = $reader.ReadToEnd() | ConvertFrom-Json }
    finally { $reader.Dispose() }
    if ($manifest.sdkVersion -ne '29.0000.0000' -or $manifest.deviceType -ne 'Video Server' -or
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
