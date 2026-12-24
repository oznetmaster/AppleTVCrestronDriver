# AppleTVCrestronDriverV2 for Crestron Home

## Current beta

Apple TV V2 0.2.0-beta.1 contains Crestron driver build `0.0.001.0039`. Requires Crestron Home 4.013.0179 Early Access or later with Crestron Drivers SDK 30 support.

Clone with `git clone --recurse-submodules`. In an existing checkout, run `git submodule update --init --recursive`. The checkout pins CrestronHomeMediaCommon at `shared/CrestronHomeMediaCommon`.

AppleTVCrestronDriverV2 is an Apple TV Entity V2 driver for Crestron Home that combines Apple TV control and media control in one device. It registers a selectable HDMI source and provides navigation, playback controls, a touch panel app launcher and one programmable launch command per installed app.

- **Beta release:** `0.2.0-beta.1`
- **Driver build:** `0.0.001.0039`
- **Model in Configure Pro:** **AppleTVCrestronDriverV2**
- **Installable package:** `AppleTVCrestronNativeVideoDriver.pkg`
- **Windows upload option:** `AppleTVCrestronDriverV2-Installer.zip`

## Install from a NuGet feed

1. Download and open [Crestron Home Driver Feed Installer 1.1.0 or later](https://github.com/oznetmaster/Crestron-Home-Driver-Feed-Installer/releases/latest).
2. On NuGet.org, use the default **Feed URL** of `https://api.nuget.org/v3/index.json`. To install from a downloaded `.nupkg`, put the file in a local folder and enter that folder in **Feed URL**.
3. Select **Include prerelease**, search for `CrestronHomeDriver.Apple.AppleTVCrestronDriverV2`, and select `0.2.0-beta.1`.
4. Choose **Download and inspect selected package**. Check the firmware requirement in **README** and the package version in **Manifest**. Select your processor, then choose **Upload selected** for the cached package.

In Configure Pro, add **AppleTVCrestronDriverV2** or update an existing instance when Home offers an update. Follow the [firmware and migration instructions](HELP.md) for a new installation or a move from an earlier driver.

Use the [user and installer guide](HELP.md) to install, pair, route and create Quick Actions. Existing V1 users should follow the [migration and rollback procedure](HELP.md#migrate-from-v1). See the [release notes](RELEASE-NOTES.md), [changelog](CHANGELOG.md) and [release preparation guide](RELEASE.md).

## Build from source

Run `Build-LabPackage.ps1` from this directory with Crestron ManifestUtil 30.0.9, ILRepack, the .NET Framework 4.7.2 reference assemblies and the DevTools console available. The build writes the live package and its SHA-256 receipt under `artifacts/AppleTVCrestronNativeVideoDriver`. The lab script also offers simulation and pairing-verification variants for development.
