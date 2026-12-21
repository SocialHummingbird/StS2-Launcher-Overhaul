"""Use public, pinned launcher inputs. Never read anything from an Android device."""
from hashlib import sha256
from pathlib import Path
import shutil
import subprocess
import sys
from zipfile import ZipFile, ZIP_DEFLATED

from android_mono import stage_runtime

here = Path(__file__).resolve().parent
root = here.parent
cache = root / "tmp/godot-wss"
stage = root / ("tools/LauncherWssTest/.stage" if sys.argv[1:] == ["--trial"] else "tmp/android-runtime")
cache.mkdir(exist_ok=True, parents=True)
stage.mkdir(exist_ok=True)

def artifact(name, url, expected):
    path = cache / name
    if not path.is_file():
        subprocess.run(["curl", "-fsSL", "--retry", "2", url, "-o", path], check=True)
    if sha256(path.read_bytes()).hexdigest() != expected:
        raise RuntimeError(f"Unexpected checksum for {name}")
    return path

apk = artifact("release.apk",
    "https://github.com/SocialHummingbird/StS2-Launcher-Overhaul/releases/download/v0.2.452/StS2Launcher-v0.2.452-arm64-v8a.apk",
    "14aa4ab5bb5cbd6d8f42c412b940acbe36084a88949be9c435a55e5a01132542")
aar = artifact("godot.aar",
    "https://repo.maven.apache.org/maven2/org/godotengine/godot/4.5.1.stable/godot-4.5.1.stable.aar",
    "84b292c05930ceb601b691b606d350f8ddd041783b514246e95e47ee6efabab6")
subprocess.run([sys.executable, str(root / "scripts/stage-android-steamkit.py")], check=True)
# Never mix Maven's stock native engine with the custom Mono host.
with ZipFile(aar) as src, ZipFile(stage / "godot.aar", "w", ZIP_DEFLATED) as dest:
    for name in src.namelist():
        if not name.startswith("jni/"):
            dest.writestr(name, src.read(name))
for directory in ("assets", "lib"):
    target = stage / directory
    if target.exists():
        shutil.rmtree(target)
with ZipFile(apk) as src:
    for name in src.namelist():
        if name == "assets/bootstrap.pck" or name.startswith(("assets/dotnet_bcl/", "lib/arm64-v8a/")):
            src.extract(name, stage)
for name in ("STS2Mobile.dll", "SteamKit2.dll"):
    (stage / "assets/dotnet_bcl" / name).unlink()
stage_runtime(stage)
print("Staged the verified v0.2.452 base with updated Mono and SteamKit2 3.4.0 source.")
