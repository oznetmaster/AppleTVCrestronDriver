# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

This changelog covers the `CrestronHomeDriver.Apple.AppleTVExtension` package. See the paired
[AppleTVCrestronDriver changelog](../CHANGELOG.md) for the Video Server driver's release history.
Both packages are released together from this repository under the same version tag.

This changelog records shipped features, fixes, compatibility and runtime dependency changes. See [shared development and validation history](../DEVELOPMENT-HISTORY.md) for tests, CI, build tooling and work not yet released.

## [1.5.2](https://github.com/oznetmaster/AppleTVCrestronDriver/releases/tag/v1.5.2) - 2026-12-10

- Release alongside Video Server 1.5.2, which restores automatic recovery after Apple TV power loss.

## [1.5.1](https://github.com/oznetmaster/AppleTVCrestronDriver/releases/tag/v1.5.1) - 2026-11-10

- Release alongside Video Server 1.5.1, using AppleTVControlLibrary 2.2.8. Retain the existing bridge, pairing storage, app-launch commands and two-step Quick Actions.

## [1.5.0](https://github.com/oznetmaster/AppleTVCrestronDriver/releases/tag/v1.5.0) - 2026-11-07

- Expose a separate parameterless Launch command for each installed app, with stable bundle-based IDs and refreshed labels/availability.
- Wake Apple TV when needed and wait for confirmed awake state before launching. Already-on launches avoid an extra Home command and startup wait.
- Serialize launch requests, publish selection only after a launch is queued, and reject pending requests after a disconnect, reconfiguration, unavailable app or failed wake.
- Document two-step Route AppleTV → Launch app Quick Actions in Setup and Configure Pro. Preserve native source visibility and existing pairing.

## [1.4.5](https://github.com/oznetmaster/AppleTVCrestronDriver/releases/tag/v1.4.5) - 2026-11-07

- Reject callbacks from superseded bridge clients and prevent an in-flight connection from reactivating a cleared or disposed driver.
- Wait for the Video Server's confirmed connection state before reporting ready. Refresh connection, power, volume support and keyboard focus when the bridge reconnects.
- Clear keyboard text and volume controls while unavailable. Cancel stale status-reply warnings when configuration changes.
- Restrict routine informational diagnostics to Debug builds and omit keyboard payloads from bridge diagnostics.
- Share the Video Server's safer credential storage reader while retaining the existing pairing and bridge identities.

## [1.4.4] - 2026-09-22

- Update stable Crestron SDK and Microsoft compatibility dependencies; the video driver uses AppleTvControlLibrary 2.2.6.
- Preserve stored pairing field names explicitly and retain existing installation/configuration compatibility.
- Preserve custom-attribute metadata when patching merged runtime dependencies.

## 1.4.3 — 2026-09-14

The `1.4.2` publication attempt stopped before producing driver binaries or publishing NuGet because an existing Git exclusion omitted the required versioning script. Version `1.4.3` includes that script and the fixes above; the earlier tag is preserved.

### Fixed

- Initialize the app list as an empty collection rather than leaving it uninitialized when no apps have been reported.

- Clearing configuration now resets the device label, app list and selection, keyboard focus/text, volume capability, mute and power state before reporting the controller unavailable.

## [1.4.1] - 2026-08-18

### Fixed

- The app-selector no longer re-selects (or appears to "stick" on) a previously launched app
  after a periodic app-list refresh, a bridge reconnect, or a driver reload: the selection logic
  was unconditionally defaulting to the first app in the list whenever the current selection
  (including an intentionally empty/no-selection state) wasn't found, effectively undoing what
  Home just cleared and making an old selection look "persisted" across reboots.

- Fixed the app-selector label incorrectly showing a blank "-" instead of the "Launch
  Application" placeholder text on driver startup, caused by a related change that stopped the
  Selected App properties from being initialized.

## [1.4.0] - 2026-08-17

### Changed

- Versioning bumped alongside the companion `CrestronHomeDriver.Apple.AppleTV` Video Server driver
  package's internal restructuring to facilitate unit testing. No functional or behavioral change for
  this extension driver.

## [1.3.3] - 2026-08-16

### Changed

- Bridge protocol constants renamed to `SCREAMING_CASE` (e.g. `CommandMedia` -> `COMMAND_MEDIA`) to
  match updated `.editorconfig` naming rules; call sites updated accordingly. No functional change.

## [1.3.2] - 2026-08-16

### Changed

- Bridge-event parsing for boolean-only events (power, mute, volume-supported,
  keyboard-focus) now uses span-based comparisons instead of allocating a substring per event.
  This is a minor efficiency improvement only; no functional change.

## [1.3.1] - 2026-08-13

### Changed

- No longer depends on `AppleTVControlLibrary`. The shared `AppleTvStoredDevice` model this
  driver links now only exposes the fields/lookup it actually needs (device name, address,
  port, unique id); the Companion Link credential conversion used solely by the paired video
  server driver was moved into that driver's own project. This reduces the extension driver's
  merged package size and removes an unnecessary dependency. No functional change.

## [1.3.0] - 2026-08-13

### Added

- On-screen keyboard text entry, mirroring the Apple TV Remote app: automatically shown when the
  Apple TV requests text input and forwards each keystroke live; hidden automatically when the
  Apple TV dismisses the text field.

- Separate Previous/Next track (skip) buttons (`icPrevious`/`icNext`), distinct from Rewind/Fast
  Forward, mapped to the underlying previous/next track commands.

### Changed

- Renamed the media buttongroup's skip buttons to reflect their actual behavior (`Rewind`/`Fast
  Forward` for continuous scanning), separate from the new discrete Previous/Next track buttons.

- The Home button now also resets the app selector back to its default label.

- Versioning is now synchronized with the companion `CrestronHomeDriver.Apple.AppleTV` Video
  Server driver package; both are released together from this repository under the same version
  tag going forward.

## [1.0.0] - 2026-08-06

### Added

- Initial public release of the Crestron Home Entity V2 Extension driver for Apple TV, providing
  app selection and remote-control UI driven over a loopback bridge to the paired
  AppleTVCrestronDriver Video Server driver.
