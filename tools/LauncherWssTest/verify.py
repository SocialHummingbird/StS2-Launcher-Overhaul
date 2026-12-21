"""Verify the signed trial APK before making it available for installation."""
from hashlib import sha256
from pathlib import Path
import re
import subprocess
import sys
from zipfile import ZipFile

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "scripts"))
import android_mono as mono

apk = Path(sys.argv[1])
tools = Path(sys.argv[2])
here = Path(__file__).resolve().parent
package = "com.sts2launcher.overhaul.wsstrial"


def require(condition, message):
    if not condition:
        raise SystemExit("APK verification failed: " + message)


def aapt(*args):
    return subprocess.check_output([tools / "aapt", "dump", *args], text=True)


subprocess.run([tools / "apksigner", "verify", apk], check=True)
badging = aapt("badging", apk)
manifest = aapt("xmltree", apk, "AndroidManifest.xml")
require(f"package: name='{package}' " in badging, "wrong package")
require("versionCode='453108' versionName='0.2.453-wss-test.8'" in badging, "wrong trial revision")
require("application-label:'StS2 Launcher WSS'" in badging, "wrong app name")
require("launchable-activity: name='com.game.sts2launcher.LauncherActivity'" in badging, "wrong entry activity")
require("native-code: 'arm64-v8a'" in badging, "wrong ABI")
require("sharedUserId" not in manifest and "application-debuggable" not in badging, "shared UID or debuggable")
require(re.search(r"android:allowBackup.*0x0$", manifest, re.M), "backups enabled")
authorities = re.findall(r'android:authorities[^=]*="([^"]+)"', manifest)
require(package + ".fileprovider" in authorities and all(x.startswith(package + ".") for x in authorities),
        "provider outside test package")
permissions = set(re.findall(r"uses-permission[^:]*: name='([^']+)'", badging))
require(permissions == {"android.permission." + name for name in
        ["INTERNET", "ACCESS_NETWORK_STATE", "ACCESS_WIFI_STATE", "CHANGE_WIFI_MULTICAST_STATE"]},
        "unexpected permissions")
with ZipFile(apk) as z, ZipFile(here.parents[1] / "tmp/godot-wss/release.apk") as reference:
    mono.verify_apk(z, reference)
    for name in reference.namelist():
        if name == mono.library:
            continue  # Verified against the shared native build above.
        if name.startswith(("lib/arm64-v8a/", "assets/dotnet_bcl/MonoMod.")) or name in (
                "assets/bootstrap.pck", "assets/dotnet_bcl/0Harmony.dll",
                "assets/dotnet_bcl/GodotSharp.dll", "assets/dotnet_bcl/System.Private.CoreLib.dll"):
            require(z.read(name) == reference.read(name), f"runtime mismatch in {name}")
    for name in ["STS2Mobile.dll", "SteamKit2.dll"]:
        path = "assets/dotnet_bcl/" + name
        require(z.read(path) == (here / ".stage" / path).read_bytes(), f"unstaged {name}")
    launcher = z.read("assets/dotnet_bcl/STS2Mobile.dll")
    require(not any(name in launcher for name in (b"FoldFixture", b"PathTrial", b"ShapeProbe", b"StackTrial")),
            "temporary device diagnostics in launcher")
    kit = z.read("assets/dotnet_bcl/SteamKit2.dll")
    require(all(name in launcher for name in [b"GodotSocketClient", b"AndroidWssDirectory",
        b"CreateStandaloneLauncher", b"LauncherController", b"SaveSyncService", b"SteamAuth",
        b"SteamWorkshop", b"LaunchPressed", b"get_CloudReadOnly", b"AppendTransportStatus",
        b"CheckCloudMethod", b"LauncherBranchScan", b"TrialGameplayStore", b"SameCurrentDepot",
        b"set_LoginID", b"BaseLibCharacterSelect", b"TraceModHooks", b"TrialModTrace", b"ObserveError"]), "missing launcher feature")
    require(not any(n.lower().startswith(("assets/dotnet_bcl/vortice.", "assets/dotnet_bcl/sharpgen."))
                    for n in z.namelist()), "graphics bindings must come from the selected game")
    require(b"ProbePolicy" not in kit and b"NativeSocketClient" in kit and b"EnvelopeEncryptedConnection" in kit,
            "wrong SteamKit transport")
    require("This test build cannot change Steam Cloud saves.".encode("utf-16-le") in launcher,
            "missing read-only Cloud policy")
    require("/storage/emulated/0/StS2Launcher".encode("utf-16-le") not in launcher, "shared manual-mod path")
    require(any(b"com/game/sts2launcher/SteamWebSocketBridge;" in z.read(n)
                for n in z.namelist() if n.endswith(".dex")), "native bridge absent")
print("Verified signed, non-debuggable ARM64 full launcher, isolated package and Cloud guard.")
print(package, sha256(apk.read_bytes()).hexdigest())
