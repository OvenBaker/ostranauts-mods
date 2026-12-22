#!/usr/bin/env bash
# Builds and runs Quartermaster's checks outside the game. No Unity needed.
#   Primary airlock: the game's own data files, read with the game's own loader, the mod's definitions made from them by
#   the built DLL, and the game's own wiring of jobs into actions.
#   Hauling: the planner's fill-order model (Quartermaster/Torch/Loadout.cs) built from the game's own data, and compared
#   with the game's own slot routines run on stand-in game objects.
#   Reservations: room kept for things on their way, re-plans, rests and the note in a save (Quartermaster/Torch/Ledger.cs,
#   Berths.cs, Replans.cs), as rules by themselves; no game files needed.
#   Mined ore: when a miner is full, when they take their ore to the haul zone and which pieces
#   (Quartermaster/Torch/Unloading.cs), with the game's own drills, suits, packs and mining actions (in the haul checks).
#   Mining: the choice of a side to work a rock face from (Quartermaster/Torch/Sides.cs) on drawn grids, beside a copy of
#   the game's own pick of a place to stand.
#   Order of jobs: failed jobs last, and which haul jobs are over (Quartermaster/Torch/JobOrder.cs), on the author's save of 22 Dec 2026.
#   Haul Valuables: which kinds in the game's own data the order takes and leaves (Quartermaster/Torch/Valuables.cs).
#   Hooks: the mod's own hand-over hooks fitted by the real Harmony to the game's own routines and run, with what needs the
#   engine stood in for (Quartermaster/Tests/HookTests.cs says what). Compiled together with the mod's sources. Then whole
#   haul and restocking trips with Hauling/Reserve on a small paper ship (Quartermaster/Tests/ReserveTests.cs).
# Usage: GAME="/path/to/Ostranauts" ./tools/quartermaster-tests.sh   (after ./build.sh, which makes out/Quartermaster.dll)
#        CORE=/other/BepInEx/core if the one in GAME lacks MonoMod.Utils.dll (the airlock and hook checks need it).
#        DATA=/other/StreamingAssets/data to check against another copy of the game's data.
set -euo pipefail
cd "$(dirname "$0")/.."
: "${GAME:?Set GAME to your Ostranauts install folder}"
M="$GAME/Ostranauts_Data/Managed"
B="$GAME/BepInEx/core"
# Harmony with all its parts (MonoMod.Utils, MonoMod.RuntimeDetour, Mono.Cecil): any BepInEx 5 install's core folder.
CORE="${CORE:-$B}"
DATA="${DATA:-$GAME/Ostranauts_Data/StreamingAssets/data}"
CSC="${CSC:-$(ls -d "$(dirname "$(readlink -f "$(command -v dotnet)")")"/sdk/*/Roslyn/bincore/csc.dll | tail -1)}"
L=/usr/lib/mono/4.5
# One folder per game install, so a beta and a release are never mixed.
T="out/quartermaster-tests/$(printf %s "$GAME" | md5sum | cut -c1-8)"
rm -rf "$T"
mkdir -p "$T"
dotnet "$CSC" -nologo -nostdlib -noconfig -target:exe -optimize+ -langversion:7.3 -out:"$T/airlock-tests.exe" \
  -r:$L/mscorlib.dll -r:$L/System.dll -r:$L/System.Core.dll -r:"$M/netstandard.dll" \
  -r:"$M/Assembly-CSharp.dll" -r:"$M/UnityEngine.CoreModule.dll" \
  Quartermaster/Tests/AirlockTests.cs
dotnet "$CSC" -nologo -nostdlib -noconfig -target:exe -optimize+ -langversion:7.3 -out:"$T/haul-tests.exe" \
  -r:$L/mscorlib.dll -r:$L/System.dll -r:$L/System.Core.dll -r:$L/System.Runtime.Serialization.dll -r:"$M/netstandard.dll" \
  -r:"$M/Assembly-CSharp.dll" -r:"$M/UnityEngine.CoreModule.dll" \
  Quartermaster/Tests/HaulTests.cs Quartermaster/Torch/Loadout.cs Quartermaster/Torch/Berths.cs Quartermaster/Torch/Ledger.cs Quartermaster/Torch/Unloading.cs
dotnet "$CSC" -nologo -nostdlib -noconfig -target:exe -optimize+ -langversion:7.3 -out:"$T/ledger-tests.exe" \
  -r:$L/mscorlib.dll -r:$L/System.dll -r:$L/System.Core.dll \
  Quartermaster/Tests/LedgerTests.cs Quartermaster/Torch/Ledger.cs Quartermaster/Torch/Berths.cs Quartermaster/Torch/Loadout.cs Quartermaster/Torch/Replans.cs
dotnet "$CSC" -nologo -nostdlib -noconfig -target:exe -optimize+ -langversion:7.3 -out:"$T/sides-tests.exe" \
  -r:$L/mscorlib.dll -r:$L/System.dll -r:$L/System.Core.dll \
  Quartermaster/Tests/SidesTests.cs Quartermaster/Torch/Sides.cs
dotnet "$CSC" -nologo -nostdlib -noconfig -target:exe -optimize+ -langversion:7.3 -out:"$T/valuables-tests.exe" \
  -r:$L/mscorlib.dll -r:$L/System.dll -r:$L/System.Core.dll -r:"$M/netstandard.dll" \
  -r:"$M/Assembly-CSharp.dll" -r:"$M/UnityEngine.CoreModule.dll" \
  Quartermaster/Tests/ValuablesTests.cs Quartermaster/Torch/Valuables.cs
dotnet "$CSC" -nologo -nostdlib -noconfig -target:exe -optimize+ -langversion:7.3 -out:"$T/joborder-tests.exe" \
  -r:$L/mscorlib.dll -r:$L/System.dll -r:$L/System.Core.dll \
  Quartermaster/Tests/JobOrderTests.cs Quartermaster/Torch/JobOrder.cs
refs=()
for f in "$M"/*.dll; do case "$(basename "$f")" in Mono.*.dll) ;; *) refs+=("-r:$f") ;; esac; done
dotnet "$CSC" -nologo -nostdlib -noconfig -target:exe -main:HookMain -optimize+ -langversion:7.3 -out:"$T/hook-tests.exe" \
  "${refs[@]}" -r:"$CORE/BepInEx.dll" -r:"$CORE/0Harmony.dll" \
  Quartermaster/Tests/HaulTests.cs Quartermaster/Tests/HookTests.cs Quartermaster/Tests/ReserveTests.cs Quartermaster/Quartermaster.cs Quartermaster/Torch/*.cs Quartermaster/Torch/Game/*.cs
cp out/Quartermaster.dll "$CORE"/*.dll "$T"/
# The game's own libraries, but not its copy of the .NET core, which belongs to Unity's runtime.
for f in "$M"/*.dll; do
  case "$(basename "$f")" in mscorlib.dll|System.dll|System.*.dll|Mono.*.dll) ;; *) cp --update=none "$f" "$T"/ ;; esac
done
status=0
mono "$T/airlock-tests.exe" "$T/Quartermaster.dll" "$DATA" || status=1
mono "$T/haul-tests.exe" "$DATA" || status=1
mono "$T/ledger-tests.exe" || status=1
mono "$T/sides-tests.exe" || status=1
mono "$T/valuables-tests.exe" "$DATA" || status=1
mono "$T/joborder-tests.exe" || status=1
# mono grumbles about engine calls it cannot find while Harmony reads the routines; nothing here calls them.
mono "$T/hook-tests.exe" "$DATA" 2>/dev/null || status=1
exit $status
