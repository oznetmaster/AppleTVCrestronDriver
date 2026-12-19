# Prepare the AppleTVCrestronDriverV2 prerelease

Release `0.1.0-beta.5` requires **Crestron Home OS 4.013.0176 Early Access or later**. The package identifies as **AppleTVCrestronDriverV2**, driver build `0.0.001.0021`.

## Prepare and inspect the assets

Use the reviewed `AppleTVCrestronNativeVideoDriver.pkg` generated for beta.5 by Build-LabPackage.ps1. Retain the verified dependency-notices receipt and report with the exact candidate. The source-level and packaging checks are offline. Previous live observations apply to build 0.0.001.0020. Stage from the repository root with PowerShell 7 and the .NET 10 SDK or later. The script validates the package filename, SHA-256, SDK, and driver identity against the maintained manifest.

```powershell
./build/Stage-NativeV2Release.ps1 -Version 0.1.0-beta.5 -Prerelease -FrozenPackagePath $payload
```

Verify the NuGet wrapper has the same beta ID and version as `crestron-driver-package.json`, one root `.pkg` with the same SHA-256, and the root README, user help and notices. The delivery manifest also records the Crestron driver version and firmware floor. Test discovery with **Include prerelease** enabled in Driver Feed Installer 1.1.0 or later.

## Build the Windows installer ZIP

Build on Windows with the .NET Framework 4.7.2 targeting pack and the .NET 10 SDK. From this directory, pass the verified payload from the previous section.

```powershell
pwsh -File ../tools/AppleTVNativeV2Sideload/Build-BetaInstaller.ps1 -PackagePath $payload -OutputDirectory "./artifacts/beta-installer/$($manifest.packageVersion)-$($manifest.driverVersion)"
```

In an empty directory containing only the executable, run `--verify verify.json`, `--self-test self-test.json` and `--extract extracted.pkg`. Check each process exit code, require a valid verification report and ten passing self-tests, and compare the extracted package hash to the manifest. Package the executable, user guide, license, notices and checksums as `AppleTVCrestronDriverV2-Installer.zip`. The executable is unsigned. Upload verification stages the package in Home's import directory. Home installation and configuration still take place in Configure Pro.

The uploader adapts the [Kasa/Tapo test sideloader](https://github.com/oznetmaster/KasaTapoCrestronDriver/tree/0024fc9c0a3c61f06eac39f7d25b761238c7bb1c/tools/TestDriverSideload) under the same license. The upstream source revision and dependency notices are in [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).

## GitHub release

1. Review and commit the Native V2 source and release documentation. Record the final source commit and which test results apply to the supplied payload.
2. Use the tag `native-v2-v0.1.0-beta.5` and mark the GitHub release as a **pre-release**. The legacy release workflow applies to its own `v` tags and packages.
3. Use [RELEASE-NOTES.md](RELEASE-NOTES.md) for the release body. In the GitHub release body, link the user guide and migration section to the tagged source. Attach the frozen `.pkg`, the Windows installer ZIP, the beta NuGet wrapper, the notices, the SHA-256 checksums and the [user guide](HELP.md).
4. Use the package and wrapper names exactly as staged. Use the full package ID `CrestronHomeDriver.Apple.AppleTVCrestronDriverV2` in NuGet. Keep the beta prerelease suffix on any NuGet publication.
5. Run the **AppleTVCrestronDriverV2** workflow from the default branch to verify the frozen GitHub assets. Enable **publish** once the package-scoped NuGet Trusted Publishing policy is active. [Publisher policy settings](https://github.com/oznetmaster/AppleTVCrestronDriver/blob/main/.github/RELEASING.md#appletvcrestrondriverv2-prerelease-feed)

## Hardware checks

The beta's recorded coverage is in [RELEASE-NOTES.md](RELEASE-NOTES.md). Before recommending migration for a production installation, exercise rollback to released V1.5.1, retarget a saved app-launch Quick Action and verify the legacy pairing file stays byte-for-byte unchanged during the Native V2 handoff. Also check install and removal of an expendable app in the Quick Action picker and a route-plus-launch Quick Action with the room initially off.
