#!/usr/bin/env bash
# Builds and runs the checks on Ad Aspera's RealLift, outside the game: ships flown over the game's own Venus by the game's own ship step.
# Usage: GAME="/path/to/Ostranauts" ./tools/lift-tests.sh   (after ./build.sh)
set -euo pipefail
cd "$(dirname "$0")/.."
: "${GAME:?Set GAME to your Ostranauts install folder}"
CSC="${CSC:-$(ls -d "$(dirname "$(readlink -f "$(command -v dotnet)")")"/sdk/*/Roslyn/bincore/csc.dll | tail -1)}"
L=/usr/lib/mono/4.5
M="$GAME/Ostranauts_Data/Managed"
B="$GAME/BepInEx/core"
T="out/lift-tests/$(printf %s "$GAME" | md5sum | cut -c1-8)"
rm -rf "$T"
mkdir -p "$T"
refs=()
for f in "$M"/*.dll; do case "$(basename "$f")" in Mono.*.dll) ;; *) refs+=("-r:$f") ;; esac; done
dotnet "$CSC" -nologo -nostdlib -noconfig -target:exe -main:LiftTests -optimize+ -langversion:7.3 -nowarn:0618 -out:"$T/lift-tests.exe" \
  "${refs[@]}" -r:"$B/BepInEx.dll" -r:"$B/0Harmony.dll" AdAspera/Tests/LiftTests.cs AdAspera/AdAspera.cs AdAspera/Torch/*.cs AdAspera/Torch/Game/*.cs
dotnet "$CSC" -nologo -nostdlib -noconfig -target:exe -optimize+ -langversion:7.3 -out:"$T/no-engine.exe" \
  -r:$L/mscorlib.dll -r:$L/System.dll -r:$L/System.Core.dll -r:"$B/Mono.Cecil.dll" Torchship/Tests/NoEngine.cs
cp "$B"/*.dll "$T"/
for f in "$M"/*.dll; do
  case "$(basename "$f")" in mscorlib.dll|System.dll|System.*.dll|Mono.*.dll) ;; *) cp --update=none "$f" "$T"/ ;; esac
done
# A copy, never the game's own file.
mono "$T/no-engine.exe" "$T/UnityEngine.CoreModule.dll"
# Mono grumbles about each Unity routine there is no engine to answer.
rc=0
mono "$T/lift-tests.exe" "$GAME/Ostranauts_Data/StreamingAssets/data" > "$T/lift.log" 2> "$T/noise.log" || rc=$?
grep -aE '^[A-Z]|^ +(ok|FAIL)|FAILED|all good' "$T/lift.log" | grep -avE '^(Your mono|The out of sync|When you update|Do not report|If you see)' || true
[ $rc = 0 ] || grep -aA12 "Unhandled" "$T/noise.log" || true
exit $rc
