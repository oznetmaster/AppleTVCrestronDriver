# Apple TV V2 0.4.0-beta.1

Requires Crestron Home 4.013.0179 Early Access or later with Crestron Drivers SDK 30 support.

- Adds **App List Changed** and change events for selected app ID, selected app name, playback app and playback state, plus playback title.
- Keeps Home events available independently of the optional grid. The forthcoming Touchpanel Direct 1.1 release can use the published list without a Home sequence.
- Apple TV checks the installed list on connection and during its existing five-minute Companion refresh. An app still waiting to download may appear on the TV before it appears in the list. The Home selection and the app reporting playback can differ.

## Updating

Back up Home and record the source ID before updating. Verify normal control and the selected app in Configure Pro. Live grid updates require the forthcoming Touchpanel Direct 1.1 release. When available, enable the grid on the player and match its Home media source ID to the panel profile. Leave the option off for event-only programming.

See [installation and configuration](HELP.md) and the [event reference](HELP.md#home-programming-events).
