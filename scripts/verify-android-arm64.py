"""Check the production package and compare the bundled runtime with the pinned APK."""
from pathlib import Path
import re
import subprocess
import sys
from zipfile import ZipFile

import android_mono

apk, tools = map(Path, sys.argv[1:3])
version, code = sys.argv[3:]
reference = Path("tmp/godot-wss/release.apk")
package = "com.sts2launcher.overhaul.fork.local"


def require(ok, message):
    if not ok:
        raise SystemExit("Release verification failed: " + message)


def badging(path):
    return subprocess.check_output([tools / "aapt", "dump", "badging", path], text=True)


def permissions(info):
    return set(re.findall(r"^uses-permission.*$", info, re.M))


info = badging(apk)
require(f"package: name='{package}' versionCode='{code}' versionName='{version}' " in info,
        "wrong package or version")
require("native-code: 'arm64-v8a'\n" in info and "sdkVersion:'24'" in info, "wrong ABI or minimum SDK")
require("application-label:'StS2 Launcher'" in info and "application-debuggable" not in info,
        "wrong branding or debug build")
require("launchable-activity: name='com.game.sts2launcher.LauncherActivity'" in info, "wrong entry point")
require(permissions(info) == permissions(badging(reference)), "Android permissions changed")
with ZipFile(apk) as z, ZipFile(reference) as baseline:
    def bundled(archive):
        return {n for n in archive.namelist() if n.startswith(("lib/", "assets/dotnet_bcl/"))}

    require(bundled(z) == bundled(baseline), "runtime file list changed")
    android_mono.verify_apk(z, baseline)
    for name in bundled(z) | {"assets/bootstrap.pck"}:
        if name in (android_mono.library, android_mono.metadata):
            continue  # Verified against the source recipe above.
        if name in {"assets/dotnet_bcl/STS2Mobile.dll", "assets/dotnet_bcl/SteamKit2.dll"}:
            expected = (Path("android") / name).read_bytes()
        else:
            expected = baseline.read(name)
        require(z.read(name) == expected, f"unexpected bytes in {name}")

    launcher = z.read("assets/dotnet_bcl/STS2Mobile.dll")
    kit = z.read("assets/dotnet_bcl/SteamKit2.dll")
    dex = b"".join(z.read(n) for n in z.namelist() if n.endswith(".dex"))
    for feature in (b"GodotSocketClient", b"AndroidWssDirectory", b"LauncherBranchScan",
                    b"SameCurrentDepot", b"set_LoginID", b"BaseLibCharacterSelect", b"ManagerStartup",
                    b"ResumeSelection", b"PollSteamLoginCredentialResult"):
        require(feature in launcher, f"missing {feature!r}")
    for feature in (b"NativeSocketClient", b"EnvelopeEncryptedConnection"):
        require(feature in kit, f"missing {feature!r}")
    for feature in (b"AndroidLauncherUpdater;", b"SteamWebSocketBridge;", b"GameProcessHome;",
                    b"SteamLoginKeyboard;", b"SteamLoginHandoff;"):
        require(feature in dex, f"missing {feature!r}")
    for hook in (b"TrialGameplayStore", b"TrialModTrace", b"TraceModHooks", b"FoldFixture",
                 b"_nativeCredentialPollsRemaining", b"DownloadValidationRunner",
                 b"CloudUploadValidation", b"CloudOwnedCleanup", b"CloudPreservedFile",
                 b"BridgeCryptoValidation", b"ValidationStag", b"ValidationDataRoot"):
        require(hook not in launcher, f"managed test hook {hook!r}")
    for hook in (b"DownloadValidationHttpDiagnostics", b"configureDownloadValidationHttp",
                 b"replayDownloadValidationResource", b"com.sts2launcher.overhaul.wsstrial"):
        require(hook not in dex, f"Java test hook {hook!r}")
print("Verified production ARM64 package, permissions, updater, Steam transport and runtime.")
