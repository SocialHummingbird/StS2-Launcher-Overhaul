# Android testing status

Updated December 28, 2026. This page separates local validation from physical-device and live-service results.

## Current release v0.2.455

[Release notes](release-notes/v0.2.455.md), [ARM64 APK](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/releases/download/v0.2.455/StS2Launcher-v0.2.455-arm64-v8a.apk), [checksum](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/releases/download/v0.2.455/StS2Launcher-v0.2.455-arm64-v8a.apk.sha256).

| Check | Observed result |
| --- | --- |
| Android | Lint found no issues and 78 JVM tests passed. Both [GitHub checks on main](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/actions/runs/52293569557) passed. |
| Desktop layout | The [layout checks](development.md#check-layout-and-scrolling) passed across 12 display profiles and captured 356 images. Phone and desktop interaction tests passed, including simulated folding, scrolling, focus and keyboard insets. |
| Android sign-in simulation | Eight Robolectric checks on API 35 passed. At 200% text size on a 360×860 window, tapping Next previously shifted the fields and sign-in button up by 28 pixels. They stayed in place with the new layout. |
| Launcher | All 296 managed tests, 66 isolated launcher checks and the Mono Workshop check passed. The 17 save and startup scenarios also passed with the signed APK's assemblies and a simulated remote. |
| Release package | The [signed ARM64 build](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/actions/runs/52293586122) passed contents, Android 7 signature and upgrade compatibility checks against v0.2.454. The v0.2.454 updater accepted the public metadata and APK for build `455001` and rejected a same-version update. |

No physical device or live Steam session was used for this release. The on-screen keyboard, autofill, system gestures and folding still need a hardware check.

## Previous release v0.2.454

[Release notes](release-notes/v0.2.454.md), [ARM64 APK](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/releases/download/v0.2.454/StS2Launcher-v0.2.454-arm64-v8a.apk), [checksum](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/releases/download/v0.2.454/StS2Launcher-v0.2.454-arm64-v8a.apk.sha256).

| Check | Observed result |
| --- | --- |
| Android | Production lint found no issues and 78 JVM tests passed. Both [GitHub checks on main](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/actions/runs/50766686728) passed. |
| Launcher | 296 managed tests, 67 isolated build checks and the desktop interaction preview passed. The 17 save and startup scenarios also passed with the signed APK's assemblies and a simulated remote. |
| Isolated Fold8 | Mod Launch Manager loaded first, followed by Stats the Spire, The Fool, BaseLib, SpeedX and ModConfig. All six initialized on public-beta build 27301894. ModConfig registered 41 SpeedX entries. Auto-targeting, end turn and looting worked in a single-player fight. Some Stats the Spire hooks still warned. |
| Release package | The [signed build](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/actions/runs/50766714078) passed contents, Android 7 signature and upgrade compatibility checks. The Mono library matched the isolated Fold8 build byte for byte. The v0.2.453 updater accepted the public metadata and APK for build `454001` and rejected a same-version update. |

The Fold8 test used disposable saves with Cloud uploads disabled. The signed release was verified without installing it on the phone. The [S25 Ultra report](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/issues/53) confirmed two-way sync on v0.2.453. A retest of the mod fixes on that device is still pending.

## Previous release v0.2.453

[Release notes](release-notes/v0.2.453.md), [ARM64 APK](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/releases/download/v0.2.453/StS2Launcher-v0.2.453-arm64-v8a.apk), [checksum](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/releases/download/v0.2.453/StS2Launcher-v0.2.453-arm64-v8a.apk.sha256).

| Check | Observed result |
| --- | --- |
| Android | Lint found no issues. All 70 JVM tests passed. [GitHub checks on main](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/actions/runs/50257248837) also passed. |
| Managed code | All 293 managed tests, 17 save and startup scenarios and 59 isolated build checks passed. Offline checks covered TCP fallback, retrying a different host, cancellation and processing replies before a remote close. |
| Isolated Samsung Fold | The full game downloaded while the launcher checked the Steam Cloud file list. Both Workshop syncs completed. Vanilla and modded combat and resume worked with disposable saves. BaseLib 3.4.10 character selection hooks and the Hextech Runes hand-size hook were present. |
| Release package | The [signed ARM64 build](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/actions/runs/50257254345) passed package, crypto, runtime and update compatibility checks against v0.2.452. The v0.2.452 updater recognized build `453001` and verified its metadata and checksum. |

The 17 save and startup scenarios also passed with the assemblies from the signed APK and a simulated remote service. The Fold used isolated test packages with Cloud writes disabled. The release APK has not been installed on the phone. Live two-way Cloud sync and a forced TCP fallback on the phone remain unverified.

## Previous release v0.2.452

[Release notes](release-notes/v0.2.452.md), [ARM64 APK](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/releases/download/v0.2.452/StS2Launcher-v0.2.452-arm64-v8a.apk), [checksum](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/releases/download/v0.2.452/StS2Launcher-v0.2.452-arm64-v8a.apk.sha256).

| Check | Observed result |
| --- | --- |
| Android | Lint found no issues. All 64 JVM tests passed. Both checks also passed on GitHub for the [release source](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/actions/runs/49379883129). |
| Saves and startup | All 293 managed tests and 17 local scenarios passed. Sync scenarios used a simulated remote service. |
| Launcher | Phone and tablet interaction checks passed. The desktop preview passed the vanilla, disabled and active mod checks. Godot reported resource leaks on exit with the mod active. |
| Samsung SM-F711B | In an isolated build, **Choose mods** opened Mods, an empty modded launch was blocked and Vanilla remained available. With disposable saves, abandoning standard runs increased losses after reload. Daily and custom runs left losses unchanged. The reporter's PC mode and live progress in [#53](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/issues/53) still need confirmation. |
| Release package | Build `452001` passed APK contents, crypto and upgrade compatibility checks against `451001`. The packaged launcher assembly matched both managed test builds. |

## Previous release v0.2.451

[Release notes](release-notes/v0.2.451.md), [ARM64 APK](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/releases/download/v0.2.451/StS2Launcher-v0.2.451-arm64-v8a.apk), [checksum](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/releases/download/v0.2.451/StS2Launcher-v0.2.451-arm64-v8a.apk.sha256).

| Check | Observed result |
| --- | --- |
| Android | Lint found no issues. All 64 JVM tests passed. Both checks also passed on GitHub for the [release source](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/actions/runs/49125353503). |
| Saves and startup | All 293 managed tests and 17 local scenarios passed, including a check that reports distinguish Steam Cloud transfers from gameplay. These scenarios use a simulated remote service. |
| Launcher | Phone and tablet interaction checks passed. Godot reported resource cleanup errors on exit from the desktop preview with an active mod, after the assertions passed. |
| Samsung SM-F711B | An isolated test build exercised the diagnostics with simulated Steam Cloud data. The stale progress reported on the S25 Ultra still needs a live support report. |
| Release package | Build `451001` passed APK contents, crypto and upgrade compatibility checks against `450001`. The packaged launcher assembly matched both managed test builds. |

## Previous release v0.2.450

[Release notes](release-notes/v0.2.450.md), [ARM64 APK](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/releases/download/v0.2.450/StS2Launcher-v0.2.450-arm64-v8a.apk), [checksum](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/releases/download/v0.2.450/StS2Launcher-v0.2.450-arm64-v8a.apk.sha256).

| Check | Observed result |
| --- | --- |
| Android build | All 64 JVM tests passed and lint found no issues. Both checks passed on GitHub for the [release source](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/actions/runs/49116799620). The launcher and startup harness built without Gradle deprecation warnings. |
| Android 7.0 | On an API 24 emulator, the production APK validator accepted a same-signer test upgrade and rejected a same-version package and a package signed by a different key. |
| Samsung SM-F711B | On Android 15 the keyboard opened and closed with `adjustResize` preserved. Test build `449000` installed in place, detected public build `449001` and downloaded and verified it. The test stopped at the permission prompt. |
| Regression checks | All 293 managed tests and 16 local save and startup scenarios passed. |
| Release package | Build `450001` passed APK contents, crypto and upgrade compatibility checks against builds `449001` and `449000`. The managed assembly matched the tested one. |

The Fold ran the test build from the same source commit as the release. The test did not grant installation permissions or complete a public APK installation through the updater. Steam login and gameplay were outside these checks.

## Previous release v0.2.449

[Release notes](release-notes/v0.2.449.md), [ARM64 APK](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/releases/download/v0.2.449/StS2Launcher-v0.2.449-arm64-v8a.apk), [checksum](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/releases/download/v0.2.449/StS2Launcher-v0.2.449-arm64-v8a.apk.sha256).

| Check | Observed result |
| --- | --- |
| Interrupted sync on Samsung SM-F711B | With a controlled HTTP service, a failed transfer left 20 files staged and no saves replaced. After restart, the launcher reused 18 verified files and downloaded 36, including a corrupted file and a changed file. All 54 matched the expected contents. |
| Progress and launch | The Home and Saves screens showed sync progress. A queued launch ran once after the successful retry. |
| Android shader warmup | Four forced passes on the Samsung reached 128 materials in 24–34 seconds. The last pass skipped 2,166 loose resources, completed all 443 requested loads and left a reusable warmup marker. Scene loads remain sequential. |
| Regression checks | All 293 managed tests, 64 Android JVM tests, 16 local scenarios and the launcher UI interaction test passed. Android lint found no issues. Gradle still reports deprecations and an experimental setting. |
| Release packaging | Build `449001` passed APK contents, Android crypto and update compatibility checks against build `448001`. The packaged managed assembly matched the one used for the managed tests. |

The phone checks used a validation build and a simulated Cloud service. The timings cover warmup alone. Live Steam Cloud sync and the result on the S25 Ultra in [#53](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/issues/53) still need confirmation.

## Previous release v0.2.448

[Release notes](release-notes/v0.2.448.md), [ARM64 APK](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/releases/download/v0.2.448/StS2Launcher-v0.2.448-arm64-v8a.apk), [checksum](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/releases/download/v0.2.448/StS2Launcher-v0.2.448-arm64-v8a.apk.sha256).

| Check | Observed result |
| --- | --- |
| Large save histories | With a simulated Steam service, the launcher downloaded and verified 1,001 synthetic run files on disk. A second sync made no additional downloads. |
| File limits | Matching histories with 10,000 files needed no changes. Different histories still prompted for a choice. A 10,001st managed file on either side stopped sync before any save was replaced. |
| Diagnostics | The tests distinguished a file limit failure from invalid download metadata without logging private paths or URLs in the failure line. |
| Regression checks | All 289 managed tests, 64 Android JVM tests and 16 local save scenarios passed. Android lint reported no issues. Gradle still emits deprecation and experimental setting notices. |
| Release packaging | Build `448001` passed APK contents, Android crypto and update compatibility checks against build `447001`. Its managed assembly matched the tested assembly. |

The large-history checks ran on desktop with small synthetic files. We have not measured memory use on a phone with a large save history, tested a live Steam Cloud transfer for this patch or confirmed the cause on the device in [#53](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/issues/53).

## Previous release v0.2.447

[Release notes](release-notes/v0.2.447.md), [ARM64 APK](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/releases/download/v0.2.447/StS2Launcher-v0.2.447-arm64-v8a.apk), [checksum](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/releases/download/v0.2.447/StS2Launcher-v0.2.447-arm64-v8a.apk.sha256).

On Android 7.0 and 7.1, install this APK over the existing app. The older updater can fail during APK validation. Uninstalling or clearing data removes local saves.

| Check | Observed result |
| --- | --- |
| Android 7.0 | The old ZIP method failed on API 24. The replacement accepted the v0.2.446 ARM64 APK and rejected an incompatible architecture and a corrupt archive. |
| Sign-in | On a Samsung SM-F711B running Android 15, Back dismissed the sign-in panel in a separate test build. |
| Regression checks | All 286 managed tests, 64 Android JVM tests and 16 local save scenarios passed. The packaged managed assembly matched the tested assembly. |
| Android lint | No errors or warnings in the Mono release report. Targeted exceptions are documented in the Android project. Gradle still emits deprecation notices. |
| Release packaging | Build `447001` passed APK contents, Android crypto and update compatibility checks against build `446001`. |

These checks did not cover a full update installation on a device or a live Steam sign-in.

## Earlier release v0.2.446

[Release notes](release-notes/v0.2.446.md), [ARM64 APK](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/releases/download/v0.2.446/StS2Launcher-v0.2.446-arm64-v8a.apk), [checksum](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/releases/download/v0.2.446/StS2Launcher-v0.2.446-arm64-v8a.apk.sha256).

| Check | Observed result |
| --- | --- |
| Android restart | On a Samsung SM-F711B, median restart validation time for a 256 MiB test archive fell from 601 ms to 197 ms across five timed trials per build. The test package ran separately from the installed launcher. |
| Launcher | Godot interaction checks passed at 412 and 1280 pixels wide. The desktop loader test handled 161 resources with at most eight outstanding and four finalized per frame. |
| Regression checks | All 286 managed tests, 61 Android JVM tests and 16 local save scenarios passed. The managed assembly in the APK matched the tested assembly. |
| Android lint | 15 errors and 35 warnings remain. The flagged locations were present in v0.2.445. The errors cover Android API levels, notification permission and key event dispatch. |
| Release packaging | Build `446001` passed APK contents, Android crypto and update compatibility checks against build `445001`. |

The device tests used an isolated build. We have not tested the signed release on a device, timed a full game launch or verified live Steam Cloud sync for this release.

## Earlier release v0.2.445

[Release notes](release-notes/v0.2.445.md), [ARM64 APK](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/releases/download/v0.2.445/StS2Launcher-v0.2.445-arm64-v8a.apk), [checksum](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/releases/download/v0.2.445/StS2Launcher-v0.2.445-arm64-v8a.apk.sha256).

| Check | Observed result |
| --- | --- |
| Mods page | The Godot interaction test passed at 360, 412, 884 and 1280 pixels wide. Browse requested the Slay the Spire 2 Workshop link once without updating or removing mods. Both actions remained visible above the mod list. |
| Regression checks | 293 managed tests and 16 local save-safety scenarios passed. The launcher assembly in the APK matched the tested assemblies. |
| Release packaging | Build `445001` passed APK contents, Android crypto and in-place update compatibility checks against build `444001`. |

The Android browser handoff and a new subscription followed by a live Workshop sync remain unverified on a physical device.

## Earlier release v0.2.444

[Release notes](release-notes/v0.2.444.md), [ARM64 APK](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/releases/download/v0.2.444/StS2Launcher-v0.2.444-arm64-v8a.apk), [checksum](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/releases/download/v0.2.444/StS2Launcher-v0.2.444-arm64-v8a.apk.sha256).

| Check | Observed result |
| --- | --- |
| Report memory | On Windows, summarising a 32 MiB test archive allocated 2,768 bytes, down from 134,575,384 bytes. Summarising the installed 2.16 GB archive allocated 3,008 bytes. These measurements cover the file summary only. |
| Save sync | Simulated failures covered an offline connection, HTTP 403, an expired Steam login and an upload abort. The tests checked that the new failure entries omit private details. |
| Regression checks | 293 managed tests and 16 local save-safety scenarios passed. The packaged launcher assembly matched the tested assemblies. |
| Release packaging | Build `444001` passed APK contents, Android crypto and in-place update compatibility checks against build `443001`. |

The [reported sync failure](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/issues/53) remains under investigation. This release has not been tested on the affected Samsung phone or with live Steam Cloud transfers.

## Earlier release v0.2.443

[Release notes](release-notes/v0.2.443.md), [ARM64 APK](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/releases/download/v0.2.443/StS2Launcher-v0.2.443-arm64-v8a.apk), [checksum](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/releases/download/v0.2.443/StS2Launcher-v0.2.443-arm64-v8a.apk.sha256).

| Check | Observed result |
| --- | --- |
| Launcher | Godot interaction checks passed at 360, 412 and 1280 pixels wide. Simulated session events covered saved login, verification, failure and confirmed sign-in. Resizing retained the selected tab and mode. |
| Galaxy Z Fold | On a separate test package using two virtual displays, the intro finished in 2.13 seconds on the wide display. A tap skipped it on the phone-sized display. Both reached Steam sign-in. Signed-out navigation worked. |
| Regression checks | 291 managed tests, 65 Android unit tests and 15 local save-safety scenarios passed. All three desktop mod selection scenarios passed their assertions. Godot reported leaked resources at exit in the active-mod fixture. |
| Lint | Changed C# files passed formatting checks. Android lint found 15 errors and 37 warnings. The previous Android source had 15 errors and 39 warnings. There were no new findings. |
| Release packaging | Build `443001` passed APK contents, Android crypto and signing compatibility checks against `442001`. The packaged launcher assembly matched the managed regression and save-safety test assemblies. |

The Fold runs preceded the saved-login label change. The final APK, a physically folded and unfolded session, and live signed-in dashboard actions remain untested on the device.

## Earlier release v0.2.442

[Release notes](release-notes/v0.2.442.md), [ARM64 APK](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/releases/download/v0.2.442/StS2Launcher-v0.2.442-arm64-v8a.apk), [checksum](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/releases/download/v0.2.442/StS2Launcher-v0.2.442-arm64-v8a.apk.sha256).

| Check | Observed result |
| --- | --- |
| Automated checks | 291 managed tests, 62 Android unit tests and 15 local save-safety scenarios passed. Both desktop launcher layouts and all three desktop mod selection scenarios passed. |
| Live Workshop downloads | A validation build on a Galaxy Z Fold ran three fresh syncs on `public-beta`. In each run, three of four mods staged, all 44 chunks completed without retries and all 16 files matched their Steam desktop revisions by SHA-256. |
| Interrupted transfer | With a controlled delay and the app in the background, the first chunk completed on its first attempt in 36.156 seconds. The previous request timeout was 10 seconds. |
| Release packaging | Build `442001` passed APK contents, Android crypto and signing compatibility checks against `441001`. The packaged launcher assembly matched the assembly used for the managed and save-safety tests. |

BaseLib failed revision validation before download in all three runs. The Fold tests used isolated storage and did not exercise Steam Cloud sync or installation of the final release APK.

## Earlier release v0.2.441

[Release notes](release-notes/v0.2.441.md), [ARM64 APK](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/releases/download/v0.2.441/StS2Launcher-v0.2.441-arm64-v8a.apk), [checksum](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/releases/download/v0.2.441/StS2Launcher-v0.2.441-arm64-v8a.apk.sha256).

| Check | Observed result |
| --- | --- |
| Automated checks | 290 managed tests, 62 Android unit tests and 15 local save-safety scenarios passed. Both desktop launcher layouts and the three desktop mod selection scenarios passed. |
| Live Fold test | A separate test app completed encrypted Steam connections in three cases. The default request returned 26 TCP servers. A controlled region request returned HTTP 500, and an unfiltered request returned no TCP servers. Both fallback requests returned 83 servers and connected on the first attempt. |
| Release packaging | Build `441001` passed APK contents, Android crypto and signing compatibility checks against `440001`. The packaged launcher assembly matched the assembly used in the managed tests and save-safety checks. |

The Fold test stopped before sending credentials. A full password and Steam Guard sign-in and installation of the final APK on the Fold remain unverified. The original reports do not include the directory responses.

## Earlier release v0.2.440

[Release notes](release-notes/v0.2.440.md), [ARM64 APK](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/releases/download/v0.2.440/StS2Launcher-v0.2.440-arm64-v8a.apk), [checksum](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/releases/download/v0.2.440/StS2Launcher-v0.2.440-arm64-v8a.apk.sha256).

| Check | Observed result |
| --- | --- |
| Automated checks | 286 managed tests and 15 deterministic save-safety scenarios passed. |
| Live Fold test | A saved Steam session connected. Azure accepted a disposable empty save as a ZIP with HTTP 201, Steam committed it, and an ordinary download restored zero bytes. Existing Cloud saves were preserved and the test files were removed. |
| Release packaging | Build `440001` passed APK contents, Android crypto and update compatibility checks against public `439001` and the Fold candidate `439013`. The packaged Steam transport code and dependencies match that normal candidate. |

Fresh password and Steam Guard sign-in and installation of the final APK on the Fold remain unverified.

## Earlier release v0.2.439

[Release notes](release-notes/v0.2.439.md), [ARM64 APK](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/releases/download/v0.2.439/StS2Launcher-v0.2.439-arm64-v8a.apk), [checksum](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/releases/download/v0.2.439/StS2Launcher-v0.2.439-arm64-v8a.apk.sha256).

The release exposes Workshop update controls before installed mods, compares verified
Android build numbers before offering launcher updates, and includes three-worker
save-upload batches with metadata verification and conditional read-back.

| Check | Observed result |
| --- | --- |
| Automated checks | 283 managed tests, 62 Android/JVM tests, 15 fake save-safety scenarios and both desktop UI profiles passed. Fold-sized UI scales were exercised in desktop Godot. Scoped formatting and generator guards passed. |
| Lint | 15 existing errors and 39 warnings; zero new diagnostic identities. Not a clean lint result. |
| Earlier Fold preservation | All 617 original Cloud files preserved and all nine owned test paths absent. Normal `438025` rendered Home offline; 1,178 protected local entries had zero semantic user-data differences. |
| Live Cloud limits | The empty-file PUT 403 remains unresolved. A later preservation GET timed out, blocking a repeat before writes. Full upload, cancellation/retry and metadata acceptance are incomplete. |
| Crypto lifecycle | The stopped-frame crypto timeout mechanism was reproduced in an offline Fold timer fixture; OS freezing delayed the fatal exception until resume. Production bridge behaviour is unchanged. |
| Deletion verification | Production expects a tombstone, but Steam returned `FileNotFound` after deletion. Test-owned cleanup verified absence separately; this does not fix production deletion. |
| Final release packaging | `439001`, built from clean commit `bb661b94b769647a13c942e4d1aa7ab946eea145`. Signing/update compatibility passed against `438015` and `438027`. Engine/dependencies match the tested candidate and test hooks are absent. SHA-256: `f44aa0ba23ba314188449cbdb5c96244d28177aaea6035079d1eaafcdd2862ff`. This final APK was not installed on the Fold. |

Actual Workshop version replacement and the final APK's complete update/install cycle
remain unverified on device. The [validation record](../tools/DownloadValidation/README.md#follow-up-empty-cloud-put-and-stopped-frame-crypto-timeout)
separates historical live results, deterministic fixtures and remaining evidence gaps.

## Previous release: v0.2.438

[Release notes](release-notes/v0.2.438.md), [ARM64 APK](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/releases/download/v0.2.438/StS2Launcher-v0.2.438-arm64-v8a.apk), [checksum](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/releases/download/v0.2.438/StS2Launcher-v0.2.438-arm64-v8a.apk.sha256).

This release replaces whole-file game transfers with verified chunk reuse, bounded
parallel fetching and persistent staging, and adds Pause/Resume routing. It also fixes
NUL-terminated Steam manifest filenames before staging suffixes are appended.

| Check | Observed result |
| --- | --- |
| Managed checks | 266 regression tests passed, including reuse, shared worker limits, interruption recovery, prepared-PCK authority, filename/path validation and obsolete-file cleanup before promotion. |
| Android/JVM | 56 tests passed with no failures or skips. Android lint still reports 15 errors and 39 warnings; every error location's source is unchanged from v0.2.437. Lint is not a clean pass. |
| Live Fold transfer | Candidate `438013`, SM-F971B, public-beta manifest `5756684179086186957`: 3,160,619,181 logical bytes transferred and verified. Raw Steam PCK verification passed before Android preparation reached v2. |
| Pause and process death | Actual UI Pause after 36,436,880 compressed bytes, then Resume and force-stop after another 34,646,944. Relaunch offered Resume; none of the 212 pause-verified or 387 restart-verified distinct staging identities was fetched again. |
| Concurrency | Three logical workers, including one large PCK; Java workers also peaked at three. |
| CDN reuse fixture | Synthetic moved-range layout over real Steam CDN: 14,215,464 logical bytes reused, exactly one missing 281,184-byte compressed chunk requested, expected final SHA-1. This is not a real same-branch update or a performance baseline. |
| Runtime limitation | Full sandbox runtime readiness rejected an identity mismatch because Java reads the normal app directory while C# uses the sandbox. The native guard was not bypassed. This does not establish a production runtime defect; full fresh-install readiness remains incomplete. |
| Preservation | Normal `438014` passed offline startup and remained installed/stopped. All 1,178 protected entries compared with zero semantic user-data differences; only documented runtime metadata changed. Saves, credentials, installed versions and four typed user preferences matched. |
| Release packaging | `438015`, built from clean commit `719ea3973637871bed5fabfd492a84674378d825`. Contents, Android crypto and update compatibility passed against `437002` and `438014`. Chunk-transfer/staging IL and transport dependencies match tested `438013`; managed/Java test hooks are absent. APK SHA-256: `a4aaa599583521f5dea83750450800f7fa35206f205b3f226cd6766fbdafc986`. This final APK was not installed on the phone. |

Detailed commands, identities, interruption observations and evidence gaps are in the
[download validation record](../tools/DownloadValidation/README.md#manifest-filename-fix-and-focused-fold-verification-13-november-2026).
Separate PCK corruption/retention acceptance, accessible same-branch update cases,
paired speed comparisons and gameplay after a fresh download remain unverified.

## Previous release: v0.2.437

[Release notes](release-notes/v0.2.437.md), [ARM64 APK](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/releases/download/v0.2.437/StS2Launcher-v0.2.437-arm64-v8a.apk), [checksum](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/releases/download/v0.2.437/StS2Launcher-v0.2.437-arm64-v8a.apk.sha256).

The release restores game-owned input initialization using the change tested in
candidate `437001`, recorded below. The final APK has not been installed on a
phone; its checks establish packaging and update compatibility, while the
functional observations concern the candidate.

| Check | Observed result |
| --- | --- |
| Build source | `9066e566dca7b131cfc9cddbeada4a97f935e607`; the production file has the same SHA-256 recorded for the phone-tested candidate below. |
| Managed checks | Release build with analyzers passed, zero errors and zero warnings on this incremental run. Scoped `dotnet format --verify-no-changes` passed. 220 managed regressions passed before merge and again on merged `main`. |
| Android checks | 56 JVM tests passed, none failed or skipped. Android lint reports 15 errors and 39 warnings, matching the retained pre-merge baseline with no new diagnostic identities; the existing Gradle configuration does not fail on lint errors. |
| Final APK | `0.2.437` / `437002`, `arm64-v8a`. Build, contents and Android crypto checks passed. SHA-256: `b3ca14be47d7b3e5a8e465d33b809877e9c38b1840db1e818cda715496c67169`. |
| Update compatibility | Passed against v0.2.436 (`436009`) and the installed candidate (`437001`): same package `com.sts2launcher.overhaul.fork.local`, certificate `FD0E3D5ACF435C1D23BFC5C426E99AA9EB5808619FF1FC214FFCA99CFAC7E57A`, and higher version code. |
| Remaining device checks | Install the final APK; actual confirm-shortcut activation, physical keyboard/controller input and the separate stability procedure remain unverified. |

The final APK, checksum and metadata are under `artifacts/android/` as
`StS2Launcher-v0.2.437-arm64-v8a.apk` and its `.sha256` and `.json` sidecars.
Release build, lint, regression and update-check logs are retained under
`artifacts/input-initialization/`.

## Phone-tested candidate: game-owned input initialization

`0.2.437-input-init-local` / `437001` was built locally and installed in place on
the SM-F971B test phone; this candidate artifact was not published. The existing Android input hook
now loads real settings only when needed, then allows the selected game's original `NInputManager.Init`
to initialize its keyboard and controller bindings. Settings-load exceptions
return a faulted task to the existing game error handler. The Android Steam-input
fallback remains in place.

The change removes the copied mapping initialization, its reflection helpers and
the premature mappings-initialized message: 131 production lines removed and 13
added. The publicizer/input-layout tests from PR #49 were not present on `main`
and were not imported; the existing original-visibility and preload tests remain.

| Check | Observed result |
| --- | --- |
| Source | Change from base `c64b52ae5f6d65089e8f7159fef40f33426dcd89`, now committed as `9066e566dca7b131cfc9cddbeada4a97f935e607`. `ControllerInputPatches.cs` SHA-256: `57e0dcda47e2f12f57a3270e295c97819568457766fe1cc1fed9d2483f6496ef`. |
| Managed build | Passed with 92 warnings and zero errors. |
| Managed regression suite | 220 passed, zero failed. These existing tests do not establish working Android keyboard bindings. |
| Release preparation | Fresh managed build/analyzers and scoped `dotnet format --verify-no-changes` passed; 220 managed and 56 Android/JVM tests passed. Android lint reports 15 errors and 39 warnings, matching the retained pre-merge baseline with no new diagnostic identities. Gradle's existing configuration does not fail on lint errors. |
| Packaged launcher assembly | The prefix has the planned `bool(ref Task)` signature, retains the Steam fallback, and contains none of the removed initialization/mapping methods. |
| ARM64 APK | Contents and Android crypto-patch checks passed. SHA-256: `dacf19b5a9ccc62c97f822bc05941ecbf677ea7cba9605056d9f154400982a52`. |
| Update compatibility | Passed against published v0.2.436 (`436009`): same package `com.sts2launcher.overhaul.fork.local`, same certificate `FD0E3D5ACF435C1D23BFC5C426E99AA9EB5808619FF1FC214FFCA99CFAC7E57A`, higher version code. |
| Device baseline | SM-F971B, Android 17, installed `0.2.436` / `436009`. Its pulled APK matches the retained release byte for byte (SHA-256 `485bee90205da1fa7981a244911da27732ce1515efa7e4ab8b82c2adf0e56200`). On a cold launch the keyboard columns were empty and E did not end combat turn 1, while touch worked. |
| Game identity | Selected `public-beta`, v0.111.0. Source and active `sts2.dll` SHA-256 both `0861bfa1df347538d932f22d580e75420f08082792eb914e53b4882764acdbe9`; installed game identity `9eb628025c148dd818cb80ca514892303bd2f8aeb7d2602aac2a92efac850b57`. |
| Candidate installation | `adb install -r` succeeded without uninstalling or clearing data; Android reports `0.2.437-input-init-local` / `437001`. |
| Default keyboard bindings | Reset through the game UI, then force-stopped and restarted. In Mouse + Keyboard, one E advanced turn 1 to turn 2 (80 to 68 HP). After switching with an arrow key, Keyboard-Only Mode showed its own prompts: Enter did not end turn 2, and one E advanced it to turn 3 (68 to 62 HP). |
| Saved keyboard bindings | Rebound through the game UI, then force-stopped and restarted again. Mouse + Keyboard: E left turn 1 unchanged; one Q advanced it to turn 2. Keyboard-Only: E left turn 2 unchanged; one R advanced it to turn 3, with the R prompt displayed. The UI paired mouse/keyboard confirm and end turn on Q while keyboard-only confirm stayed on Enter. |
| Startup and touch | Three candidate cold game launches reached the title screen, loaded real settings through the prefix and initialized the Godot fallback. Captured process logs contain no input-initialization exceptions or old missing-map warnings. Touch navigated settings and played Bash and Strike in the temporary run. Offline save synchronization logged TimeoutException and continued locally with automatic Push paused. |
| Restoration | Original bindings restored (mouse/keyboard E confirm/end turn; keyboard-only Enter confirm, E end turn), Keyboard-Only preference off, profile 1 selected, and Modded with the original four enabled mods selected again. Only the initially empty Vanilla profile 3 was used and then deleted through the game UI; it shows Empty again. Profile 1 retained its displayed playtime/update date and Continue option. Wi-Fi and mobile data restored to their original enabled states; app stopped. Private save files were not directly inspected or overwritten, so no byte-for-byte preservation claim is made. |
| Coverage limits | Keyboard checks used ADB application-level key events. Physical keyboard and controller were not exercised; none was attached in the input-device inventory. Actual confirm-shortcut activation in a supported confirmation context remains unverified; the character-selection button overrides its hotkey to Select, so its response to E is not confirm evidence. The settings-load failure contract was reviewed in source, without injecting a device failure. |

The observed default and saved end-turn behavior verifies the initialization
repair on this split-map beta build. It does not establish every keyboard action
or physical-device input path. Resetting or rebinding during a session alone was
not counted as initialization evidence; the functional checks above followed
process termination and a fresh game launch.

The APK, checksum and metadata are under `artifacts/android/` with the name
`StS2Launcher-v0.2.437-input-init-local-arm64-v8a.apk`. Local build, regression and
update-check logs are under `artifacts/input-initialization/`; phone screenshots
and process logs are in its `android/` directory. A device/Steam save conflict was
left unresolved without choosing either source. Acceptance ran offline to
preserve both copies; the conflict still needs the user's source choice.

## Previous release: v0.2.436

[Release notes](release-notes/v0.2.436.md), [ARM64 APK](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/releases/download/v0.2.436/StS2Launcher-v0.2.436-arm64-v8a.apk), [checksum](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/releases/download/v0.2.436/StS2Launcher-v0.2.436-arm64-v8a.apk.sha256).

This release replaces launcher-owned mod parsing/loading and activation
guesses with the selected game's original framework. It removes the restricted
BaseLib initializer, named patch exclusions, assembly publicizing and replacement
model construction. Android Mono and Harmony now have pinned source recipes.

| Check | Observed result |
| --- | --- |
| Managed / Android JVM | 220 / 56 passed. This includes committed-package recovery, writable package state, fresh result identity, cold reopening, read-only background migration and rejected stale UI completions. |
| Pre-merge lint | Managed analyzers and source whitespace/syntax checks pass. Android lint reports the same 15 errors and 39 warnings on this change and `main`; comparison finds no new diagnostics. The existing Gradle configuration does not fail on lint errors. |
| Original loader contracts | Both supported game initialization shapes pass in separate desktop processes, including original discovery, dependency ordering, multiple manifests, exact manual selection, early secondary scripts and original failure propagation. |
| Desktop representative packages | Five unmodified packages initialize; original model construction, serialization-cache initialization and repeated act/encounter access pass. |
| In-place phone update | Candidate `436008` installed over the existing package with the same signing certificate; no uninstall or application-data clearing. |
| Published APK | `0.2.436` / `436009`, built from `33abc177097fe55bd2c630756f55ecd5e7a60ef8`. Contents, crypto, signing, checksum and update compatibility pass. It was not phone-tested at publication; device evidence in this table concerns candidate `436008`. The November 2 keyboard baseline above subsequently used the installed final APK. |
| Steam preparation on phone | Authenticated `mysubscriptions` query returns all four subscriptions. All four committed packages prepare successfully; their 17 payload files match the desktop packages. |
| Android host | Ordinary MD5, SHA-1, SHA-256 and background-stream SHA-256 pass on the Java-hosted phone process. Importer profile controls and BaseLib configuration render and respond through the unmodified packages' Godot scripts. |
| Runtime gate | The original ARM64 method-pointer preparation and protected-member access failures are reproduced. The corrected source pair passes the integrated ARM64 contract, including 92 named-assembly access checks, cached code, exception regions, assembly context, first invocation and required initialization; 64 worker collections/callbacks also pass. Candidate `436008` has no cached `UnlockState` failure or protected-field exception in the observed combat. x86_64 is built but not executed. |
| Android functional flow | Unmodified ARAM runs through actual combat, card awards and shared BaseLib hooks. QuickRestart restores the original enemy HP, energy and hand. Save and Quit followed by process termination and cold Continue preserves the modded card, rune and custom run configuration; their combat effects still execute after reload. |
| CookieCursor settings | Unmodified CookieCursor adds working settings controls, writes its sibling configuration and reloads the saved setting after process termination. Physical-mouse cursor appearance and multiplayer behaviour were not observed. |
| Isolation and status | Candidate `436008` Vanilla completion has zero sources, zero mods and native `IsRunningModded=false`. Disabled manual sources are absent from Modded discovery. Cold reopening shows matching Workshop/manual results; changing a companion config invalidates them, and a new launch establishes a matching result. |
| State preservation | All 403 game/save/settings files match the October 26 pre-test snapshot byte for byte. Newer user progress is preserved. Temporary packages, helper application and device backup directory are removed; profile 1 and connectivity are restored. All four Workshop choices remain enabled because the user's newer active run contains ARAM data. |

These results cover the shared loader/runtime path and the observed Android
functionality.
The original Whirlwind failure was traced to the shared protected-access contract;
the subsequent run offered Battle Trance, exercising the same card-award path.
The final ARM64 APK was published as the latest GitHub release at that time. These checks
do not certify every Workshop package or replace the separate stability procedure
recorded below. Evidence is retained under `artifacts/mod-framework-device/`.

## Previous release: v0.2.435-preload-repair-local-r2

[Release notes](release-notes/v0.2.435-preload-repair-local-r2.md), [ARM64 APK](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/releases/download/v0.2.435-preload-repair-local-r2/StS2Launcher-v0.2.435-preload-repair-local-r2-arm64-v8a.apk), [checksum](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/releases/download/v0.2.435-preload-repair-local-r2/StS2Launcher-v0.2.435-preload-repair-local-r2-arm64-v8a.apk.sha256).

The connected phone reproduced the v434 title-screen freeze. Android preparation publicizes game members, but the existing preload patch searched only nonpublic members and failed installation. Both lookup helpers are repaired in place, with all six field and three method shape checks retained. See the [repair and validation report](title-screen-preload-repair-2026-10-02.md) and existing [PR #48](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/pull/48).

The first candidate, code `435001`, still froze on its fifth cold Modded attempt
with all three prefixes installed. The captured native stacks and an actual Android
Mono regression exposed the existing bootstrap leaving the native engine thread
GC-unsafe after first delegate creation. That bootstrap now enters GC-safe native
execution at the same boundary; later callbacks and 64 worker collections pass.

156 managed tests, 56 JVM tests, all 12 save-safety scenarios, the real-resource
probe and the Android Mono regression pass. The signed ARM64 r2 candidate
(code `435002`) passes APK/crypto/update-compatibility checks and installed in place
without resetting app data. Two full cold Modded and two Vanilla launches pass
Common completion, 60-second title interaction, gameplay entry and Save and Quit.
A third Modded launch completes Common but is excluded after the user removes
the phone during title observation. No r2 freeze was observed. The phone is now
unavailable; the remaining comparison and 18 Modded successes, including warm
and lifecycle cases, are pending. The original failure captures and first APK
are retained. PR #48 is merged and r2 is published at the user's explicit request
before completing physical acceptance; freeze resolution is not yet established.

## Previous release: v0.2.434-cleanup-local

[Release notes](release-notes/v0.2.434-cleanup-local.md), [cleanup and validation report](system-cleanup-2026-10-02.md), [ownership inventory](../REDUCTION_INVENTORY.md), [ARM64 APK](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/releases/download/v0.2.434-cleanup-local/StS2Launcher-v0.2.434-cleanup-local-arm64-v8a.apk), [checksum](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/releases/download/v0.2.434-cleanup-local/StS2Launcher-v0.2.434-cleanup-local-arm64-v8a.apk.sha256).

| Item | Result |
| --- | --- |
| Package / version code | `com.sts2launcher.overhaul.fork.local` / `434001` |
| Managed tests | 154 passed |
| Android/JVM tests | 56 passed |
| Save-safety scenarios | 12 passed, simulated remote |
| Real-resource preload / UI / mod fixtures | Desktop checks passed; see report for exact scope |
| APK | ARM64 build/contents/crypto passed; matches published v0.2.432 and retained v0.2.433 package and certificate with increasing code |
| Physical phone at publication | Unavailable; no install or launch validation then. A later connected-phone investigation reproduced the freeze. |
| Original title-screen freeze / Android Steam transfer | Freeze reproduced on v434 and the first v435 candidate; r2 has two full Modded and two Vanilla passes, with full acceptance pending after device removal. Real Android Steam transfer remains pending. |

Published at the user's request after local verification. No installation or data reset was performed. The existing 20-launch acceptance procedure remains required; publication does not establish device stability.

## Previous release: v0.2.432

[Release notes](release-notes/v0.2.432.md) record 140 managed tests, 53 Android tests, 12 save scenarios, desktop resource probes and emulator checks. The ARM64 artifact was not physical-device tested.

## Earlier device record: v0.2.431

[Download and release notes](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/releases/tag/v0.2.431)

| Item | Result |
| --- | --- |
| Target | ARM64 Android |
| Package | `com.sts2launcher.overhaul.fork.local` |
| Android version code | `431000` |
| Managed tests | 133 passed |
| Android unit tests | 45 passed |
| Save-safety scenarios | 12 passed, using a simulated remote |
| Launcher UI checks | Passed at phone and desktop sizes |
| APK checks | Build, contents, architecture, and crypto checks passed |
| Samsung SM-F971B, Android 17 | Installed over the existing app; launcher initialization completed |
| Full game loading on this APK | Still unverified; the selected game branch was mid-download during the check |

The simulated save tests do not prove a real Steam Cloud transfer. Desktop mod tests do not prove that a mod works on Android. The in-app updater's full download-to-install cycle also needs a device test with a newer compatible APK.

## Earlier results

- **v0.2.429 RC4:** ten successful launches on the Samsung SM-F971B, including cold/warm starts, background/resume, and lock/unlock. See the [original report](release-notes/v0.2.429-issue38-arm64-rc4.md).
- **v0.2.430 RC3:** the reporter of missing music and delayed sound effects confirmed on August 29 that both worked after updating. See [their reply on issue #37](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/issues/37#issuecomment-5461909959). That fix is included in v0.2.431.

Those results apply to those builds and devices; they are not a completed game test of v0.2.431.

## Still needs testing

- Install and test the published v0.2.437 APK (`437002`) on an ARM64 phone. The keyboard evidence above comes from candidate `437001`; actual confirm-shortcut activation and physical keyboard/controller input remain unverified. The installed v0.2.436 APK was used as the keyboard baseline above.
- Complete the [20-launch stability procedure](launch-flow-audit-2026-10-02.md#physical-device-acceptance--pending-at-the-users-direction) on the same APK, including warm launches, background/resume and lock/unlock. The earlier freeze was captured; its resolution still needs this acceptance testing.
- Audio and graphics on more devices and drivers.
- Real Steam Cloud transfers and switching play between PC and Android.
- Additional Workshop packages, game versions and untested mod features, including physical-mouse cursor behaviour and multiplayer interactions.
- The in-app updater's full download-to-install cycle with a newer compatible APK.
- LAN multiplayer across devices.

Password-protected Steam branches are not supported. x86_64 emulator builds are for diagnostics, not the supported game target.

For help, see [Troubleshooting](android-troubleshooting.md). Current ownership is in [the reduction inventory](../REDUCTION_INVENTORY.md); launch investigation and pending device acceptance are in [the October audit](launch-flow-audit-2026-10-02.md). Dated release/refactor notes retain their original build-specific scope.
