# AppleTVCrestronDriverV2 for Crestron Home

## Current beta

Apple TV V2 0.4.0-beta.1 is a prerelease. Requires Crestron Home 4.013.0179 Early Access or later with Crestron Drivers SDK 30 support.

Clone with `git clone --recurse-submodules`. In an existing checkout, run `git submodule update --init --recursive`. The checkout pins the shared media implementation at `shared/CrestronHomeMediaCommon`. It also pins the reviewed AppleTVControlLibrary source at `shared/AppleTVControlLibrary` (MRP commit `eba7818c63591e5ed01e04c9fba07d0dcd0cd008`); Companion, Discovery and the bundled HAP assembly use the released 2.2.9 packages.

AppleTVCrestronDriverV2 is an Apple TV Entity V2 driver for Crestron Home that combines Apple TV control and media control in one device. It registers a selectable HDMI source and provides navigation, playback controls, a touch panel app launcher and one programmable launch command per installed app.

- **Beta release:** `0.4.0-beta.1`
- **Driver build:** `0.0.001.0053`
- **Model in Configure Pro:** **AppleTVCrestronDriverV2**
- **Installable package:** `AppleTVCrestronNativeVideoDriver.pkg`
- **Windows upload option:** `AppleTVCrestronDriverV2-Installer.zip`

## Install from a NuGet feed

1. Download and open [Crestron Home Driver Feed Installer 1.1.0 or later](https://github.com/oznetmaster/Crestron-Home-Driver-Feed-Installer/releases/latest).
2. On NuGet.org, use the default **Feed URL** of `https://api.nuget.org/v3/index.json`. To install from a downloaded `.nupkg`, put the file in a local folder and enter that folder in **Feed URL**.
3. Select **Include prerelease**, search for `CrestronHomeDriver.Apple.AppleTVCrestronDriverV2`, and select `0.4.0-beta.1`.
4. Choose **Download and inspect selected package**. Check the firmware requirement in **README** and the package version in **Manifest**. Select your processor, then choose **Upload selected** for the cached package.

In Configure Pro, add **AppleTVCrestronDriverV2** or update an existing instance when Home offers an update. Follow the [firmware and migration instructions](https://github.com/oznetmaster/AppleTVCrestronDriver/blob/native-v2-v0.4.0-beta.1/AppleTVCrestronDriverV2/HELP.md) for a new installation or a move from an earlier driver.

Use the [user and installer guide](https://github.com/oznetmaster/AppleTVCrestronDriver/blob/native-v2-v0.4.0-beta.1/AppleTVCrestronDriverV2/HELP.md) to install, pair, route and create Quick Actions. Existing V1 users should follow the [migration and rollback procedure](https://github.com/oznetmaster/AppleTVCrestronDriver/blob/native-v2-v0.4.0-beta.1/AppleTVCrestronDriverV2/HELP.md#migrate-from-v1). See the [release notes](https://github.com/oznetmaster/AppleTVCrestronDriver/blob/native-v2-v0.4.0-beta.1/AppleTVCrestronDriverV2/RELEASE-NOTES.md), [changelog](https://github.com/oznetmaster/AppleTVCrestronDriver/blob/native-v2-v0.4.0-beta.1/AppleTVCrestronDriverV2/CHANGELOG.md) and [release preparation guide](https://github.com/oznetmaster/AppleTVCrestronDriver/blob/native-v2-v0.4.0-beta.1/AppleTVCrestronDriverV2/RELEASE.md).

## Build from source

Run `Build-LabPackage.ps1` from this directory with Crestron ManifestUtil 30.0.9, ILRepack, the .NET Framework 4.7.2 reference assemblies and the DevTools console available. The build writes the live package and its SHA-256 receipt under `artifacts/AppleTVCrestronNativeVideoDriver`. The lab script also offers simulation and pairing-verification variants for development.

## Touchpanel Direct app grid

Leave **Enable Touchpanel Direct app grid** off for ordinary Home controls. The grid defaults to off. A source ID used for playback protection alone does not enable the grid. Check the setting after upgrading.

To show installed apps on a compatible Touchpanel Direct project, enable the option on each participating player and supply its **Home media source ID**. Home assigns separate media source and device IDs. Use the media source ID here. Assign each player a distinct ID, including players in the same room. The grid works independently of playback protection. Match that player and source in the panel profile.

Read `appGridStatus` to check the connection. **Disabled** opens no listener. **Waiting for player** needs a ready player with a catalogue. **Listening** means the processor-local service is waiting for Touchpanel Direct. **Connected** means a subscriber has connected. For **Port unavailable**, check for another source using the same local port (20000 plus the last four decimal digits of the source ID), resolve the overlap and reapply the setting. Never expose this port on the LAN. Turning the option off closes the subscription and keeps the normal Home commands available.

## Automation and app discovery

Apple TV checks the installed list on connection and during its existing five-minute Companion refresh. An app still waiting to download may appear on the TV before it appears in the list. The Home selection and the app reporting playback can differ.

[Configure app list, selection and playback events](https://github.com/oznetmaster/AppleTVCrestronDriver/blob/native-v2-v0.4.0-beta.1/AppleTVCrestronDriverV2/HELP.md#home-programming-events). Automatic grid updates require a compatible panel profile and the forthcoming Touchpanel Direct 1.1 release. The first list establishes a baseline. A list change updates all subscribed grids without a separate Home sequence.
