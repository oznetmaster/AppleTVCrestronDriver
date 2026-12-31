# AppleTVCrestronDriverV2 changelog

## [0.4.0-beta.1](https://github.com/oznetmaster/AppleTVCrestronDriver/releases/tag/native-v2-v0.4.0-beta.1)

- Adds **App List Changed** and change events for selected app ID, selected app name, playback app and playback state, plus playback title.
- Keeps Home events available independently of the optional grid. The forthcoming Touchpanel Direct 1.1 release can use the published list without a Home sequence.
- Apple TV checks the installed list on connection and during its existing five-minute Companion refresh. An app still waiting to download may appear on the TV before it appears in the list. The Home selection and the app reporting playback can differ.
- Driver build 0.0.001.0053; SDK 30.

## [0.3.0-beta.1](https://github.com/oznetmaster/AppleTVCrestronDriver/releases/tag/native-v2-v0.3.0-beta.1)

- Optional processor-local Touchpanel Direct app grid, disabled by default.
- Correct MRP pause-position projection and accept subsequent position feedback and backward seeks.
- Bounded Apple TV command-history and timing diagnostics; updated reviewed MRP source and shared media pin.
- Driver build 0.0.001.0050; SDK 30.

## 0.2.0-beta.1

- Adds Now Playing, optional resume on selection and availability protection.
- Adds opt-in playback protection using verified processor SSH and the Home media source ID.
- Uses AppleTvControlLibrary, AppleTvControlLibrary.Discovery and AppleTvControlLibrary.Mrp 2.2.9. V2 builds with SDK 30.

## [0.1.0-beta.5](https://github.com/oznetmaster/AppleTVCrestronDriver/releases/tag/native-v2-v0.1.0-beta.5)

- Include the reviewed driver copyright and exact merged-dependency license notices inside the raw Crestron package.
- Verify the embedded notice bytes against the actual merge inputs and retain the notice receipt. Driver build `0.0.001.0021`.

## 0.1.0-beta.4

- Renamed the NuGet package to `CrestronHomeDriver.Apple.AppleTVCrestronDriverV2` and the publishing workflow to `AppleTVCrestronDriverV2`.
- Updated Driver Feed Installer instructions for the new package ID. The Crestron package retains the exact beta.3 payload and driver build `0.0.001.0020`.

## 0.1.0-beta.3

- Ship a NuGet wrapper with the installer manifest, root README, and verified payload SHA-256 for prerelease discovery in the Driver Feed Installer.
- Reuse the processor-tested beta.2 driver package, build `0.0.001.0020`, with the **4.013.0176 Early Access or later** firmware requirement.

## 0.1.0-beta.2

- Use `AppleTVCrestronDriverV2` as the Configure Pro model, the release and installer name, and the name for future Crestron submission.
- Retain the beta.1 driver GUID, credential storage and configuration schema. The firmware floor remains **Crestron Home OS 4.013.0176 Early Access or later**.

## 0.1.0-beta.1

### Added

- A single Entity Model V2 Video Server that provides HDMI source routing, touch panel app selection and handheld remote controls.
- First-time pairing with the code shown by Apple TV, saved Native V2 credentials and read-only lookup of matching legacy V1 credentials.
- Automatic rediscovery and updates to the saved Apple TV device name after a tvOS rename.
- A programmable `Launch <app name>` command for each installed app and automatic app-list refresh.

### Fixed

- Sync the advertised tvOS name to Native V2's own saved pairing record after authenticated discovery. Preserve the original keys, other metadata and existing legacy V1 pairing files.

### Compatibility

- Requires Crestron Home OS **4.013.0176 Early Access or later**. This beta's driver build is `0.0.001.0019`.
- On the TSR-310, **Back** and a quick tap of **Menu** step back one screen. **Home** opens the Apple TV Home Screen.
- Existing 1.x installations use the [separate-device migration and rollback procedure](HELP.md#migrate-from-v1).
