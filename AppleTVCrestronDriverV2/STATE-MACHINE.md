# Apple TV connection and feedback

Each configuration owns one asynchronous Companion worker. The worker advances ConnectionPlan in ConnectionPlan.cs. RunConnectionAsync in AppleTvExtensionDriver.cs performs the work. A disconnect completes the current LinkAttempt signal. The worker retires the old transport before it opens another one.

| Phase | Success | Other outcomes |
| --- | --- | --- |
| Open | Attach the current transport and request Status | Release on failure or cancellation |
| Status | Request Applications | Release on disconnect or failure |
| Applications | Observe and reset retry delay | Release on disconnect or failure |
| Observe | Wait for a disconnect signal | Release on closure or cancellation |
| Release | Try the next candidate or enter Backoff | Stop on cancellation. After a previously established link, start immediately at candidate zero |
| Backoff | Open after a cancellable delay | Release and stop on cancellation |
| Stopped | Terminal | Ignore stale events |

After an established session drops, the first attempt tries the saved endpoints immediately. During the first two minutes, subsequent failed rounds wait 2, 4 and then 5 seconds. Each of those retries checks current service advertisements for two seconds before trying saved endpoints. Each endpoint is tried once per round. Cold starts and longer outages use the usual saved-first order and add five seconds to the delay per failed round, up to 30 seconds. Native operation has one candidate. The shared bridge implementation can try several ports. Disposing or replacing a configuration detaches its client before cancelling. Transport operations run outside the state lock.

## Health and metadata

AppleTvNativeLink checks Companion health at the existing interval. A busy command channel leaves the current health unchanged. A reply clears suspicion. Two missed probes or a closed session signal a disconnect.

NowPlayingLink runs a separate MediaPlan through Discovery, Verification, Channel, Subscription and Streaming. A failed subscription retries after 5, 10, 20, 40, 80 and then 90 seconds. Streaming resets the delay. A standby or replacement invalidates the owner so late frames cannot replace new feedback. Metadata may reconnect independently of button control.

AppleTests/StateTests.cs checks candidate selection, backoff, cancellation during refresh, duplicate disconnects, probe outcomes and metadata recovery. Run the Release build of AppleTests/MediaTests.csproj and execute MediaTests.exe.

## App inventory

Apple TV checks the installed list on connection and during its existing five-minute Companion refresh. An app still waiting to download may appear on the TV before it appears in the list. The Home selection and the app reporting playback can differ. The driver compares successful catalogues by ID and name. The first catalogue is silent. Later changes publish a replacement and signal `appListChanged`. See the [event table](HELP.md#home-programming-events).
