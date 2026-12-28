# Changelog

## 2026-12-28 - v0.2.455 Launcher layout and scrolling

- Centre the Play icon and label together. Move navigation into the header on short landscape screens and keep the download progress and Pause action visible together.
- Remember the scroll position on each tab. Tap the selected tab to return to the top. Put **Remove Workshop files** below the mod list.
- Keep buttons steady during background checks and transfers. Give sign-in prompts more room for large text and keep confirmation choices visible while long messages scroll. See the [release notes](docs/release-notes/v0.2.455.md).

## 2026-12-21 - v0.2.454 Workshop mods and Steam sign-in

- Download The Fool when Steam confirms the current manifest but omits the snapshot history. Let the other selected mods start after Mod Launch Manager loads first.
- Give Stats the Spire a writable settings folder. Fix Android startup for ModConfig 0.2.4 and SpeedX 0.11.12 without editing Workshop files.
- Show enabled, disabled and required states, distinguish DLL startup failures and let users swipe over mod rows to scroll.
- Keep the Steam form active while typing and scroll focused fields into view without moving the launcher header. See the [release notes](docs/release-notes/v0.2.454.md).

## 2026-12-18 - v0.2.453 Steam connections and mod compatibility

- Prefer native Android WebSockets for Steam with encrypted TCP fallback during connection setup. Give concurrent Steam sessions distinct login IDs.
- Check installed versions in the background and recognize matching Workshop manifests when Steam uses different revision labels.
- Delay BaseLib 3.4.10 character selection setup until the game is ready. Load managed Vortice and SharpGen references from the selected game for Hextech Runes. See the [release notes](docs/release-notes/v0.2.453.md).

## 2026-12-14 - v0.2.452 Choose mods before starting a modded game

- Show **Choose mods** on Home when Modded is selected with no mods enabled. Tapping it opens the Mods screen.
- Check for an empty mod selection before launch, including restored launches and Safe Start. Vanilla and modded saves remain separate. See the [release notes](docs/release-notes/v0.2.452.md).

## 2026-12-13 - v0.2.451 Steam Cloud save diagnostics

- Show which progress file the game loads, including profile, vanilla or modded mode and backup use. Support reports now include file sizes and checksums for comparing game reads and writes with Steam Cloud transfers.
- Keep **Create support report** available in Help before sign-in. See the [release notes](docs/release-notes/v0.2.451.md) for how to report stale progress.

## 2026-12-13 - v0.2.450 Android updater and keyboard maintenance

- Use AndroidX to read build numbers consistently in the updater and recovery screen. Keep signer checks on Android 7 and 8.
- Preserve the keyboard adjustment mode configured by the app.
- Run Android lint and JVM tests on pull requests with the same Gradle wrapper used for local builds. See the [release notes](docs/release-notes/v0.2.450.md).

## 2026-12-13 - v0.2.449 Resumable Steam Cloud sync and faster shader warmup

- Download up to three Steam Cloud files at once and reuse verified downloads when retrying an interrupted sync.
- Show sync progress, file counts and a reminder to keep the launcher open. Wait for a successful sync before starting a queued game.
- Skip unrelated shader resources and stop scanning once Android has enough materials for warmup. See the [release notes](docs/release-notes/v0.2.449.md).

## 2026-12-13 - v0.2.448 Steam Cloud sync for large save histories

- Raise the local and Steam Cloud sync limit from 1,000 to 10,000 files so players with long run histories can sync their saves.
- Distinguish file limit failures from a mismatched Steam app ID or a missing download host in support reports. See the [release notes](docs/release-notes/v0.2.448.md).

## 2026-12-12 - v0.2.447 Android 7 updater fix and launcher cleanup

- Fix APK validation on Android 7.0 and 7.1. Users on those versions should install this release over the existing app to get the fix.
- Improve Back navigation and autofill in the Steam sign-in panel and handle missing Steam response data.
- Consolidate Android storage checks and audio initialization. See the [release notes](docs/release-notes/v0.2.447.md).

## 2026-12-12 - v0.2.446 Game loading and startup recovery

- Avoid repeated archive reads during Android restart checks and move file operations off the main thread.
- Preserve Safe Start across restarts, check the selected game before retrying and restore controls after a failed launch.
- Keep recent startup events in support reports and track shader warmup per game and renderer. See the [release notes](docs/release-notes/v0.2.446.md).

## 2026-12-12 - v0.2.445 Browse Steam Workshop from Mods

- Open the Slay the Spire 2 Workshop from the Mods page. A hint explains how to download new subscriptions when you return. See the [release notes](docs/release-notes/v0.2.445.md).

## 2026-12-12 - v0.2.444 Support report memory fix and Steam Cloud diagnostics

- Keep the game archive out of text reads when creating a support report. Include text only for files up to 4 KiB.
- Record the failing sync step and available Steam, HTTP and network error codes. See the [release notes](docs/release-notes/v0.2.444.md) for how to report a failed sync.

## 2026-12-12 - v0.2.443 New launcher dashboard and startup animation

- Choose Vanilla or Modded, check Steam Cloud and the installed version, and manage Workshop mods from Home. Wider screens show mod switches and sync actions alongside the game overview.
- Distinguish saved Steam credentials from a confirmed online session. Keep the selected tab and mode when folding or unfolding.
- Restore the skippable Android startup animation and wait for it to finish before showing the Steam sign-in panel. See the [release notes](docs/release-notes/v0.2.443.md) for test coverage.

## 2026-12-12 - v0.2.442 More time for Android Steam downloads

- Allow 60 seconds instead of 10 for each Steam depot manifest or file chunk on Android. This helps Workshop and game downloads survive short interruptions.
- See the [release notes](docs/release-notes/v0.2.442.md) for the Galaxy Z Fold results and the separate BaseLib revision issue.

## 2026-12-12 - v0.2.441 Android Steam sign-in connection fixes

- Try Steam's alternate server list on Android if the primary directory returns HTTP 5xx or no TCP servers.
- Report failed connection attempts that end in an early disconnect separately from timeouts. See the [release notes](docs/release-notes/v0.2.441.md) for device test results.

## 2026-12-11 - v0.2.440 Android Steam connection and empty save uploads

- Request TCP connection servers from the Steam directory on Android using `cmtype=netfilter`.
- Upload zero-byte saves as ZIP payloads while preserving their original size and SHA-1. A normal download restores the empty file.
- Verify a live empty-save upload and read-back on the Galaxy Z Fold using a saved Steam session. See the [release notes](docs/release-notes/v0.2.440.md).

## 2026-11-14 - v0.2.439 mod controls and launcher update checks

- Move Workshop update controls above the installed-mod list and verify first-screen visibility and click routing.
- Compare verified APK build metadata with the installed Android build number before showing update prompts. Keep checksum, package, certificate, architecture and installation checks.
- Upload changed saves through three bounded workers, verify commits with usable SHA-1/size metadata, and use read-back only when needed. Preserve cancellation draining, interrupted state and deletion ordering.
- Record controlled Cloud preservation/cleanup and the reproduced stopped-frame crypto failure; keep diagnostic helpers out of normal packaging.
- Verify 283 managed, 62 Android/JVM and 15 save-safety cases plus desktop UI regressions. Existing Android lint findings remain; live Cloud and final-APK device acceptance are incomplete. See [release notes](docs/release-notes/v0.2.439.md).

## 2026-11-13 - v0.2.438 chunk downloads and resumable updates

- Reuse verified Steam chunks from installations and partial downloads, including content moved within changed files; deduplicate missing content within each depot.
- Fetch chunks through one bounded pool: three workers on Android and eight on desktop, including when one large archive remains.
- Keep verified staging across Pause, failure and process death; offer Resume before destructive redownload recovery. Verify complete replacements before promotion and keep installation readiness checks.
- Handle NUL-terminated Steam filenames consistently for installed, staged and donor paths, retaining `.downloading` suffixes and path-containment checks.
- Separate reused/resumed content from completed compressed payload in progress. Keep authoritative prepared-PCK retention and reconstruct changed content before Android preparation.
- Remove obsolete files after replacement verification and before promotion so an old file does not block a new implicit directory.
- Record 266 managed and 56 Android/JVM checks, Fold transfer/restart evidence and the remaining native sandbox-readiness limitation in the [release notes](docs/release-notes/v0.2.438.md). No percentage speed improvement is claimed.

## 2026-11-02 - v0.2.437 game-owned input initialization

- Let the game initialize keyboard and controller bindings from its own defaults and saved settings; remove the launcher's copied mapping initializer and unused reflection helpers.
- Keep settings readiness and the Android Steam-to-Godot controller fallback in the existing input hook.
- Publish the signed ARM64 APK with update compatibility against v0.2.436 and candidate 437001. See [release notes](docs/release-notes/v0.2.437.md) for cold-start keyboard evidence, automated checks and remaining verification limits.

## 2026-10-26 - Documentation corrections

- Correct mod loading results, first-time save copying, Safe Start synchronization and offline-launch requirements.
- Align build instructions and runtime/update documentation with the current implementation; separate dated investigations from current guidance.
- Simplify bug-report forms and repair release links. These are documentation changes; no APK or device-test results are added.

## 2026-10-26 - v0.2.436 original mod framework on Android

- Restore the game's discovery, initialization and model construction; remove named-mod workarounds, publicizing and activation guesses.
- Build the shared patching runtime from pinned sources and preserve complete Workshop generations with rollback on failed preparation.
- Bind displayed results to the actual game, runtime, package contents and selection.
- Publish the signed ARM64 APK with update compatibility against v0.2.435 and candidate 436008. See [release notes](docs/release-notes/v0.2.436.md) for candidate gameplay evidence and final-APK verification limits.

## 2026-10-02 - v0.2.435-preload-repair-local-r2 Android preload and Mono repairs

- Repaired the existing preload lookup to accept publicized Android members while preserving all field and method shape checks and loading budgets.
- Repaired the existing Mono bootstrap to leave its native engine host GC-safe after first delegate creation; subsequent callbacks retain their existing transitions.
- Consolidated the older fix PR's test scaffolding into the existing preload test file and extended the existing probe with an actual Android Mono GC regression.
- Published at the user's request after local checks and two full Modded/two Vanilla phone passes. Full device acceptance and intermittent freeze resolution remain pending; see [release notes](docs/release-notes/v0.2.435-preload-repair-local-r2.md).

## 2026-10-02 - v0.2.434-cleanup-local launch repairs and code cleanup

- Repaired startup task ownership, late-completion handling, preload fallback ordering and diagnostic sampling in the existing launch flow.
- Consolidated menu readiness, diagnostic marker reads, file hashing, authentication retries, mod-result validation and Android restart decisions into their existing owners.
- Removed superseded wrappers and the silent native sound subsystem; consolidated 301 source fragments into 63 responsibility files.
- Preserved launch contracts, stored formats, saves, credentials, mod selection and the existing package/signing channel.
- See [release notes](docs/release-notes/v0.2.434-cleanup-local.md) for local validation and pending physical-device acceptance.

## 2026-09-06 - v0.2.431 launcher and startup improvements

- Improved launcher layout and navigation with no horizontal scrolling.
- Added GitHub diagnostic bug reports and verified in-app APK updates.
- Unified startup task ownership, scene readiness, Android restart requests, and safe timeout handling.
- Preserved the previous v0.2.430 release FMOD/PCK preparation fixes by merging their source into main.
- See [release notes](docs/release-notes/v0.2.431.md) for validation and device-test limits.

## 2026-08-22 - Issue #38 runtime identity and ARM64 RC4

- Made the final installed PCK and source `sts2.dll` authoritative, removing stale marker/manifest fallbacks from selected-game identity.
- Made Steam branch updates transactional and fail-closed with per-branch `updating`/`ready` state.
- Added unique staging, complete validation, atomic promotion/rollback, and final-path revalidation for runtime packs and the Android active assembly cache.
- Limited redownload/native recovery to the selected branch so saves, credentials, Workshop content, and unrelated downloaded branches are preserved.
- Removed the bulk **Remove old versions** behavior from the current launcher.
- Bound main-menu readiness and launcher-overlay dismissal to one launch-attempt ID, foreground activity, and window focus so late callbacks cannot complete a later launch.
- Published [`v0.2.429-issue38-arm64-rc4`](https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/releases/tag/v0.2.429-issue38-arm64-rc4) for `arm64-v8a`. The exact APK passed 10/10 Samsung `SM-F971B` / Android 17 launches: four cold, four warm, one background/resume, and one lock/unlock, with preservation checks passing.

## 2026-08-13 - Launcher simplification candidate prerelease

- Reduced the shared launcher shell to one useful status on Home and exceptional-state banners on secondary pages.
- Simplified Home, Saves, Versions, Mods, and Help around one decision and one dominant action per page.
- Kept save states, mod runtime results, version selection, and recovery actions explicit and truthful without repeating internal state as prose.
- Restored the existing Android main-menu preparation and startup-task lifetime guard with one focused behavioural test.
- Added an opt-in, same-APK deferred-preload experiment for a later one-device comparison; normal loading remains the default and no device result is claimed.
- Built `0.2.428-launcher-simplification-unverified` from the current source for offline inspection and prerelease handoff. No Android device was available for this build.

## 2026-08-13 - Mod-loading candidate prerelease

- Converged Workshop and manual mods into one validated, persisted launch plan and one loader path.
- Made missing or corrupt selection default to Vanilla and made Modded mode require an explicit selection.
- Added truthful persisted mod results and launcher states for installed, enabled, loaded last launch, partial, failed, stale, and not tested.
- Added early compiled-script registration for the representative importer, fail-closed activation evidence, current `ModManager` compatibility, and an Android-safe BaseLib path that omits the demonstrated hanging CustomPile compatibility patch.
- Reduced the retained mod tests to one representative fixture, fresh-process Vanilla/disabled/active checks, and one launcher interaction journey.
- Built and inspected the ARM64 `0.2.425-mod-chain-fix2-unverified` candidate. A limited device run showed BaseLib and ImportVanillaSaves loading and activating, the modded save namespace being used, and main-menu startup. The retained event then entered an intermittent live-process freeze after the main menu appeared; it does not prove a process crash. The importer control and relaunch result remain unverified, so this is an unverified prerelease rather than a phone-ready release.
- Reconnected the existing Android rendered-frame menu preparation and startup-task lifetime guard, added one behavioural lifetime test, and built the unpublished `0.2.426-main-menu-handoff-diagnostic` ARM64 artifact. This is diagnostic evidence only, not an Android stability claim.

## 2026-08-09 - Save-sync restoration and reduction (unreleased)

- Replaced the former coordinator/cache/recovery/evidence stack with one Steam Cloud transport, one manifest-based synchronization service, and one atomic four-field sync-state document.
- Added automatic Pull before the first settings/profile read and automatic verified Push after committed gameplay save changes, while keeping local writes authoritative and launch fail-open.
- Restored the Saves page actions `Sync now`, `Pull from Steam`, and `Push to Steam`; automatic and manual operations use the same service and conflict policy.
- Retained Steam authentication, owned-game and Workshop download, unconditional launch, the existing package identity, and the app-private save root.
- Removed recovery bundles, backup/export/snapshot/quarantine surfaces, evidence collectors, architecture matrices, static-audit families, and release-governance scaffolding.
- Redesigned the launcher around Home, Saves, Versions, Mods, and Help, with one focused navigation/action test.
- Built and structurally inspected the ARM64 `0.2.421-auto-sync-unverified` candidate. Offline tests pass, but no Android device was available and real Steam enumerate/download/upload/commit/read-back remains unproven.
- Kept the downloader's existing idle-timeout suspension without restoring the abandoned Cloud-specific timer workaround.

Older implementation history remains available in Git commits and published GitHub releases.
