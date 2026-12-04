[CmdletBinding(DefaultParameterSetName='Driver')]
param(
    [Parameter(ParameterSetName='Simulation')][switch]$Simulation,
    [Parameter(ParameterSetName='PairVerify')][switch]$PairVerify,
    [string]$ManifestUtilPath = (Join-Path $env:USERPROFILE '.nuget/packages/crestron.devicedrivers.manifestutil/29.0.10/tools/net8.0/any/ManifestUtil.dll'),
    [string]$CecilPath,
    [switch]$NoRestore
)
$ErrorActionPreference = 'Stop'
$name = if ($Simulation) { 'AppleTVCrestronNativeVideoSimulation' } elseif ($PairVerify) { 'AppleTVCrestronNativeVideoPairVerify' } else { 'AppleTVCrestronNativeVideoDriver' }
$model = if ($Simulation) { 'Apple TV Native V2 Simulation' } elseif ($PairVerify) { 'Apple TV Native V2 Pair Verify' } else { 'Apple TV Native V2 Lab' }
$version = if ($Simulation -or $PairVerify) { '0.0.001.0001' } else { '0.0.001.0019' }
$repo = Split-Path $PSScriptRoot -Parent
$scripts = Join-Path $repo 'AppleTVCrestronDriver'
$legacyExtension = Join-Path $repo 'AppleTVCrestronExtensionDriver'
$bin = Join-Path $PSScriptRoot 'bin/Release/net472'
$output = Join-Path $PSScriptRoot "artifacts/$name"
$references = 'C:/Program Files (x86)/Reference Assemblies/Microsoft/Framework/.NETFramework/v4.7.2'
$framework = 'C:/Windows/Microsoft.NET/Framework64/v4.0.30319'
[string[]]$restoreOption = if ($NoRestore) { '--no-restore' } else { @() }
dotnet build (Join-Path $PSScriptRoot 'AppleTVCrestronNativeVideoDriver.csproj') -c Release --no-incremental @restoreOption "-p:LabSimulation=$($Simulation.IsPresent)" "-p:LabPairVerify=$($PairVerify.IsPresent)"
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
dotnet exec --roll-forward LatestMajor $ManifestUtilPath --file $payload --lib $bin --output $output
if ($LASTEXITCODE) { throw 'ManifestUtil 29 failed.' }
$package = Join-Path $output "$name.pkg"
& "$scripts/FixPkgPathSeparators.ps1" -PkgPath $package
$zip = [IO.Compression.ZipFile]::OpenRead($package)
try {
    $entry = $zip.GetEntry("$name.dat")
    if ($null -eq $entry) { throw 'The package has no native driver manifest.' }
    $reader = [IO.StreamReader]::new($entry.Open())
    try { $manifest = $reader.ReadToEnd() | ConvertFrom-Json }
    finally { $reader.Dispose() }
    if ($manifest.sdkVersion -ne '29.0000.0000' -or $manifest.deviceType -ne 'Video Server' -or
        $manifest.baseModel -ne $model -or $manifest.driverVersion -ne $version) {
        throw 'Unexpected lab package identity.'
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
