# StS2 Launcher WSS

This is a separate ARM64 build of the full launcher. It uses the v0.2.452 Godot runtime and compiles the managed and Android launcher sources from this checkout. The trial restricts Steam Cloud to downloads. The production launcher from v0.2.454 and the test.8 trial share the same Mono compatibility fixes.

## Testing on Android

1. Install the APK as **StS2 Launcher WSS**. It uses the package `com.sts2launcher.overhaul.wsstrial`. Leave the regular launcher installed.
2. Sign in from the test app on your own device. Keep credentials and Steam Guard approvals on your device.
3. Open **Help → Show technical details**. Lines beginning with `[Transport]` identify native WSS setup, successful connections and TCP fallback. These lines contain no account names, codes, tokens or payloads.
4. Check the game version list, Workshop and **Saves → Get saves from Steam** as needed. The separate package starts with an empty local store. Game files must be installed in the test app for gameplay.

Cloud is download-only. Test progress stays in the test app. A confirmed pull can replace its local progress. Uninstalling it removes its private data. Manual mods use this app's own external files directory under `Mods`. The trial does not request shared-storage access or APK installation permission. Launcher updates and Android backups are disabled.

### Disposable gameplay on a test phone

For a gameplay check with fresh profiles, place an empty file named `wss-playtest-v2.enabled` in the trial's own Android external files directory before launching the trial. The launcher logs `[Playtest] Disposable saves enabled for this trial` on startup. Confirm `[Playtest] Using disposable gameplay saves` in the game process before playing.

With this marker present the game's save manager uses `.sts2-launcher/wss-playtest-v2` inside the trial's private store. This folder is excluded from Cloud discovery. The launcher's Cloud view still describes the downloaded copies. Close the trial, remove only the marker and restart to return to the original trial profiles. The disposable files stay separate and can be reused for another check.

## Implementation

The trial opts into `ANDROID_NATIVE_WSS` and `ISOLATED_LAUNCHER`. Both interactive sign-in and later Steam sessions use the same launcher configuration factory. An HTTPS directory lookup takes WebSocket endpoints first and keeps the TCP list for fallback. When needed, a separate lookup uses the existing TCP directory code. The Android bridge runs OkHttp on its own workers and moves bounded batches of binary messages through Godot's frame dispatcher.

When a WebSocket cannot open, the connection tries the SteamKit2 encrypted TCP transport before raising a connected callback. Cancellation and failures after opening never replay messages on a new transport. Credential errors, Steam Guard and session recovery remain the responsibility of the existing launcher. The test does not switch to TCP just because Steam rejects authentication.

The launcher blocks automatic pushes and explicit writes. A second check at the Cloud request boundary allows only enumeration and file downloads. The default build continues to support two-way sync.

In test.2 each logical Steam connection keeps its own login ID across reconnects. Idle teardown enters the draining state before logging off. Installed-version verification runs on a worker and sends only the newest scan result back to the Godot thread.

## ModConfig and SpeedX in test.8

On the Fold8, the original Workshop files for ModConfig 0.2.4 and SpeedX 0.11.12 now initialize on public-beta build 27301894. The APK contains no Workshop DLLs. The launcher leaves installed mods unchanged.

The Android Mono compiler reached two loop headers before it saw the branches supplying their integer values. The trial allocates the missing incoming stack slot only when the module ID, method, code size, offset, local and instruction sequence match. It also skips a virtual call optimization that assumed a receiver typed as `System.Object` was the concrete target in those two modules. Other module IDs use the original compiler paths. A new Workshop build needs a fresh compatibility check.

To reproduce the check, enable disposable gameplay and try ModConfig alone, then both items. On the Fold8 the six-mod test also loaded Mod Launch Manager first, Stats the Spire, The Fool and BaseLib. All six reported zero initialization errors. In **Settings → Mods**, SpeedX registered 41 entries and its panel collapsed and reopened by touch. In the first Ironclad encounter SpeedX selected the sole target, ended two turns and collected a reward. This check covers single-player combat only.

## Sign-in and mod startup in test.7

The Android sign-in form stays active while you type, including across the startup animation. To check the old timeout, leave the form open for more than three minutes and then submit it. A submission can be consumed once and expires after a minute. Cancelling or reopening the form discards any pending submission.

The game process gets a writable settings folder in the app's private no-backup directory. Stats the Spire can create its configuration there. For the tested Mod Launch Manager revision, the launcher keeps its own mod selection when the game window is already ready and the desktop picker would wait indefinitely. To verify this, put the manager first and check that the other enabled items also initialize.

Home and Mods flag DLL initialization failures even if the game labels a package loaded. On Mods, a tap changes the selection once and a swipe scrolls the list. Both views use the same switch icons.

### Issue #53 on the Fold8

In test.7 on public-beta build 27301894, Mod Launch Manager loaded first. Stats the Spire, The Fool and BaseLib then initialized and the game reached character selection. Stats the Spire still warned about some relic and power hooks. Adding both items below left the other four loaded, but Android Mono raised `InvalidProgramException` while initializing each of these DLLs.

| Workshop item | Manifest | Method and failing instruction |
| --- | --- | --- |
| [ModConfig](https://steamcommunity.com/sharedfiles/filedetails/?id=3747557003) | `7890318938224786834` | `ModConfig.Parsing.FlexibleParser.ParseDetailedEmitter` at `IL_006b: stloc 12` |
| [SpeedX](https://steamcommunity.com/sharedfiles/filedetails/?id=3747557357) | `3604477950501474011` | `SpeedX.Management.ManagerReceiver.RecordBasicRequester` at `IL_008e: stloc 8` |

The game reported `MOD_ERROR.ASSEMBLY_LOAD` for both in test.7. The table identifies the exact revisions retested in test.8.

## Keyboard checks in test.6

On the Steam sign-in form, switch between the username and password fields with the keyboard open. A field that is already visible should stay put. On a short screen the form can scroll just enough to reveal the focused field. Dismiss the keyboard and check that the bottom of the form is still reachable.

For a Steam Guard code prompt, check that the launcher header stays in place and the code field stays above the keyboard. The launcher scrolls the form within its existing frame. Closing the keyboard removes the extra scroll space.

## Workshop and mod diagnostics since test.5

The launcher can accept a Latest item described as ApprovedSnapshot when both Steam responses agree on the game, item, update time and exact nonzero depot manifest. If the second response omits author snapshots, the first response must either have no snapshots or explicitly list the current manifest and select it for the requested branch. A conflicting history or an unconfirmed historical manifest still blocks preparation.

With disposable gameplay enabled, the trial logs each Workshop item's ID in load order and the game's resulting state and error count. Where the game reports an initializer exception through its error logger, the trial records exception types and method names under `[Playtest]`. It omits message text, method arguments and file paths. The regular launcher has no trial logger.

To isolate an initialization failure, use the same game branch for each run. Start with ModConfig, then add SpeedX, which requires ModConfig. Try StatstheSpire separately before combining the three. For Mod Launch Manager, compare the Workshop IDs before and after the requested restart with the set selected in the launcher.

## Mod compatibility in test.4

The trial stages the selected game's managed Vortice and SharpGen libraries alongside the other game assemblies. This allows Hextech Runes to resolve DXGI types while installing its hand-size patch. No Windows graphics libraries are bundled in the APK.

On Android Mono, BaseLib 3.4.10 can count characters before the game has initialized its model database. The trial defers the original `ScrollCharSelectPatch` processor until game startup completes, then checks its prefix and postfix on the character selection screen. Other BaseLib versions follow their original initialization path. The trial leaves Workshop files unchanged.

For a disposable modded session, check the `[Mods]` messages for deferral and verification. With Hextech Runes active, the `[Playtest]` diagnostics also report the loaded DXGI version and installed hand hooks. The desktop checks use the matching desktop Harmony package. APK verification compares the Android Harmony and MonoMod files against the pinned launcher runtime.

## Build and verification

Run `tools/LauncherWssTest/build.sh` on Linux x86-64 with Python 3.12+, curl, tar, Git, a C11 compiler (`cc`), JDK 21, the .NET 10 SDK and Android SDK 35 with build tools 35.0.0. Set `ANDROID_HOME` to that SDK.

For a fresh native build, put CMake 3.31.6 and Ninja on `PATH` and install Android NDK r28b in `$ANDROID_HOME/ndk/28.1.13356709` or set `ANDROID_NDK_ROOT` to its directory. The reference toolchain uses Python 3.12.10 and the `ninja==1.11.1.3` Python package. Python 3.12.16 produced a byte-identical library in the Fold8 test.

Use the [Linux build instructions](../../docs/development.md#linux-arm64-candidate) to install the pinned build tools. The script verifies the .NET 9.0.7 source and base Android patch, applies the shared Workshop patch, checks the resulting source tree and verifies the stripped ARM64 library against its expected SHA-256. It rechecks the native module and instruction matching rules on every build, including when using the cached library in `tmp/android-mono/linux-arm64`.

The script verifies the public runtime and SteamKit2 source, builds the full client, runs offline tests and lint, applies the normal crypto patches and checks the final APK. It uses Gradle's local test key in an isolated Android user directory and a non-debuggable release variant. APKs and checksums go in `artifacts/launcher-wss`. The script never selects or installs onto a device.
