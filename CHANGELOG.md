# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

This changelog covers the `CrestronHomeDriver.Apple.AppleTV` package. See the paired
[AppleTVCrestronExtensionDriver changelog](AppleTVCrestronExtensionDriver/CHANGELOG.md) for the
Extension driver's release history. Both packages are released together from this repository
under the same version tag.

This changelog records shipped features, fixes, compatibility and runtime dependency changes. See [development and validation history](DEVELOPMENT-HISTORY.md) for tests, CI, build tooling and work not yet released.

## [1.5.2](https://github.com/oznetmaster/AppleTVCrestronDriver/releases/tag/v1.5.2) - 2026-12-10

### Fixed

- Detect a Companion Link session that stays open but stops responding after the Apple TV loses mains power.
- Keep trying to reconnect after a disconnect or a reload during an outage. The delay between attempts is capped at 30 seconds.
- Preserve the saved pairing while rediscovering and retaining the verified Companion endpoint.

## [1.5.1](https://github.com/oznetmaster/AppleTVCrestronDriver/releases/tag/v1.5.1) - 2026-11-10

- Use AppleTVControlLibrary and Discovery 2.2.8.
- Keep queued Video Server commands tied to the session that accepted them. Drop retired commands and drain held-key release and session shutdown before replacement.
- Preserve the existing V1/V2 bridge, pairing files, source routing and Quick Action configuration.

## [1.5.0](https://github.com/oznetmaster/AppleTVCrestronDriver/releases/tag/v1.5.0) - 2026-11-07

- Release alongside extension 1.5.0, which adds named app-launch commands and wake-aware two-step Quick Actions. The Video Server runtime, pairing, bridge identity, native routing and tile visibility are unchanged.
- Document setup in Crestron Home Setup and Configure Pro while retaining both existing driver devices.

## [1.4.5](https://github.com/oznetmaster/AppleTVCrestronDriver/releases/tag/v1.4.5) - 2026-11-07

- Use AppleTVControlLibrary and its Discovery package 2.2.7. Validate the accessory's SRP proof and every expected pairing response before accepting a new pairing or resuming a session.
- Save successfully rediscovered IP addresses and ports in the driver's settings so subsequent connections reuse the recovered endpoint. Preserve the saved pairing file during endpoint recovery.
- Commit complete credential records through a temporary file and preserve unknown data-contract fields when replacing an existing record.
- Cancel pending session initialization during disposal, suppress superseded session feedback, and keep one bridge event subscription across reconnects. Discard pairing results when the configured Apple TV changes during the handshake.
- Serialize concurrent bridge command and event writes, and report a closed bridge as disconnected.

## [1.4.4](https://github.com/oznetmaster/AppleTVCrestronDriver/releases/tag/v1.4.4) - 2026-09-22

- Update stable Crestron SDK and Microsoft compatibility dependencies; the video driver uses AppleTvControlLibrary 2.2.6.
- Preserve stored pairing field names explicitly and retain existing installation/configuration compatibility.
- Preserve custom-attribute metadata when patching merged runtime dependencies.

## [1.4.3](https://github.com/oznetmaster/AppleTVCrestronDriver/releases/tag/v1.4.3) — 2026-09-14

The `1.4.2` publication attempt stopped before producing driver binaries or publishing NuGet because an existing Git exclusion omitted the required versioning script. Version `1.4.3` includes that script and the fixes above; the earlier tag is preserved.

[Driver release notes](RELEASE-NOTES.md). Test-only changes do not require a driver release.

- Prevent superseded discovery and connection attempts from saving device identity or reporting an obsolete paired state.

- Initialize the extension app list as an empty collection and clear old apps, selection, keyboard state, volume capability, and power state when configuration is removed.

## [1.4.1](https://github.com/oznetmaster/AppleTVCrestronDriver/releases/tag/v1.4.1) - 2026-08-18

### Fixed

- Extension driver's app-selector no longer re-selects (or appears to "stick" on) a previously
  launched app after a periodic app-list refresh, a bridge reconnect, or a driver reload: the
  refresh logic was unconditionally defaulting to the first app in the list whenever the current
  selection (including an intentionally empty/no-selection state) wasn't found, effectively
  undoing what Home just cleared and making an old selection look "persisted" across reboots.

- Fixed the app-selector label incorrectly showing a blank "-" instead of the "Launch
  Application" placeholder text on driver startup, caused by a related change that stopped the
  Selected App properties from being initialized.

## [1.4.0](https://github.com/oznetmaster/AppleTVCrestronDriver/releases/tag/v1.4.0) - 2026-08-17

### Changed

- Internal restructuring to facilitate unit testing: driver orchestration logic (pairing, stored-device
  persistence, connection/reconnect handling, and related state) was extracted behind small internal
  interfaces/seams so it can be exercised directly by an expanded automated test suite. No functional or
  behavioral change for the shipped driver.

## [1.3.3](https://github.com/oznetmaster/AppleTVCrestronDriver/releases/tag/v1.3.3) - 2026-08-16

### Fixed

- Bumped the `AppleTVControlLibrary`/`AppleTVControlLibrary.Discovery` package references to `2.2.5`,
  which declares `BouncyCastle.Cryptography` as an explicit dependency. The previous `2.2.4` packages'
  `.nuspec` omitted that dependency (even though `AppleTv.Hap.dll`, bundled inside them, requires it at
  runtime for `SrpAuthHandler`), so `BouncyCastle.Cryptography.dll` was never restored/merged into the
  driver's shipped assembly, causing a `System.TypeLoadException` on the Crestron processor whenever
  pairing/reconnect logic touched `SrpAuthHandler`.

### Changed

- Extension-driver bridge protocol constants renamed to `SCREAMING_CASE` (e.g. `CommandMedia` ->
  `COMMAND_MEDIA`) to match updated `.editorconfig` naming rules; call sites updated accordingly. No
  functional change.

- `AppleTvBridgeProtocol.DecodeApps` now parses the encoded app-list token directly over
  `ReadOnlySpan<char>` slices instead of allocating an intermediate `string[]` via `Split` plus a
  substring per record. No functional change.

## [1.3.2](https://github.com/oznetmaster/AppleTVCrestronDriver/releases/tag/v1.3.2) - 2026-08-16

### Changed

- Extension driver bridge-event parsing now uses span-based comparisons (`AsSpan(...)` +
  `MemoryExtensions.Equals(...)`) instead of `Substring(...)` + `string.Equals(...)` for
  boolean-only events (power, mute, volume-supported, keyboard-focus), avoiding a per-event
  string allocation. No functional or behavioral change.

## [1.3.1](https://github.com/oznetmaster/AppleTVCrestronDriver/releases/tag/v1.3.1) - 2026-08-13

### Changed

- Removed the extension driver's build-time dependency on `AppleTVControlLibrary`. The
  Companion Link credential conversion (`ToCredentials()`) that only the video server driver
  needs was moved out of the shared `AppleTvStoredDevice` model into a video-server-only
  extension method, so the extension driver package no longer references or merges
  `AppleTvControlLibrary.dll`. No behavior change for either driver.

## [1.3.0](https://github.com/oznetmaster/AppleTVCrestronDriver/releases/tag/v1.3.0) - 2026-08-13

### Added

- Added `SupportsForwardScan`/`SupportsReverseScan` (rewind/fast-forward) and
  `SupportsForwardSkip`/`SupportsReverseSkip` (previous/next track) support to the driver
  manifest, matching the corresponding rewind/fast-forward and skip commands the driver already
  implements.

### Changed

- Synchronized versioning with the new companion `CrestronHomeDriver.Apple.AppleTVExtension`
  extension driver package, which is now released together with this driver from this repository
  under the same version tag. See the [Extension driver's changelog](AppleTVCrestronExtensionDriver/CHANGELOG.md)
  for its own release notes.

## [1.1.2](https://github.com/oznetmaster/AppleTVCrestronDriver/releases/tag/v1.1.2) - 2026-08-11

### Fixed

- Changing `AppleTvName` could leave a stale, now-superseded driver instance's discovery/connect pass running concurrently with the new instance's own pass, occasionally producing redundant or overlapping status updates for what was a single user edit. The prior configure pass is now cancelled when the driver reinitializes for a name change.

### Known Issues

- Crestron Home's Configure Pro app can display stale/incorrect user attribute descriptions (e.g. Apple TV Name, Pair Now) after reopening the device configuration page, even though the driver has already sent the correct, current description. Using the Crestron Home Setup app instead shows the descriptions correctly and updates them immediately when values change. This appears to be a Configure Pro caching/refresh issue rather than a driver defect.

## [1.1.1](https://github.com/oznetmaster/AppleTVCrestronDriver/releases/tag/v1.1.1) - 2026-08-10

### Fixed

- Power On no longer does nothing: Wake is now sent as a single button-up HID event instead of a down+up pair, which the Apple TV silently ignored.

- Power state changes made externally (e.g. from the Apple TV Remote or another controller) are now reflected in Crestron Home instead of being received and discarded.

- Pair Now could fail with "Frame transport failed; the session has been faulted" and silently ignore a subsequently entered PIN: a stale, concurrently-running saved-endpoint recovery pass could tear down the TCP session an in-flight pairing handshake was still using, faulting it mid-verification.

- A pairing completed via Pair Now while saved-endpoint recovery was already in progress for the same Apple TV could have its freshly saved credentials immediately overwritten by that recovery pass reconnecting with the older, stale credentials, leaving the device unable to reconnect until Pair Now was run again.

- Every driver initialization ran the saved-endpoint connect/discovery pass twice concurrently: once from the configured Apple TV name being replayed through `SetUserAttribute`, and once from an explicit, now-redundant call at the end of `Initialize()`.

### Changed

- Diagnostic logging now routes through the RAD base class's `Log()` method, gated on `EnableLogging`, so it is visible via Crestron Home's logging toggle in the field; direct `ErrorLog` output is now emitted only in Debug builds.

## [1.1.0](https://github.com/oznetmaster/AppleTVCrestronDriver/releases/tag/v1.1.0) - 2026-08-09

### Changed

- Removed unimplemented Exit/Info command support (`SupportsExit`/`SupportsInfo` set to `false` in the driver manifest); these were never wired up to a Companion Link command.

## [1.0.0] - 2026-08-06

### Added

- Initial public release of the Crestron Home Video Server driver for Apple TV over Companion Link.

- Pairing flow driven from the Crestron Home configuration UI (Apple TV Name, Pair Now, Pairing PIN).

- Persisted pairing credentials across driver/processor reinitialization.

- Automatic reconnection with online/offline status reporting.

- Remote control support: arrow keys, Select, Menu, Home, Back, discrete power, and Play/Pause.
