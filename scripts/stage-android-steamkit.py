"""Stage only the verified SteamKit2 source used for Android builds."""
from hashlib import sha256
from pathlib import Path
import shutil
import subprocess
import tarfile
import tempfile

root = Path(__file__).resolve().parents[1]
cache = root / "tmp"
cache.mkdir(exist_ok=True)
archive = cache / "SteamKit-3.4.0.tar.gz"
target = cache / "steamkit-android-3.4.0"
expected = "f0d0da3ce066222aefe5d2f8adf8f274813b2dced7da87106c70f1bd59456219"
url = "https://codeload.github.com/SteamRE/SteamKit/tar.gz/refs/tags/3.4.0"

with tempfile.TemporaryDirectory(dir=cache) as work:
    source = archive if archive.is_file() else Path(work) / archive.name
    if not source.is_file():
        subprocess.run(["curl", "-fsSL", "--retry", "2", url, "-o", str(source)], check=True)
    if sha256(source.read_bytes()).hexdigest() != expected:
        raise RuntimeError("Unexpected SteamKit2 3.4.0 archive checksum")
    if source != archive:
        source.replace(archive)
    prefix = "SteamKit-3.4.0/SteamKit2/SteamKit2/"
    with tarfile.open(archive) as src:
        selected = [item for item in src if item.isfile() and item.name.startswith(prefix)]
        src.extractall(work, members=selected, filter="data")
    staged = Path(work) / prefix
    if not (staged / "Networking/Steam3/WebSocketConnection.cs").is_file():
        raise RuntimeError("Unexpected SteamKit2 source layout")
    if target.exists():
        shutil.rmtree(target)
    staged.replace(target)
print("Verified SteamKit2 3.4.0 Android source.")
