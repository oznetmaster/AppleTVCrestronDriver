# Prepare the AppleTVCrestronDriverV2 prerelease

Release `0.1.0-beta.2` requires **Crestron Home OS 4.013.0176 Early Access or later**. Keep it on the beta channel. The package identifies as **AppleTVCrestronDriverV2**, driver build `0.0.001.0020`.

## Prepare and inspect the assets

Use the exact hardware-tested `AppleTVCrestronNativeVideoDriver.pkg` with the supplied SHA-256. Run the following from this directory with PowerShell 7 and the .NET 10 SDK or later. The payload filename must match the manifest.

```powershell
$manifest = Get-Content ./crestron-driver-package.json -Raw | ConvertFrom-Json
$payload = (Resolve-Path "./artifacts/AppleTVCrestronNativeVideoDriver/$($manifest.payloadFile)").Path
if ((Get-FileHash -LiteralPath $payload -Algorithm SHA256).Hash -ine $manifest.payloadSha256) {
    throw "The package does not match this beta's tested payload."
}
$license = (Resolve-Path ../LICENSE).Path
dotnet pack "./$($manifest.packageId).nuspec" --output ./artifacts/beta "-p:driverPackage=$payload" "-p:licensePath=$license"
if ($LASTEXITCODE -ne 0) { throw "Beta packaging failed." }
```

Verify the NuGet wrapper has the same beta ID and version as `crestron-driver-package.json`, one root `.pkg` with the same SHA-256, and the README, user help and notices. The Crestron driver version and firmware floor are also recorded in the delivery manifest for clients that display those fields. The current Driver Feed Installer searches stable versions only. Use the Windows uploader or standalone `.pkg` for this beta.

## Build the Windows installer ZIP

Build on Windows with the .NET Framework 4.7.2 targeting pack and the .NET 10 SDK. From this directory, pass the verified payload from the previous section.

```powershell
pwsh -File ../tools/AppleTVNativeV2Sideload/Build-BetaInstaller.ps1 -PackagePath $payload -OutputDirectory "./artifacts/beta-installer/$($manifest.packageVersion)-$($manifest.driverVersion)"
```

In an empty directory containing only the executable, run `--verify verify.json`, `--self-test self-test.json` and `--extract extracted.pkg`. Check each process exit code, require a valid verification report and ten passing self-tests, and compare the extracted package hash to the manifest. Package the executable, user guide, license, notices and checksums as `AppleTVCrestronDriverV2-Installer.zip`. The executable is unsigned. Upload verification stages the package in Home's import directory. Home installation and configuration still take place in Configure Pro.

The uploader adapts the [Kasa/Tapo test sideloader](https://github.com/oznetmaster/KasaTapoCrestronDriver/tree/0024fc9c0a3c61f06eac39f7d25b761238c7bb1c/tools/TestDriverSideload) under the same license. The upstream source revision and dependency notices are in [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).

## GitHub release

1. Review and commit the Native V2 source and release documentation. Record the final source commit and which test results apply to the supplied payload.
2. Use the tag `native-v2-v0.1.0-beta.2` and mark the GitHub release as a **pre-release**. The legacy release workflow applies to its own `v` tags and packages.
3. Use [RELEASE-NOTES.md](RELEASE-NOTES.md) for the release body. In the GitHub release body, link the user guide and migration section to the tagged source. Attach the frozen `.pkg`, the Windows installer ZIP, the beta NuGet wrapper, the notices, the SHA-256 checksums and the [user guide](HELP.md).
4. Use the package and wrapper names exactly as staged. Keep the beta prerelease suffix on any NuGet publication.

## Hardware checks

The beta's recorded coverage is in [RELEASE-NOTES.md](RELEASE-NOTES.md). Before recommending migration for a production installation, exercise rollback to released V1.5.1, retarget a saved app-launch Quick Action and verify the legacy pairing file stays byte-for-byte unchanged during the Native V2 handoff. Also check install and removal of an expendable app in the Quick Action picker and a route-plus-launch Quick Action with the room initially off.
