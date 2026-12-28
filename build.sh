#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
name=LinuxUnityMouseCompatibility
version=$(sed -nE 's/^\[BepInPlugin\(.*, "([0-9]+\.[0-9]+\.[0-9]+)"\)\]$/\1/p' "$name/$name.cs")
[[ $version =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]] || { echo 'Check the BepInPlugin version.' >&2; exit 1; }

tmp=$(mktemp -d)
trap 'rm -rf -- "$tmp"' EXIT
out=${1:-BepInEx/plugins}
number=${GITHUB_RUN_NUMBER:-}
attempt=${GITHUB_RUN_ATTEMPT:-1}
if [[ ${1:-} == --package ]]; then
    number=${2:?Usage: build.sh --package BUILD_NUMBER [OUTPUT_DIRECTORY]}
    destination=${3:-Releases/$name/$version}
    out="$tmp/BepInEx/plugins"
fi
if [[ ( -n $number && ! $number =~ ^[1-9][0-9]*$ ) || ! $attempt =~ ^[1-9][0-9]*$ ]]; then
    echo 'Build and attempt numbers must be positive integers.' >&2
    exit 1
fi

# Keep the release version independent of the workflow run and its retries.
commit=${GITHUB_SHA:-$(git -C "$name" rev-parse --verify HEAD 2>/dev/null || echo unknown)}
ref=${GITHUB_REF:-$(git -C "$name" symbolic-ref -q HEAD 2>/dev/null ||
                    git -C "$name" describe --tags --exact-match 2>/dev/null || echo detached)}
[[ $commit == unknown || $commit =~ ^[0-9a-f]{40}$ || $commit =~ ^[0-9a-f]{64}$ ]] || {
    echo 'Expected a full Git commit ID.' >&2
    exit 1
}
info="$version+local"
if [[ -n $number ]]; then
    info="$version+build.$number.attempt.$attempt"
fi
if [[ $commit != unknown ]]; then
    info+=".g${commit:0:8}"
    if [[ -z ${GITHUB_SHA:-} ]] && ! git -C "$name" diff --quiet HEAD; then
        info+=.dirty
    fi
fi
# Double quotes in branch/tag names must be escaped in a C# verbatim string.
cat > "$tmp/BuildInfo.cs" <<EOF
using System.Reflection;
[assembly: AssemblyInformationalVersion("$info")]
[assembly: AssemblyMetadata("BuildNumber", "${number:-local}")]
[assembly: AssemblyMetadata("BuildAttempt", "$attempt")]
[assembly: AssemblyMetadata("GitCommit", "$commit")]
[assembly: AssemblyMetadata("GitRef", @"${ref//\"/\"\"}")]
EOF

refs=(-r:BepInEx/core/BepInEx.dll -r:BepInEx/core/0Harmony.dll)
for dll in mscorlib System System.Core netstandard UnityEngine UnityEngine.CoreModule Unity.InputSystem; do
    refs+=("-r:BalloonPumpSimulator_Data/Managed/$dll.dll")
done
mkdir -p "$out"
mcs -noconfig -nostdlib -langversion:7.2 -target:library -optimize+ "${refs[@]}" \
    -out:"$out/$name.dll" "$name/$name.cs" "$tmp/BuildInfo.cs"
echo "Built $name $info"

if [[ ${1:-} == --package ]]; then
    label="build-$number"
    if [[ $attempt != 1 ]]; then label+="-attempt-$attempt"; fi
    archive="$name-$version-$label-Plugin.zip"
    mkdir -p "$destination"
    if [[ -e $destination/$archive || -e $destination/$archive.sha512 ]]; then
        echo "Build already exists: $destination/$archive. Choose another build number." >&2
        exit 1
    fi
    cp "$name/README.md" "$tmp/Linux Unity Mouse Compatibility.md"
    (
        cd "$tmp"
        zip -q "$archive" "BepInEx/plugins/$name.dll" "Linux Unity Mouse Compatibility.md"
        unzip -t "$archive"
        sha512sum "$archive" > "$archive.sha512"
        sha512sum --check --strict "$archive.sha512"
    )
    mv "$tmp/$archive" "$tmp/$archive.sha512" "$destination/"
    echo "Packaged $destination/$archive and $archive.sha512"
fi
