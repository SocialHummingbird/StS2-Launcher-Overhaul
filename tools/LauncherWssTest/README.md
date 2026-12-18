# StS2 Launcher WSS

This is a separate ARM64 build of the full launcher. It uses the v0.2.452 Godot and Mono runtime and compiles the managed and Android launcher sources from this checkout. Both builds share the Android transport and mod fixes. Only this trial restricts Steam Cloud to downloads.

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

For Workshop, the trial accepts a Latest item described as ApprovedSnapshot by the second Steam response only for a matching game, item, timestamp and exact nonzero depot manifest with no author snapshots. Other label mismatches still block preparation.

## Mod compatibility in test.4

The trial stages the selected game's managed Vortice and SharpGen libraries alongside the other game assemblies. This allows Hextech Runes to resolve DXGI types while installing its hand-size patch. No Windows graphics libraries are bundled in the APK.

On Android Mono, BaseLib 3.4.10 can count characters before the game has initialized its model database. The trial defers the original `ScrollCharSelectPatch` processor until game startup completes, then checks its prefix and postfix on the character selection screen. Other BaseLib versions follow their original initialization path. The trial leaves Workshop files unchanged.

For a disposable modded session, check the `[Mods]` messages for deferral and verification. With Hextech Runes active, the `[Playtest]` diagnostics also report the loaded DXGI version and installed hand hooks. The desktop checks use the matching desktop Harmony package. APK verification compares the Android Harmony and MonoMod files against the pinned launcher runtime.

## Build and verification

Run `tools/LauncherWssTest/build.sh` from this checkout with Python 3.12+, curl, tar, JDK 21, the .NET 10 SDK and Android SDK 35 with build tools 35.0.0. Set `ANDROID_HOME` to that SDK. The script verifies hashes of the public runtime and SteamKit2 source, builds the full client, runs offline tests and lint, applies the normal crypto patches and checks the final APK. It uses Gradle's local test key in an isolated Android user directory and a non-debuggable release variant. APKs and checksums go in `artifacts/launcher-wss`. The script never selects or installs onto a device.
