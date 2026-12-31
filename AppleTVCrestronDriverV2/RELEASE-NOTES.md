# Apple TV V2 0.4.0-beta.1

Contains Crestron driver build `0.0.001.0052`. Requires Crestron Home 4.013.0179 Early Access or later with Crestron Drivers SDK 30 support.

- Adds **App List Changed** and change events for selected app ID, selected app name, playback app and playback state, plus playback title.
- Keeps Home events available independently of the optional grid. The forthcoming Touchpanel Direct 1.1 release can use the published list without a Home sequence.
- Apple TV checks the installed list on connection and during its existing five-minute Companion refresh. An app still waiting to download may appear on the TV before it appears in the list. The Home selection and the app reporting playback can differ.

## Updating

Back up Home and record the source ID before updating. Verify normal control and the selected app in Configure Pro. Live grid updates require the forthcoming Touchpanel Direct 1.1 release. When available, enable the grid on the player and match its Home media source ID to the panel profile. Leave the option off for event-only programming.

See [installation and configuration](https://github.com/oznetmaster/AppleTVCrestronDriver/blob/native-v2-v0.4.0-beta.1/AppleTVCrestronDriverV2/HELP.md) and the [event reference](https://github.com/oznetmaster/AppleTVCrestronDriver/blob/native-v2-v0.4.0-beta.1/AppleTVCrestronDriverV2/HELP.md#home-programming-events).

## Release validation

Earlier lab build 0.0.001.0051 supplied the tested runtime source. The public build was compiled and checked offline without a new processor installation. Passed 137 Apple V2 media tests and 92 MRP tests on each of .NET Framework 4.7.2 and .NET 10, shared app-grid cases on both frameworks, and the public packaging guard. Dependency notices match the frozen merge-input inventory.
The SDK 2.22.40 post-process task emits a generated CS0162 warning; the build succeeds and the same warning reproduces in a minimal SDK-only project.
