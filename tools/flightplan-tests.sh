#!/usr/bin/env bash
# Builds and runs the checks of Torchship's nav modules that fly, Flight Plan, Cruise and Approach (the first two a mod of their own until 0.29.0), outside the game. First its step timing, written plans and look ahead (no game needed). Then,
# with GAME set and after ./build.sh, the same plan flown in play and through a skip by the game's own ship step with Ad
# Aspera's orbit work, every hook fitted to the game's routines, and the module made from the game's own data; and Cruise flown
# over the game's own Venus by the game's own ship step, lift and drag and Ship.Maneuver, with Ad Aspera's air.
# Usage: [GAME="/path/to/Ostranauts"] ./tools/flightplan-tests.sh
set -euo pipefail
cd "$(dirname "$0")/.."
CSC="${CSC:-$(ls -d "$(dirname "$(readlink -f "$(command -v dotnet)")")"/sdk/*/Roslyn/bincore/csc.dll | tail -1)}"
L=/usr/lib/mono/4.5
mkdir -p out
dotnet "$CSC" -nologo -nostdlib -noconfig -target:exe -optimize+ -langversion:7.3 -out:out/flightplan-tests.exe \
  -r:$L/mscorlib.dll -r:$L/System.dll -r:$L/System.Core.dll Torchship/Torch/PlanModel.cs Torchship/Torch/CruiseModel.cs Torchship/Torch/CruiseTrim.cs Torchship/Tests/PlanTests.cs
dotnet "$CSC" -nologo -nostdlib -noconfig -target:exe -optimize+ -langversion:7.3 -nowarn:0649 -out:out/arrive-sums.exe \
  -r:$L/mscorlib.dll -r:$L/System.dll -r:$L/System.Core.dll Torchship/Torch/ArriveModel.cs Torchship/Torch/CruiseModel.cs Torchship/Torch/PlanModel.cs Torchship/Tests/ArriveSums.cs
[ -n "${GAME:-}" ] || { mono out/flightplan-tests.exe; mono out/arrive-sums.exe; exit 0; }
mono out/flightplan-tests.exe > out/flightplan-tests.log &     # at the same time as the rest
first=$!
mono out/arrive-sums.exe > out/arrive-sums.log &
second=$!
M="$GAME/Ostranauts_Data/Managed"
B="$GAME/BepInEx/core"
T="out/flightplan-tests/$(printf %s "$GAME" | md5sum | cut -c1-8)"
rm -rf "$T"
mkdir -p "$T"
refs=()
for f in "$M"/*.dll; do case "$(basename "$f")" in Mono.*.dll) ;; *) refs+=("-r:$f") ;; esac; done
dotnet "$CSC" -nologo -nostdlib -noconfig -target:exe -main:SkipTests -optimize+ -langversion:7.3 -nowarn:0618 -out:"$T/skip-tests.exe" \
  "${refs[@]}" -r:"$B/BepInEx.dll" -r:"$B/0Harmony.dll" -r:out/AdAspera.dll \
  Torchship/Tests/SkipTests.cs Torchship/Torchship.cs Torchship/Torch/*.cs Torchship/Torch/Game/*.cs
res=()
for f in Torchship/res/ItmNavMod*; do res+=("-res:$f,$(basename "$f")"); done
dotnet "$CSC" -nologo -nostdlib -noconfig -target:exe -main:CruiseTests -optimize+ -langversion:7.3 -nowarn:0618 -out:"$T/cruise-tests.exe" \
  "${refs[@]}" "${res[@]}" -r:"$B/BepInEx.dll" -r:"$B/0Harmony.dll" -r:out/AdAspera.dll \
  Torchship/Tests/CruiseTests.cs Torchship/Tests/ArriveTests.cs Torchship/Torchship.cs Torchship/Torch/*.cs Torchship/Torch/Game/*.cs
dotnet "$CSC" -nologo -nostdlib -noconfig -target:exe -optimize+ -langversion:7.3 -out:"$T/no-engine.exe" \
  -r:$L/mscorlib.dll -r:$L/System.dll -r:$L/System.Core.dll -r:"$B/Mono.Cecil.dll" Torchship/Tests/NoEngine.cs
cp out/AdAspera.dll "$B"/*.dll "$T"/
for f in "$M"/*.dll; do
  case "$(basename "$f")" in mscorlib.dll|System.dll|System.*.dll|Mono.*.dll) ;; *) cp --update=none "$f" "$T"/ ;; esac
done
# Copies, never the game's own files.
mono "$T/no-engine.exe" "$T/UnityEngine.CoreModule.dll"
mono "$T/no-engine.exe" "$T/Unity.TextMeshPro.dll"
DATA="$GAME/Ostranauts_Data/StreamingAssets/data"
# Mono grumbles about each Unity routine there is no engine to answer. Each part of Cruise's flying is a run of its own, all at once.
# Then each again with Ad Aspera's RealLift on; "lift" and "trim" switch it on and off themselves.
parts=(places keys holding clocks changing weak jets wings company go saved)
for p in "${parts[@]}"; do parts+=("$p-lift"); done
parts+=(lift trim arrive arrivelets arriveboard)
for p in "${parts[@]}"; do
  ( rc=0; mono "$T/cruise-tests.exe" "$DATA" ${p/-/ } > "$T/cruise-$p.log" 2> "$T/cruise-$p.noise" || rc=$?; echo $rc > "$T/cruise-$p.exit" ) &
done
bad=0
wait $first || bad=1
cat out/flightplan-tests.log
wait $second || bad=1
cat out/arrive-sums.log
mono "$T/skip-tests.exe" "$DATA" 2> "$T/noise.log" || { bad=1; grep -A12 "Unhandled" "$T/noise.log" || true; }
wait
echo
echo "Cruise"
for p in "${parts[@]}"; do
  case "$p" in *-lift) echo "With RealLift on: ${p%-lift}" ;; esac
  grep -aE '^[A-Z]|^ +(ok|FAIL|panel)|FAILED|all good' "$T/cruise-$p.log" | grep -avE '^(Your mono|The out of sync|When you update|Do not report|If you see)' | if [ "$p" = places ]; then cat; else sed -n '/a full console takes no more/,$p' | sed 1d; fi
  [ "$(cat "$T/cruise-$p.exit")" = 0 ] || { bad=1; grep -aA12 "Unhandled" "$T/cruise-$p.noise" || true; }
done
exit $bad
