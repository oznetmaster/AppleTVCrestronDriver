# AppleTVCrestronDriverV2 0.1.0-beta.5

Beta.5 adds the driver copyright and reviewed dependency notices to the raw Crestron package, verified by the DevTools dependency-notices stage and verify commands. The new driver build is `0.0.001.0021`. The GUID, configuration, pairing schema, SDK floor and Apple TV client dependencies are retained. This build is validated offline; the processor-tested build and observations below apply to beta.2 through beta.4.

**Requires Crestron Home OS 4.013.0176 Early Access or later.**

## Installation

Update the existing AppleTVCrestronDriverV2 instance using the new package in Configure Pro. The Windows uploader and Driver Feed Installer (Include prerelease) are also supported. See [HELP.md](HELP.md).

## Offline verification

The workstation suite passed 154 tests; 15 processor-dependent cases were skipped there and passed in the offline lifecycle harness. All 10 installer self-tests passed and extraction matched the standalone package. DevTools verified 21 merged library assemblies and the exact notice bytes. The shared public artifact guard passed.

## Previous beta evidence

Beta.4 changes the NuGet package ID to `CrestronHomeDriver.Apple.AppleTVCrestronDriverV2` and packages the same processor-tested `.pkg` as beta.3. The NuGet wrapper includes the root `crestron-driver-package.json` installer manifest, the payload SHA-256, the package README, and the installation and migration guide. Use **Include prerelease** in Crestron Home Driver Feed Installer 1.1.0 or later.

**Requires Crestron Home OS 4.013.0176 Early Access or later.** Build 4.013.0176 is the tested baseline. Driver build `0.0.001.0020` uses **AppleTVCrestronDriverV2** as its model in Configure Pro. The driver GUID, pairing store and device configuration schema carry over from beta.1. An existing room name is a separate setting in Crestron Home.

This beta combines Apple TV remote control, one HDMI source, the touch panel app launcher and individual app commands for Quick Actions. It supports first-time pairing directly in Configure Pro. After a verified tvOS rename, it updates the saved Apple TV Name and the name in its own pairing record while retaining the name assigned to the device in Crestron Home.

## Installation

In Driver Feed Installer, select **Include prerelease** and search for `CrestronHomeDriver.Apple.AppleTVCrestronDriverV2`. Use the Windows uploader in `AppleTVCrestronDriverV2-Installer.zip` or sideload `AppleTVCrestronNativeVideoDriver.pkg` directly. The [user guide](HELP.md) covers both paths. Crestron Home treats the new model as a separate catalogue entry. Existing beta.1 users should follow the [beta.1 migration steps](HELP.md#move-from-beta1-to-beta2) to replace the old instance and reconnect routing and Quick Actions. Existing 1.x users should follow the [V1 migration procedure](HELP.md#migrate-from-v1).

## Beta.2 validation

The development processor on Home OS 4.013.0176 catalogued build `0.0.001.0020` as **AppleTVCrestronDriverV2**. Home did not offer an in-place swap from beta.1. We removed the old instance, added beta.2 and restored its saved Apple TV setting, HDMI route, room source availability, and audio destination. The replacement came online without a PIN, and the pairing files matched the original files byte for byte. The lab had no saved Quick Actions to remap.

## Earlier beta validation

- On the lab installation, Crestron Home registered one HDMI source. Touch panel app selection, TSR-310 navigation and reconnect after the Apple TV software update were exercised during beta development.
- A saved **Launch YouTube** Quick Action opened YouTube from the touch panel and the TSR-310 on build `0.0.001.0018`, with the display already on the Apple TV input.
- Build `0.0.001.0019` came online after a V1.5.1 handoff with only the V1 pairing file available. The V1 file was reused without a pairing prompt. Home confirmed the migrated HDMI route and accepted the Native V2 **Launch YouTube** command.
- After the Native V2 pairing file was restored, build `0.0.001.0019` updated the saved name to match tvOS. Every other saved field matched the original record.
- The beta.1 Windows uploader passed ten offline self-tests and a four-check loopback SFTP test covering fingerprint rejection, exact transfer and repeat uploads. Its extracted payload matched the standalone package byte for byte.

## Beta limits

- Native Now Playing artwork, title and timing are outside this beta. The TSR-310 supports app shortcuts through Quick Actions. The built-in app picker was verified on the touch panel.
- Automatic display power and HDMI input changes depend on the installed Crestron routing and display equipment.
- Migration coverage is one room and one Apple TV. Retargeting existing Quick Actions, rollback to a legacy installation and app install/removal refresh in Configure Pro remain open hardware checks.
- The Windows uploader ZIP and standalone `.pkg` are also available for direct installation.
