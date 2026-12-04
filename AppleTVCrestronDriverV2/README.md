# AppleTVCrestronDriverV2 for Crestron Home

AppleTVCrestronDriverV2 is an Apple TV Entity V2 driver for Crestron Home that combines Apple TV control and media control in one device. It registers a selectable HDMI source and provides navigation, playback controls, a touch panel app launcher and one programmable launch command per installed app.

**Requires Crestron Home OS 4.013.0176 Early Access or later.** The beta was tested on build 4.013.0176. Older firmware is unsupported.

- **Beta release:** `0.1.0-beta.2`
- **Driver build:** `0.0.001.0020`
- **Model in Configure Pro:** **AppleTVCrestronDriverV2**
- **Installable package:** `AppleTVCrestronNativeVideoDriver.pkg`
- **Windows upload option:** `AppleTVCrestronDriverV2-Installer.zip`

Use the [user and installer guide](HELP.md) to install, pair, route and create Quick Actions. Existing V1 users should follow the [migration and rollback procedure](HELP.md#migrate-from-v1). See the [release notes](RELEASE-NOTES.md), [changelog](CHANGELOG.md) and [release preparation guide](RELEASE.md).

## Build from source

Run `pwsh -File Build-LabPackage.ps1` from this directory with Crestron ManifestUtil 29 and the .NET Framework 4.7.2 reference assemblies available. The build writes the live package and its SHA-256 receipt under `artifacts/AppleTVCrestronNativeVideoDriver`. The lab script also offers simulation and pairing-verification variants for development.
