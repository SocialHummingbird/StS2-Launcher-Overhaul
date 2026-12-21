"""Build and verify the shared Android ARM64 Mono runtime on Linux x86-64."""
from hashlib import file_digest, sha256
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
from tempfile import TemporaryDirectory


root = Path(__file__).resolve().parents[1]
here = root / "patches/mono"
cache = root / "tmp/android-mono/linux-arm64"
recipe = json.loads((here / "runtime.json").read_text())
library = "lib/arm64-v8a/libmonosgen-2.0.so"
metadata = "assets/dotnet_bcl/mono-runtime-build.json"
expected = recipe["linuxArm64Sha256"].lower()


def digest(path):
    with path.open("rb") as file:
        return file_digest(file, "sha256").hexdigest()


def require(condition, message):
    if not condition:
        raise SystemExit(f"Android Mono: {message}")


def run(*args, cwd=None):
    subprocess.run(args, cwd=cwd, check=True)


def prepare_source(work):
    archive = cache / f"{recipe['commit']}.tar.gz"
    if not archive.is_file():
        partial = work / "runtime.tar.gz"
        run("curl", "-fsSL", "--retry", "2", recipe["sourceArchiveUrl"], "-o", partial)
        require(digest(partial) == recipe["sourceArchiveSha256"].lower(), "source download mismatch")
        shutil.copyfile(partial, archive)
    require(digest(archive) == recipe["sourceArchiveSha256"].lower(), "cached source mismatch")
    source = work / "source"
    run(sys.executable, root / "scripts/extract-android-mono-source.py", archive, source,
        f"runtime-{recipe['commit']}")
    run("git", "init", "-q", source)
    run("git", "config", "core.autocrlf", "false", cwd=source)
    run("git", "add", "-f", "--", ".", cwd=source)
    run("git", "apply", "--index", here / "android-net9.patch", cwd=source)
    require(subprocess.check_output(["git", "write-tree"], cwd=source, text=True).strip()
            == recipe["basePatchedSourceTree"], "base source tree mismatch")
    run("git", "apply", "--index", here / "workshop.patch", cwd=source)
    header = source / "src/mono/mono/mini/workshop.h"
    shutil.copyfile(here / "workshop.h", header)
    run("git", "add", "--", header, cwd=source)
    require(subprocess.check_output(["git", "write-tree"], cwd=source, text=True).strip()
            == recipe["patchedSourceTree"], "patched source tree mismatch")

    # Same native version headers as scripts/build-android-mono.ps1 for 9.0.7.
    version, commit = recipe["version"], recipe["commit"]
    obj = source / "artifacts/obj"
    obj.mkdir(parents=True)
    (obj / "_version.h").write_text(f'#define VER_PRODUCTVERSION_STR "{version}+{commit}"\n')
    (obj / "_version.c").write_text(
        f'static char sccsid[] __attribute__((used)) = "@(#)Version {version} @Commit: {commit}";\n')
    (obj / "runtime_version.h").write_text("""#define RuntimeFileMajorVersion 9
#define RuntimeFileMinorVersion 0
#define RuntimeFileBuildVersion 725
#define RuntimeFileRevisionVersion 31616
#define RuntimeProductMajorVersion 9
#define RuntimeProductMinorVersion 0
#define RuntimeProductPatchVersion 7
""")
    return source


def compile_runtime(work):
    sdk = Path(os.environ["ANDROID_HOME"])
    ndk = Path(os.environ.get("ANDROID_NDK_ROOT", sdk / "ndk" / recipe["ndk"]))
    properties = ndk / "source.properties"
    require(properties.is_file() and f"Pkg.Revision = {recipe['ndk']}" in properties.read_text().splitlines(),
            f"set ANDROID_NDK_ROOT to Android NDK {recipe['ndk']}")
    require(subprocess.check_output(["cmake", "--version"], text=True).splitlines()[0]
            == f"cmake version {recipe['cmake']['version']}", "use CMake 3.31.6")
    require(subprocess.check_output(["ninja", "--version"], text=True).strip()
            == "1.11.1.git.kitware.jobserver-1", "install the pinned Ninja wheel")
    source = prepare_source(work)
    build = work / "build"
    # The NDK and the checkout may be installed in directories containing spaces.
    (work / "ndk").symlink_to(ndk.resolve(), target_is_directory=True)
    ndk = work / "ndk"
    llvm = ndk / "toolchains/llvm/prebuilt/linux-x86_64/bin"
    flags = (f"{recipe['cFlags']} {recipe['arm64Flags']} "
             f"-ffile-prefix-map={source}=/src/dotnet-runtime -ffile-prefix-map={work}=/build/mono")
    run("cmake", "-S", source / "src/mono", "-B", build, "-G", "Ninja",
        f"-DCMAKE_TOOLCHAIN_FILE={ndk}/build/cmake/android.toolchain.cmake",
        f"-DANDROID_NDK={ndk}", "-DANDROID_ABI=arm64-v8a", "-DANDROID_SUPPORT_FLEXIBLE_PAGE_SIZES=ON",
        "-DCLR_CMAKE_HOST_ARCH=arm64", "-DMONO_COMPONENTS_RID=android-arm64",
        f"-DCMAKE_C_FLAGS={flags}", f"-DCMAKE_CXX_FLAGS={flags}",
        f"-DPython3_EXECUTABLE={sys.executable}", *recipe["cmakeArguments"])
    run("cmake", "--build", build, "--target", "monosgen-shared", "--parallel", "8")
    output = work / "libmonosgen-2.0.so"
    run(llvm / "llvm-strip", "--strip-unneeded", "-o", output, build / "mono/mini" / output.name)
    require(digest(output) == expected, f"unexpected runtime output {digest(output)}")
    return output


def runtime_info(base):
    """Derive the new runtime manifest from the independently pinned base APK."""
    info = json.loads(base)
    require(info["commit"] == recipe["commit"] and info["patchedSourceTree"] == recipe["basePatchedSourceTree"],
            "incompatible base runtime")
    for filename, field in (("workshop.patch", "workshopPatchSha256"), ("workshop.h", "workshopHeaderSha256")):
        require(digest(here / filename) == recipe[field].lower(), f"{filename} differs from the pinned recipe")
        info[field] = recipe[field]
    require(digest(here / "android-net9.patch") == info["patchSha256"].lower(), "base patch mismatch")
    info.update(buildId=f"{recipe['commit']}-android-{expected[:16]}",
                patchedSourceTree=recipe["patchedSourceTree"], recipeSha256=digest(here / "runtime.json").upper(),
                buildScriptSha256=digest(Path(__file__)).upper(),
                extractorSha256=digest(root / "scripts/extract-android-mono-source.py").upper(),
                libraries={"arm64-v8a": recipe["linuxArm64Sha256"]})
    info["flags"]["arm64-v8a"].append("ANDROID_SUPPORT_FLEXIBLE_PAGE_SIZES=ON")
    return info


def verify_apk(apk, baseline):
    require(sha256(apk.read(library)).hexdigest() == expected, "unexpected packaged Mono library")
    require(json.loads(apk.read(metadata)) == runtime_info(baseline.read(metadata)),
            "packaged Mono provenance mismatch")


def stage_runtime(stage):
    info = runtime_info((stage / metadata).read_bytes())
    require(digest(stage / "assets/dotnet_bcl/System.Private.CoreLib.dll") == recipe["coreLibSha256"].lower(),
            "incompatible CoreLib")
    cache.mkdir(parents=True, exist_ok=True)
    binary = cache / f"{expected}.so"
    with TemporaryDirectory(prefix="sts2-mono-") as tmp:
        work = Path(tmp)
        run("cc", "-std=c11", "-Wall", "-Wextra", "-Werror", here / "check.c", "-o", work / "check")
        run(work / "check")
        if not binary.is_file():
            shutil.copyfile(compile_runtime(work), binary)
    require(digest(binary) == expected, "cached runtime mismatch")
    shutil.copyfile(binary, stage / library)
    (stage / metadata).write_text(json.dumps(info, indent=2) + "\n")
    print("Verified and staged the Android ARM64 Mono runtime.")
