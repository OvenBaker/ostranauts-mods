#!/usr/bin/env bash
# Builds and runs Flight Plan's checks, outside the game. First its step timing, written plans and look ahead (no game needed). Then,
# with GAME set and after ./build.sh, the same plan flown in play and through a skip by the game's own ship step with Ad
# Aspera's orbit work, every hook fitted to the game's routines, the module made from the game's own data, and the Air Data
# module's figures and board against the game's own air, bodies and tests.
# Usage: [GAME="/path/to/Ostranauts"] ./tools/flightplan-tests.sh
set -euo pipefail
cd "$(dirname "$0")/.."
CSC="${CSC:-$(ls -d "$(dirname "$(readlink -f "$(command -v dotnet)")")"/sdk/*/Roslyn/bincore/csc.dll | tail -1)}"
L=/usr/lib/mono/4.5
mkdir -p out
dotnet "$CSC" -nologo -nostdlib -noconfig -target:exe -optimize+ -langversion:7.3 -out:out/flightplan-tests.exe \
  -r:$L/mscorlib.dll -r:$L/System.dll -r:$L/System.Core.dll FlightPlan/Torch/*.cs FlightPlan/Tests/PlanTests.cs
[ -n "${GAME:-}" ] || { mono out/flightplan-tests.exe; exit 0; }
mono out/flightplan-tests.exe > out/flightplan-tests.log &     # at the same time as the rest
first=$!
M="$GAME/Ostranauts_Data/Managed"
B="$GAME/BepInEx/core"
T="out/flightplan-tests/$(printf %s "$GAME" | md5sum | cut -c1-8)"
rm -rf "$T"
mkdir -p "$T"
refs=()
for f in "$M"/*.dll; do case "$(basename "$f")" in Mono.*.dll) ;; *) refs+=("-r:$f") ;; esac; done
dotnet "$CSC" -nologo -nostdlib -noconfig -target:exe -main:SkipTests -optimize+ -langversion:7.3 -nowarn:0618 -out:"$T/skip-tests.exe" \
  "${refs[@]}" -r:"$B/BepInEx.dll" -r:"$B/0Harmony.dll" -r:out/AdAspera.dll -r:out/Torchship.dll \
  FlightPlan/Tests/SkipTests.cs FlightPlan/FlightPlan.cs FlightPlan/Torch/*.cs FlightPlan/Torch/Game/*.cs
res=()
for f in FlightPlan/res/*; do res+=("-res:$f,$(basename "$f")"); done
dotnet "$CSC" -nologo -nostdlib -noconfig -target:exe -main:AirTests -optimize+ -langversion:7.3 -nowarn:0618 -out:"$T/air-tests.exe" \
  "${refs[@]}" "${res[@]}" -r:"$B/BepInEx.dll" -r:"$B/0Harmony.dll" -r:out/AdAspera.dll -r:out/Torchship.dll \
  FlightPlan/Tests/AirTests.cs FlightPlan/FlightPlan.cs FlightPlan/Torch/*.cs FlightPlan/Torch/Game/*.cs
dotnet "$CSC" -nologo -nostdlib -noconfig -target:exe -optimize+ -langversion:7.3 -out:"$T/no-engine.exe" \
  -r:$L/mscorlib.dll -r:$L/System.dll -r:$L/System.Core.dll -r:"$B/Mono.Cecil.dll" Torchship/Tests/NoEngine.cs
cp out/AdAspera.dll out/Torchship.dll "$B"/*.dll "$T"/
for f in "$M"/*.dll; do
  case "$(basename "$f")" in mscorlib.dll|System.dll|System.*.dll|Mono.*.dll) ;; *) cp --update=none "$f" "$T"/ ;; esac
done
# A copy, never the game's own file.
mono "$T/no-engine.exe" "$T/UnityEngine.CoreModule.dll"
bad=0
wait $first || bad=1
cat out/flightplan-tests.log
# Mono grumbles about each Unity routine there is no engine to answer.
mono "$T/skip-tests.exe" "$GAME/Ostranauts_Data/StreamingAssets/data" 2> "$T/noise.log" || { bad=1; grep -A12 "Unhandled" "$T/noise.log" || true; }
mono "$T/air-tests.exe" "$GAME/Ostranauts_Data/StreamingAssets/data" 2> "$T/air-noise.log" || { bad=1; grep -A12 "Unhandled" "$T/air-noise.log" || true; }
exit $bad
