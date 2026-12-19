# AppleTVCrestronDriverV2 for Crestron Home

AppleTVCrestronDriverV2 is an Apple TV Entity V2 driver for Crestron Home that combines Apple TV control and media control in one device. It registers a selectable HDMI source and provides navigation, playback controls, a touch panel app launcher and one programmable launch command per installed app.

**Requires Crestron Home OS 4.013.0176 Early Access or later.** Driver build 0.0.001.0020 was tested on Home build 4.013.0176. Beta.5 is the offline-validated packaging update. Older firmware is unsupported.

- **Beta release:** `0.1.0-beta.5`
- **Driver build:** `0.0.001.0021`
- **Model in Configure Pro:** **AppleTVCrestronDriverV2**
- **Installable package:** `AppleTVCrestronNativeVideoDriver.pkg`
- **Windows upload option:** `AppleTVCrestronDriverV2-Installer.zip`

## Install from a NuGet feed

1. Download and open [Crestron Home Driver Feed Installer 1.1.0 or later](https://github.com/oznetmaster/Crestron-Home-Driver-Feed-Installer/releases/latest).
2. Once beta.5 is available on NuGet.org, use the default **Feed URL** of `https://api.nuget.org/v3/index.json`. To install from a downloaded `.nupkg`, put the file in a local folder and enter that folder in **Feed URL**.
3. Select **Include prerelease**, search for `CrestronHomeDriver.Apple.AppleTVCrestronDriverV2`, and select `0.1.0-beta.5`.
4. Choose **Download and inspect selected package**. Check the firmware requirement in **README** and the package version in **Manifest**. Select your processor, then choose **Upload selected** for the cached package.

In Configure Pro, add **AppleTVCrestronDriverV2** or update an existing instance when Home offers an update. Beta.4 changes the NuGet package ID and retains driver build `0.0.001.0021` from beta.3. If build `0.0.001.0021` is already installed, there is no driver update to apply. Follow the [firmware and migration instructions](HELP.md) for a new installation or a move from an earlier driver.

Use the [user and installer guide](HELP.md) to install, pair, route and create Quick Actions. Existing V1 users should follow the [migration and rollback procedure](HELP.md#migrate-from-v1). See the [release notes](RELEASE-NOTES.md), [changelog](CHANGELOG.md) and [release preparation guide](RELEASE.md).

## Build from source

Run `pwsh -File Build-LabPackage.ps1` from this directory with Crestron ManifestUtil 29 and the .NET Framework 4.7.2 reference assemblies available. The build writes the live package and its SHA-256 receipt under `artifacts/AppleTVCrestronNativeVideoDriver`. The lab script also offers simulation and pairing-verification variants for development.
