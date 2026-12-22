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
# Each suite is a program of its own and only reads, so they are built side by side and then run side by side.
jobs=()
build() {
  local name=$1; shift
  dotnet "$CSC" -nologo -nostdlib -noconfig -target:exe -optimize+ -langversion:7.3 -out:"$T/$name-tests.exe" "$@" &
  jobs+=($!)
}
net=(-r:$L/mscorlib.dll -r:$L/System.dll -r:$L/System.Core.dll)
game=(-r:"$M/netstandard.dll" -r:"$M/Assembly-CSharp.dll" -r:"$M/UnityEngine.CoreModule.dll")
Q=Quartermaster/Torch
build airlock "${net[@]}" "${game[@]}" Quartermaster/Tests/AirlockTests.cs
build haul "${net[@]}" -r:$L/System.Runtime.Serialization.dll "${game[@]}" \
  Quartermaster/Tests/HaulTests.cs $Q/Loadout.cs $Q/Berths.cs $Q/Ledger.cs $Q/Unloading.cs
build ledger "${net[@]}" Quartermaster/Tests/LedgerTests.cs $Q/Ledger.cs $Q/Berths.cs $Q/Loadout.cs $Q/Replans.cs
build sides "${net[@]}" Quartermaster/Tests/SidesTests.cs $Q/Sides.cs
build valuables "${net[@]}" "${game[@]}" Quartermaster/Tests/ValuablesTests.cs $Q/Valuables.cs
build joborder "${net[@]}" Quartermaster/Tests/JobOrderTests.cs $Q/JobOrder.cs
refs=()
for f in "$M"/*.dll; do case "$(basename "$f")" in Mono.*.dll) ;; *) refs+=("-r:$f") ;; esac; done
build hook -main:HookMain "${refs[@]}" -r:"$CORE/BepInEx.dll" -r:"$CORE/0Harmony.dll" \
  Quartermaster/Tests/HaulTests.cs Quartermaster/Tests/HookTests.cs Quartermaster/Tests/ReserveTests.cs Quartermaster/Quartermaster.cs $Q/*.cs $Q/Game/*.cs
for j in "${jobs[@]}"; do wait "$j"; done
cp out/Quartermaster.dll "$CORE"/*.dll "$T"/
# The game's own libraries, but not its copy of the .NET core, which belongs to Unity's runtime.
for f in "$M"/*.dll; do
  case "$(basename "$f")" in mscorlib.dll|System.dll|System.*.dll|Mono.*.dll) ;; *) cp --update=none "$f" "$T"/ ;; esac
done
# What each prints is kept, and shown whole and in the same order every time.
suites=(airlock haul ledger sides valuables joborder hook)
jobs=()
run() { local name=$1; shift; mono "$T/$name-tests.exe" "$@" > "$T/$name.txt" 2>&1 & jobs+=($!); }
run airlock "$T/Quartermaster.dll" "$DATA"
run haul "$DATA"
run ledger
run sides
run valuables "$DATA"
run joborder
# mono grumbles about engine calls it cannot find while Harmony reads the routines; nothing here calls them.
mono "$T/hook-tests.exe" "$DATA" > "$T/hook.txt" 2>/dev/null & jobs+=($!)
status=0
for i in "${!suites[@]}"; do
  wait "${jobs[$i]}" || status=1
  cat "$T/${suites[$i]}.txt"
done
exit $status
