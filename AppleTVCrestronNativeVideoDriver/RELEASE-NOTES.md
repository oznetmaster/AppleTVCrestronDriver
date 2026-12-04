# Apple TV Native V2 0.1.0-beta.1

**Requires Crestron Home OS 4.013.0176 Early Access or later.** Build 4.013.0176 is the tested baseline. Older firmware is unsupported. The Crestron package reports driver build `0.0.001.0019` and appears as **Apple TV Native V2 Lab** in Configure Pro.

This beta combines Apple TV remote control, one HDMI source, the touch panel app launcher and individual app commands for Quick Actions. It supports first-time pairing directly in Configure Pro. After a verified tvOS rename, it updates the saved Apple TV Name and the name in its own pairing record while retaining the name assigned to the device in Crestron Home.

## Installation

Use the Windows uploader in `Apple-TV-Native-V2-Beta-Installer.zip` or sideload `AppleTVCrestronNativeVideoDriver.pkg` directly. The [user guide](HELP.md) covers both paths. Existing 1.x users should follow the [migration procedure](HELP.md#migrate-from-v1) to reuse an eligible pairing and move their routing and programming to the new device.

## What was verified

- On the lab installation, Crestron Home registered one HDMI source. Touch panel app selection, TSR-310 navigation and reconnect after the Apple TV software update were exercised during beta development.
- A saved **Launch YouTube** Quick Action opened YouTube from the touch panel and the TSR-310 on build `0.0.001.0018`, with the display already on the Apple TV input.
- Build `0.0.001.0019` came online after a V1.5.1 handoff with only the V1 pairing file available. The V1 file was reused without a pairing prompt. Home confirmed the migrated HDMI route and accepted the Native V2 **Launch YouTube** command.
- After the Native V2 pairing file was restored, build `0.0.001.0019` updated the saved name to match tvOS. Every other saved field matched the original record.
- The Windows uploader passed ten offline self-tests and a four-check loopback SFTP test covering fingerprint rejection, exact transfer and repeat uploads. Its extracted payload matched the standalone package byte for byte. Upload from this executable to an actual processor remains a beta verification step.

## Beta limits

- Native Now Playing artwork, title and timing are outside this beta. The TSR-310 supports app shortcuts through Quick Actions. The built-in app picker was verified on the touch panel.
- Automatic display power and HDMI input changes depend on the installed Crestron routing and display equipment.
- Migration coverage is one room and one Apple TV. Retargeting existing Quick Actions, rollback to a legacy installation and app install/removal refresh in Configure Pro remain open hardware checks.
- The current Driver Feed Installer searches stable NuGet packages. The Windows uploader ZIP and standalone `.pkg` provide the install paths for this beta.
