#!/bin/bash
set -eu
cd "$(dirname "$0")/../.."
root=$PWD
tmp=$(mktemp -d "${TMPDIR:-/tmp/opencode}/mouse-test.XXXXXXXX")
trap 'rm -rf -- "$tmp"' EXIT
plugins=$tmp/BepInEx/plugins
mkdir -p "$plugins" "$tmp/BepInEx/config"
cp -a --reflink=auto BalloonPumpSimulator.x86_64 UnityPlayer.so libdecor*.so* \
    BalloonPumpSimulator_Data libdoorstop.so "Play Modded.sh" "$tmp/"
cp -a BepInEx/core "$tmp/BepInEx/"
cp BepInEx/config/BepInEx.cfg "$tmp/BepInEx/config/"
if [[ ${1:-} == --installed ]]; then
    cp BepInEx/plugins/*.dll "$plugins/"
    cp -a --reflink=auto CustomCharacters "$tmp/"
else
    LinuxUnityMouseCompatibility/build.sh "$plugins"
fi
refs=(-r:BepInEx/core/BepInEx.dll -r:BepInEx/core/0Harmony.dll -r:"$plugins/LinuxUnityMouseCompatibility.dll")
for dll in mscorlib System System.Core netstandard UnityEngine UnityEngine.CoreModule \
           Unity.InputSystem UnityEngine.UI UnityEngine.UIModule; do
    refs+=("-r:BalloonPumpSimulator_Data/Managed/$dll.dll")
done
mcs -noconfig -nostdlib -langversion:7.2 -target:library "${refs[@]}" \
    -out:"$plugins/CheckMouse.dll" LinuxUnityMouseCompatibility/tests/CheckMouse.cs
cd "$tmp"
if ! timeout 100 bash "$root/CharacterTools/tests/quiet-game.sh" "./Play Modded.sh" -batchmode \
    -noaudio -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -logFile "$tmp/player.log" \
    >console.log 2>&1 || ! grep -q '^PASS' result.txt ||
    [[ $(grep -cF 'Loading [Linux Unity Mouse Compatibility ' BepInEx/LogOutput.log) != 1 ]] ||
    grep -qE '^\[Error|Loading \[Mouse Compatibility |Mouse workaround (unavailable|disabled)' BepInEx/LogOutput.log; then
    tail -n 25 console.log player.log BepInEx/LogOutput.log result.txt
    exit 1
fi
grep -E 'Linux Unity Mouse Compatibility|Carousel:' BepInEx/LogOutput.log
cat result.txt
