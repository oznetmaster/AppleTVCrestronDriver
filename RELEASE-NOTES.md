# AppleTVCrestronDriver 1.5.2

Apple TV Companion (V1) now recovers automatically after the Apple TV loses mains power, including when the driver starts or reloads while the Apple TV is unavailable.

## Fixed

- Detect a Companion Link connection that stays open but stops answering after a power cut. Report the Video Server offline after two unanswered checks.
- Continue retrying the saved pairing during startup, reload, and connection loss. The delay between attempts grows to a maximum of 30 seconds.
- Try the cached endpoint first. If it fails, rediscover the saved Apple TV identity and keep the verified IP address and port for the next connection. Existing pairing credentials are preserved.

## In-place update

1. Download [AppleTVCrestronCloudDriver.pkg](https://github.com/oznetmaster/AppleTVCrestronDriver/releases/download/v1.5.2/AppleTVCrestronCloudDriver.pkg) and import it into the Crestron Home processor. For manual upload, use SFTP to `/user/ThirdPartyDrivers/Import`.
2. Open the existing **Apple TV Companion** device in Configure Pro or Crestron Home Setup, select **Check For Updates**, and apply **1.5.2**. Keep the existing device, pairing, and routing.
3. Fully reboot the Crestron Home processor to load the V1 update. After startup, verify the driver version and control of the Apple TV.

The companion Extension ships at **1.5.2** in the paired distribution. The recovery changes are in the V1 Video Server. Updating the Extension itself uses its normal in-place V2 update procedure.

## Validation

Both three-minute simulated outage cases passed with byte-identical synthetic pairing files. The tests covered an established session dropping and a driver reload while the Apple TV was still unavailable. The workstation suites passed 157 .NET Framework tests and 15 SDK lifecycle tests.

The `1.5.001.0993` lab build used the same recovery source. On an MC4-R Rev 2 with Crestron Home OS `4.013.0176` Early Access, the same Right command moved the Apple TV highlight before and after a three-minute mains cut. The processor reported offline 23 seconds after the first failed Companion probe and online 32 seconds after Companion TCP returned. The driver recovered with its saved pairing. The touch panel continued to show online during the outage. These timings describe that test run.
