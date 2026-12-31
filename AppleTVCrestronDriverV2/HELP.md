# AppleTVCrestronDriverV2 user guide

**Requires Crestron Home OS 4.013.0179 Early Access or later.** Check the processor firmware before installing. The earlier .0038 build was tested on this firmware. The release package received offline validation.

## Install and pair

1. Import the driver to your Crestron Home processor. Use the [Windows installer](#windows-installer) or upload `AppleTVCrestronNativeVideoDriver.pkg` by SFTP to `/user/ThirdPartyDrivers/Import`. [Crestron sideloading guide](https://docs.crestron.com/en-us/8525/Content/CP4R/Appendix/Third-Party-Drivers/Load-Crestron-Drivers.htm)
2. In Configure Pro, open **Devices**, add **AppleTVCrestronDriverV2** to the room and open its configuration. Keep the Apple TV awake and on the same local network as the processor.
3. Enter the Apple TV's advertised name as **Apple TV Name**. You can find the name under **Settings → AirPlay and Apple Home → Name** or **Settings → General → About → Name**, depending on the tvOS version. The display name in Crestron Home is set separately.
4. If a matching pairing is available, the driver can connect using it. For first-time pairing, when the code field appears, submit it blank. Enter the four-digit code displayed by the Apple TV, then submit again. If the code disappears, clear the field and submit it blank to request a fresh code.
5. After pairing, check that the driver comes online. It keeps the completed pairing on the processor for later connections.

### Use the Driver Feed Installer

Use **Crestron Home Driver Feed Installer** 1.1.0 or later. Select **Include prerelease**, search for `CrestronHomeDriver.Apple.AppleTVCrestronDriverV2`, then inspect and upload the selected beta. Point the installer at a feed containing the package or a local folder containing the downloaded `.nupkg`. Finish the setup in Configure Pro using the steps above.

## Windows installer

1. Extract the Windows installer ZIP for your release. Compare the executable's SHA-256 with the included `SHA256SUMS.txt`, then open the executable. The unsigned executable contains the driver for that release.
2. Enter the Crestron Home processor address and its local login. Select **Upload driver** and compare the displayed SSH fingerprint with the trusted fingerprint for that processor before you confirm.
3. After the checksum-verified upload, return to Configure Pro to add **AppleTVCrestronDriverV2** or update an existing Native V2 instance. An existing V1 installation needs the [migration steps](#migrate-from-v1).

The installer stages the driver package for import. Adding, updating or configuring the driver takes place in Configure Pro. The installer uses credentials for the connection and clears them from the form afterward.

## Move from beta.1 to beta.2

Crestron Home treats the new model name as a separate catalogue entry. Back up your Home configuration and record the old source's HDMI routing and Quick Actions. Import beta.2, remove the **Apple TV Native V2 Lab** instance, then add **AppleTVCrestronDriverV2** in the same room and enter the Apple TV's advertised name. The new model uses the same on-processor pairing store. Reconnect the HDMI route and point any saved Quick Actions at the new device.

## Set up the HDMI route

In **Routing**, assign the Apple TV source to the HDMI input where the cable is connected on the display or switcher. Make that source available to the room under **Allowed Sources**. Select it from the touch panel or TSR-310 and verify picture and sound. For a passive display, use an uncontrolled display in Home to represent the HDMI connection. Select its physical input manually when needed. [Crestron routing guide](https://docs.crestron.com/en-us/9599/Content/Topics/Configuration/Routing.htm)

## Use the controls and apps

- On the touch panel, select the Apple TV source, then choose **Launch Application** and pick an app.
- On the TSR-310, **Back** and a quick tap of **Menu** step back one screen. **Home**, where available, goes to the Apple TV Home Screen.
- Assign your preferred apps to Quick Actions so they can be recalled from a touch panel or TSR-310.

If you rename the Apple TV in tvOS, Native V2 updates the saved **Apple TV Name** and the name in its own pairing record after it rediscovers the paired device. The device name displayed by Crestron Home is the name you assigned in Home.

## Create a Quick Action

1. In Configure Pro, open **Actions**, add a Quick Action for the room and name it, for example **Watch YouTube**.
2. Set **Mode** to **Sequence**. In the Sequence Builder, add an **Action** step. Select the room and choose **Media Operations → Route → Apple TV** if the action should select the room's Apple TV source. Save the step with the green check.
3. Add an **Action** step for **Devices → AppleTVCrestronDriverV2** or the name you gave it in Home. Select **Launch YouTube** and save the step with the green check.
4. Set **Visible in Rooms** and use the Sequence Builder's **Play** button to test it. If the Quick Action button has no effect, reopen the sequence and confirm the launch step was saved. The Apple TV entry in the main Actions tree opens its event triggers. The launch operations are inside the Sequence Builder's Action step. [Crestron Quick Actions guide](https://docs.crestron.com/en-us/9599/Content/Quick%20Actions.htm)

Each installed app has its own command. The driver refreshes the list when it connects and every five minutes while connected. After adding an app, allow a refresh and reopen the step picker. A removed app's command can stay listed as **(not installed)** for the current driver session. Reinstalling the same app restores its command ID. Check that any saved Quick Action still has its launch step.

## Migrate from V1

Add Native V2 as a new Home device when migrating from V1. The pairing handoff from V1.5.1 and the HDMI route were verified in a single-room lab. Existing programming and rollback should be checked against each installation's backup.

1. Back up the Home configuration and retain the released legacy packages. Record the Apple TV name used in V1, the HDMI route, allowed and default sources, media scenes, Quick Actions and any remote button assignments that target either legacy device.
2. Stop the old **Apple TV Companion** Video Server before configuring Native V2. If Configure Pro can disable that instance, keep it available for rollback. If it requires removal, use the Home backup from step 1 and complete any required processor reboot before starting Native V2. Run one controller at a time with that pairing.
3. Add Native V2 as a separate device. Give it the matching Apple TV name and check whether it connects using the existing V1 pairing. Native V2 reads the V1 pairing without modifying the file. If the pairing is missing or rejected, pause the handoff before beginning a new pairing.
4. Move HDMI routing and programming to the Native V2 device. Quick Actions that used the old Video Server and companion extension need their route and launch steps updated to point to the new device.
5. Verify routing, picture, sound, navigation, playback and an app Quick Action. Keep the old devices available until the installation is accepted.

To roll back, disable Native V2, re-enable the old Video Server and restore the old routing and programming from your records or Home backup. Verify the original Quick Actions again.

## Troubleshoot

| Symptom | Check |
| --- | --- |
| The driver is missing from the device list | Verify the processor runs 4.013.0179 Early Access or later, confirm the `.pkg` import completed and search for **AppleTVCrestronDriverV2**. |
| No pairing code appears | Wake the Apple TV, verify its advertised name, and submit the configuration form with its code field blank to request a fresh code. |
| The Apple TV is offline | Check power and local network connectivity. Allow time for the driver to rediscover the paired device after a restart, update or rename. |
| The source opens with no picture or sound | Check the physical HDMI path and the room's allowed source and input assignment. On a passive screen, verify the selected input manually. |
| A launch command is missing | Wait for the connected driver's next app-list refresh, then reopen the Quick Action's step picker. Check that the app is still installed on Apple TV. |
| A Quick Action button does nothing | Confirm the sequence contains a saved `Launch <app name>` step. If the room is off or on another source, check its separate route step. |

## Touchpanel Direct app grid

Leave **Enable Touchpanel Direct app grid** off for ordinary Home controls. A new installation or upgrade leaves the grid off even when playback protection already uses the source ID.

To show installed apps on a compatible Touchpanel Direct project, enable the option on each participating player and supply its **Home media source ID**. Use the source ID from Home, not the device ID. Assign each player a distinct ID, including players in the same room. The grid works independently of playback protection. Match that player and source in the panel profile.

Read `appGridStatus` to check the connection. **Disabled** opens no listener. **Waiting for player** needs a ready player with a catalogue. **Listening** means the processor-local service is waiting for Touchpanel Direct. **Connected** means a subscriber has connected. For **Port unavailable**, check for another source using the same local port (20000 plus the last four decimal digits of the source ID), resolve the overlap and reapply the setting. Never expose this port on the LAN. Turning the option off closes the subscription and keeps the normal Home commands available.

## Home programming events

The events work even when the optional Touchpanel Direct grid is off. In Configure Pro, choose a player event as the trigger for a sequence. For example, use **App List Changed** to notify an installer when the available apps change. No sequence is required to refresh a grid.

| Event ID | What changed |
| --- | --- |
| `appListChanged` | Installed app added, removed, renamed or replaced |
| `selectedAppChanged` | Selected app ID |
| `selectedAppNameChanged` | Selected app display name |
| `nowPlayingAppChanged` | App reporting playback |
| `nowPlayingStateChanged` | Playback state |
| `nowPlayingTitleChanged` | Reported playback title |

The first successful app list establishes a baseline. Receiving the same list in a different order does not trigger **App List Changed**. The event has no list payload. Read `appList` for the current entries. The forthcoming Touchpanel Direct 1.1 release receives the replacement list through the local subscription.

Apple TV checks the installed list on connection and during its existing five-minute Companion refresh. An app still waiting to download may appear on the TV before it appears in the list. The Home selection and the app reporting playback can differ.
