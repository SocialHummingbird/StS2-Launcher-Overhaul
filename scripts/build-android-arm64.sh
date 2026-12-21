#!/usr/bin/env bash
# Build a production ARM64 APK in a clean checkout without access to signing keys.
set -euo pipefail
cd "$(dirname "$0")/.."
version="${1:?Pass the version name}"
code="${2:?Pass the version code}"
[[ "$version" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ && "$code" =~ ^[1-9][0-9]+$ ]]
tools="${ANDROID_HOME:?Set ANDROID_HOME}/build-tools/35.0.0"
bcl=android/assets/dotnet_bcl
references=upstream/godot-export/.godot/mono/publish/arm64
if [[ -e android/libs/release || -e android/assets || -e "$references" ]]; then
    echo 'Use a clean checkout. Refusing to replace existing runtime inputs.' >&2
    exit 1
fi
python3 -B scripts/stage-android-runtime.py
mkdir -p android/libs/release "$references"
cp -a tmp/android-runtime/assets android/
cp -a tmp/android-runtime/lib/arm64-v8a android/libs/release/
cp tmp/android-runtime/godot.aar android/libs/release/godot-lib.template_release.aar
cp "$bcl"/{0Harmony,GodotSharp,sts2}.dll "$references/"
dotnet publish src/STS2Mobile/STS2Mobile.csproj -c Release -p:AndroidNativeWss=true
cp src/STS2Mobile/bin/Release/net9.0/publish/{STS2Mobile,SteamKit2,protobuf-net,protobuf-net.Core,System.IO.Hashing,ZstdSharp}.dll "$bcl/"
dotnet build tools/SteamKitAndroidPatch -c Release
dotnet tools/SteamKitAndroidPatch/bin/Release/net9.0/SteamKitAndroidPatch.dll \
    "$bcl/SteamKit2.dll" "$bcl/STS2Mobile.dll"
./android/gradlew -p android assembleMonoRelease --console=plain --max-workers=4 \
    -Pperform_signing=false -Pperform_zipalign=true -PdoNotStrip=true \
    "-Pexport_version_name=$version" "-Pexport_version_code=$code" \
    -Pexport_package_name=com.sts2launcher.overhaul.fork.local -Pexport_enabled_abis=arm64-v8a
apk="android/build/outputs/apk/mono/release/StS2Launcher-v$version.apk"
"$tools/zipalign" -c -P 16 4 "$apk"
pwsh -NoProfile -File scripts/verify-android-apk.ps1 -ApkPath "$apk" -Abi arm64-v8a
python3 -B scripts/verify-android-arm64.py "$apk" "$tools" "$version" "$code"
# Check the compiled Cloud policy without starting the game or contacting Steam.
pwsh -NoProfile -Command '
    $ErrorActionPreference = "Stop"
    Add-Type -Path tools/SteamKitAndroidPatch/bin/Release/net9.0/Mono.Cecil.dll
    $assembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly("android/assets/dotnet_bcl/STS2Mobile.dll")
    $type = $assembly.MainModule.GetType("STS2Mobile.Steam.SaveSyncService")
    $getter = $type.Methods | Where-Object Name -eq "get_CloudReadOnly"
    if (($getter.Body.Instructions.OpCode.Name -join " ") -ne "ldc.i4.0 ret") {
        throw "Expected the production Steam Cloud policy."
    }
'
mkdir -p artifacts/android
cp "$apk" artifacts/android/unsigned.apk
