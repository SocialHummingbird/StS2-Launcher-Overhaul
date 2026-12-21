#!/usr/bin/env bash
# Build only. Never select a phone or modify any existing installation.
set -euo pipefail
umask 077
cd "$(dirname "$0")"
root="$(cd ../.. && pwd)"
export ANDROID_USER_HOME="$root/tmp/launcher-wss/android-user"
mkdir -p "$ANDROID_USER_HOME"
bt="${ANDROID_HOME:?Set ANDROID_HOME}/build-tools/35.0.0"
patcher="$root/tools/SteamKitAndroidPatch"
bcl="$PWD/.stage/assets/dotnet_bcl"
python3 -B "$root/scripts/stage-android-runtime.py" --trial
dotnet build Checks -c Release
dotnet --roll-forward Major Checks/bin/Release/net9.0/STS2Mobile.GameIdentityTests.dll
dotnet build "$patcher" -c Release
cp Launcher/bin/Release/net9.0/{STS2Mobile,SteamKit2}.dll "$bcl/"
patch_assemblies() { dotnet --roll-forward Major "$patcher/bin/Release/net9.0/SteamKitAndroidPatch.dll" "$@"; }
patch_assemblies "$bcl/SteamKit2.dll" "$bcl/STS2Mobile.dll"
"$root/android/gradlew" --console=plain -p "$PWD" --max-workers=6 testMonoReleaseUnitTest lintMonoRelease assembleMonoRelease
apk=build/outputs/apk/mono/release/LauncherWssTest-mono-release.apk
patch_assemblies --verify-apk "$apk"
python3 -B verify.py "$apk" "$bt"
out="$root/artifacts/launcher-wss"
mkdir -p "$out"
name=StS2Launcher-0.2.453-WSS-test.8-arm64.apk
cp "$apk" "$out/$name"
cd "$out"
sha256sum "$name" > "$name.sha256"
