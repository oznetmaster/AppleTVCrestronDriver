# Concurrent releases and completed validation

Independent tasks may initiate releases at the same time. All publication workflows in this repository share `public-release` with `cancel-in-progress: false` and `queue: max`. GitHub retains up to 100 queued requests per group; overflow/cancellation is not a successful release. Different repositories publish independently. Do not invoke another workflow requiring the same publication lock while holding it.

On manual release workflows, desktop and processor evidence can be reused independently. Both options default to false:

- `skip_desktop_checks` requires `desktop_skip_reason`, identifying the tested source, completion time, frameworks, pass counts and report location.
- `skip_hardware_checks` requires `hardware_skip_reason`, identifying processor results, source, completion time, cleanup and reservation release. It also supports an explicitly recorded unavailable-hardware exception.
- `validation_commit` selects recent successful CI for a full ancestor SHA. The shared policy verifies the source relationship, approved documentation/release-automation-only differences, exact check identity and completion within 24 hours. Runtime, tests, projects, dependencies and other build/validation inputs require new evidence.

The pinned shared action validates and records each selection. Manual reasons are operator attestations, not automatic verification of private reports. Tag-triggered releases cannot select manual overrides. Reuse does not establish a new test pass. Selecting one override retains the other configured checks.

Existing source test commands remain available and run by default. Explicit desktop reuse avoids the repeated source suites where the release workflow invokes them. Builds, fresh package consumers, package execution/integrity, metadata, API, license and distribution-version checks remain mandatory where already configured. Discovery may still run to create a current inventory for new-package verification. DevTools and NUnit release builders accept `SkipDesktopTests` only with nonempty single-line `DesktopValidationEvidence`; their new-package checks remain outside that branch.

Use an immutable source commit, isolated checkout and run-scoped artifacts. Recheck version/tag/package ownership under the publication lock; never overwrite a different release's assets or infer success merely from a duplicate package response. A partially published version requires provenance inspection before resuming. Publication serialization does not replace processor reservations.

Processor ownership uses the processor-resident shared lease protocol across cooperating hosts. Availability observation is advisory; atomic acquisition is decisive. Uncertain cleanup retains the lease. A busy runner or processor must not be reported as a test pass. Central hardware routing still needs qualified capability-based workers, shared version allocation and independent processor admission before removing its current global serialization. VM availability alone does not establish runner/tool qualification.

Published changelog headings use inline version links to the verified GitHub release. Keep Unreleased as plain text, preserve entry dates and text, and leave versions without a corresponding GitHub release as plain headings.

## AppleTVCrestronDriverV2 stable releases

Native V2 uses its own version and package ID, `CrestronHomeDriver.Apple.AppleTVCrestronDriverV2`. Keep the SDK 29 package's driver GUID and the exact catalogue model `AppleTVCrestronDriverV2` from beta.2 for stable releases and Crestron submission. Its GitHub release uses the `native-v2-vMAJOR.MINOR.PATCH` tag and has its own download link in the repository README.

1. On the stable release commit, set `build/NativeV2ReleaseVersion.props` to the reviewed three-part version. Add `release-notes/native-v2-vVERSION.md` with the title `# AppleTVCrestronDriverV2 VERSION`. Add the matching Native V2 GitHub tag link to the root changelog and point the README download link to the new version.
2. Record Native V2 hardware validation for the release source, using the `NATIVE_V2_RELEASE_REQUIRED_CHECKS` repository variable to select its check. Follow the existing documented evidence rules if reusing checks. Confirm NuGet Trusted Publishing for this package ID and this repository's `release-package.yml` before the first publication.
3. Run **Release Package** on the default branch and select `release_product: native-v2` with `public_version: VERSION`. Cake stages the driver package, NuGet wrapper, installer, loader manifest, help, and licenses. The shared publisher verifies the frozen artifacts before publishing them.
4. For recovery, select `native-v2` again with the original `artifact_run_id`, full `source_commit` and version. The shared publisher verifies that the recovered assets come from that exact configuration and commit.

For a Native V2 beta, publish the reviewed GitHub prerelease with the tag `native-v2-vVERSION`. Run **AppleTVCrestronDriverV2** from the default branch with the beta version and the full commit behind the tag. The job validates the public asset hashes and the enclosed manifest before requesting a publishing token. Follow the [exact-package Trusted Publishing instructions on the default branch](https://github.com/oznetmaster/AppleTVCrestronDriver/blob/main/.github/RELEASING.md#appletvcrestrondriverv2-prerelease-feed).
