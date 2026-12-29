#!/usr/bin/env bash
# Builds and runs Torchship's checks on its stage A equipment (milestone 1: the tanks, their designations, station fill
# marks, shop stock and regional lookups; milestone 2: the gas fittings and the pressure valve; the L-pump; milestone 4:
# the ship variations and K-Leg's counter; the nav consoles, and the wide one in use; the movable primary airlock; the Air Data and Approach View modules; courses to other ships, plotted and flown): the game's own data files, read with the game's own loader, the parts and
# the variations made from them by the built DLL, and the game's own wiring of jobs into actions. Then
# tools/ship-variations.py builds every variation again on its own and checks what the mod cannot check at load
# (placing, rooms, doors, power, reach, what each fitting feeds, what cools each room), compares it with the mod's build and draws it, and
# refuses a set of deliberate mistakes (Torchship/Tests/refused-variations.json). No Unity needed;
# nothing runs the game. Ad Aspera, which Torchship requires, reweighs the stock gas vessels first, as in the game.
# Usage: GAME="/path/to/Ostranauts" ./tools/torchship-tests.sh   (after ./build.sh, which makes out/Torchship.dll, out/AdAspera.dll and out/AbleSpacer.dll)
#        DATA=/one/data:/another/data to read each kind of data from the first of those folders that has it.
#        The parts that do not need each other run at the same time, each to its own log, and are printed in order at the end.
#        SHIPSWATER_DLL=path to the Ship's Water mod's DLL: also checks that the names we look for are in it.
#        EXPECT=refuse for data the parts cannot be made from (1.1.0.4): checks the mod refuses and changes nothing.
set -euo pipefail
cd "$(dirname "$0")/.."
: "${GAME:?Set GAME to your Ostranauts install folder}"
M="$GAME/Ostranauts_Data/Managed"
B="$GAME/BepInEx/core"
DATA="${DATA:-$GAME/Ostranauts_Data/StreamingAssets/data}"
CSC="${CSC:-$(ls -d "$(dirname "$(readlink -f "$(command -v dotnet)")")"/sdk/*/Roslyn/bincore/csc.dll | tail -1)}"
L=/usr/lib/mono/4.5
H="$(printf %s "$GAME" | md5sum | cut -c1-8)"
T="out/torchship-tests/$H"
rm -rf "$T"
mkdir -p "$T/logs"
# A game folder on another computer is slow to read, and the tests read its data several times: they read a copy, brought up to date first.
SA="$GAME"
if [ "$DATA" = "$GAME/Ostranauts_Data/StreamingAssets/data" ] && [[ "$(stat -f -c %T "$DATA")" == fuse* ]] && command -v rsync >/dev/null; then
  SA="$PWD/out/game-data/$H"
  mkdir -p "$SA/Ostranauts_Data/StreamingAssets"
  rsync -a --delete "$DATA/" "$SA/Ostranauts_Data/StreamingAssets/data/"
  DATA="$SA/Ostranauts_Data/StreamingAssets/data"
fi

STARTED=()
# start NAME COMMAND...: runs it beside the others. Its output goes to its own log, and how it ended to NAME.exit.
start() {
  local n="$1"; shift
  STARTED+=("$n")
  ( rc=0; "$@" > "$T/logs/$n.log" 2>&1 || rc=$?; echo "$rc" > "$T/logs/$n.exit" ) &
}
ended() { [ "$(cat "$T/logs/$1.exit" 2>/dev/null)" = 0 ]; }
# finish: waits for all, prints each one's output in the order they were started, and stops the script if any failed.
finish() {
  wait
  local n bad=()
  for n in "${STARTED[@]}"; do
    [ ! -s "$T/logs/$n.log" ] || { cat "$T/logs/$n.log"; echo; }
    ended "$n" || bad+=("$n (exit $(cat "$T/logs/$n.exit" 2>/dev/null || echo unknown))")
  done
  STARTED=()
  [ ${#bad[@]} = 0 ] || { echo "FAILED: ${bad[*]}"; exit 1; }
}

compile() {
  local out="$1"; shift
  dotnet "$CSC" -nologo -nostdlib -noconfig -target:exe -optimize+ -langversion:7.3 -out:"$T/$out.exe" "$@"
}
SYS=(-r:$L/mscorlib.dll -r:$L/System.dll -r:$L/System.Core.dll)
ENGINE=("${SYS[@]}" -r:"$M/netstandard.dll" -r:"$M/Assembly-CSharp.dll" -r:"$M/UnityEngine.CoreModule.dll")
MODELS=(Torchship/Torch/MigrationModel.cs Torchship/Torch/CoolantModel.cs Torchship/Torch/FittingModel.cs Torchship/Torch/TankModel.cs Torchship/Torch/DeckModel.cs)
PARTS=(Torchship/Tests/EquipmentTests.cs Torchship/Tests/SleeveTests.cs Torchship/Tests/ConsoleTests.cs Torchship/Tests/ScanTests.cs Torchship/Tests/PeroxideTests.cs Torchship/Tests/ElectrojetTests.cs Torchship/Tests/ScoopTests.cs Torchship/Tests/ExtractorTests.cs Torchship/Tests/RailTests.cs Torchship/Tests/RingTests.cs)
refs=()
for f in "$M"/*.dll; do case "$(basename "$f")" in Mono.*.dll) ;; *) refs+=("-r:$f") ;; esac; done
start build-equipment compile equipment-tests "${ENGINE[@]}" "${PARTS[@]}" "${MODELS[@]}"
start build-ship compile ship-tests -main:ShipTests "${ENGINE[@]}" Torchship/Tests/ShipTests.cs Torchship/Tests/CoolantCases.cs "${PARTS[@]}" "${MODELS[@]}" AdAspera/Torch/HeatPump.cs
start build-migration compile migration-tests "${SYS[@]}" -r:"$M/netstandard.dll" -r:"$M/Assembly-CSharp.dll" Torchship/Tests/MigrationTests.cs "${MODELS[@]}"
start build-watch compile watch-tests -nowarn:0618 "${refs[@]}" -r:"$B/BepInEx.dll" -r:"$B/0Harmony.dll" Torchship/Tests/WatchTests.cs
start build-peroxide compile peroxide-run -main:PeroxideRun -nowarn:0618 "${refs[@]}" -r:out/AdAspera.dll -r:"$B/BepInEx.dll" -r:"$B/0Harmony.dll" Torchship/Tests/PeroxideRun.cs Torchship/Tests/PeroxideJetRun.cs Torchship/Tests/ElectrojetRun.cs Torchship/Tests/JetPlaceRun.cs Torchship/Tests/ExtractorRun.cs Torchship/Tests/AcidRun.cs Torchship/Tests/PipesRun.cs Torchship/Torch/Tests/RowBox.cs Torchship/Tests/WatchTests.cs "${PARTS[@]}" "${MODELS[@]}"
start build-rail compile rail-run -main:RailRun -nowarn:0618 "${refs[@]}" -r:"$B/BepInEx.dll" -r:"$B/0Harmony.dll" Torchship/Tests/RailRun.cs Torchship/Tests/WatchTests.cs "${PARTS[@]}" "${MODELS[@]}"
start build-ring compile ring-run -main:RingRun -nowarn:0618,0436 "${refs[@]}" -r:out/Torchship.dll -r:out/AdAspera.dll -r:"$B/BepInEx.dll" -r:"$B/0Harmony.dll" Torchship/Tests/RingRun.cs Torchship/Tests/WatchTests.cs "${PARTS[@]}" "${MODELS[@]}"
start build-wide compile wide-run -main:WideRun -nowarn:0618 "${refs[@]}" -r:"$B/BepInEx.dll" -r:"$B/0Harmony.dll" Torchship/Tests/WideRun.cs Torchship/Tests/WatchTests.cs "${PARTS[@]}" "${MODELS[@]}"
start build-availability compile availability-run -main:AvailabilityRun -nowarn:0618 "${refs[@]}" -r:"$B/BepInEx.dll" -r:"$B/0Harmony.dll" Torchship/Tests/AvailabilityRun.cs Torchship/Tests/BrokerPicturesRun.cs Torchship/Tests/WatchTests.cs "${PARTS[@]}" "${MODELS[@]}"
start build-yards compile yards-run -main:YardsRun -nowarn:0618 "${refs[@]}" -r:out/AdAspera.dll -r:"$B/BepInEx.dll" -r:"$B/0Harmony.dll" Torchship/Tests/YardsRun.cs Torchship/Tests/MarsRun.cs Torchship/Tests/WatchTests.cs "${PARTS[@]}" "${MODELS[@]}"
start build-ring-shop compile ring-shop-run -main:RingShopRun -nowarn:0618 "${refs[@]}" -r:"$B/BepInEx.dll" -r:"$B/0Harmony.dll" Torchship/Tests/RingShopRun.cs Torchship/Tests/WatchTests.cs "${PARTS[@]}" "${MODELS[@]}"
start build-air-data compile air-data-tests -main:AirDataTests -nowarn:0618 "${refs[@]}" $(for f in Torchship/res/ItmNavModAirData* Torchship/res/*NavModApproachView*; do echo "-res:$f,$(basename "$f")"; done) -r:out/AdAspera.dll -r:"$B/BepInEx.dll" -r:"$B/0Harmony.dll" Torchship/Tests/AirDataTests.cs Torchship/Tests/ApproachTests.cs Torchship/Torchship.cs Torchship/Torch/*.cs Torchship/Torch/Game/*.cs
start build-intercept compile intercept-run -main:InterceptRun -nowarn:0618,0649 "${refs[@]}" -r:out/AdAspera.dll -r:"$B/BepInEx.dll" -r:"$B/0Harmony.dll" Torchship/Tests/InterceptRun.cs Torchship/Torchship.cs Torchship/Torch/*.cs Torchship/Torch/Game/*.cs
start build-airlock compile airlock-tests "${ENGINE[@]}" Torchship/Tests/AirlockTests.cs
start build-no-engine compile no-engine "${SYS[@]}" -r:"$B/Mono.Cecil.dll" Torchship/Tests/NoEngine.cs
cp out/Torchship.dll out/AdAspera.dll out/AbleSpacer.dll out/Quartermaster.dll "$B"/*.dll "$T"/
for f in "$M"/*.dll; do
  case "$(basename "$f")" in mscorlib.dll|System.dll|System.*.dll|Mono.*.dll) ;; *) cp --update=none "$f" "$T"/ ;; esac
done
finish
# A copy, never the game's own file: without this the tests cannot handle the game's objects.
mono "$T/no-engine.exe" "$T/UnityEngine.CoreModule.dll"

# mono grumbles about engine calls it cannot find while Harmony reads the routines; nothing here calls them.
watching() { mono "$T/watch-tests.exe" "$T/Torchship.dll" "$T/AbleSpacer.dll" 2>"$T/watch.err" || { tail -20 "$T/watch.err"; return 1; }; }
running() { mono "$T/peroxide-run.exe" "$T/Torchship.dll" "$DATA" 2>"$T/peroxide.err" || { tail -20 "$T/peroxide.err"; return 1; }; }
lighting() { mono "$T/rail-run.exe" "$T/Torchship.dll" "$DATA" 2>"$T/rail.err" || { tail -20 "$T/rail.err"; return 1; }; }
ringing() { mono "$T/ring-run.exe" "$T/Torchship.dll" "$DATA" 2>"$T/ring.err" || { tail -20 "$T/ring.err"; return 1; }; }
fitting() { mono "$T/wide-run.exe" "$T/Torchship.dll" "$DATA" 2>"$T/wide.err" || { grep -A12 "Unhandled" "$T/wide.err" || tail -20 "$T/wide.err"; return 1; }; }
finding() { mono "$T/availability-run.exe" "$T/Torchship.dll" "$DATA" 2>"$T/availability.err" || { tail -20 "$T/availability.err"; return 1; }; }
standing() { mono "$T/yards-run.exe" "$T/Torchship.dll" "$DATA" 2>"$T/yards.err" || { tail -20 "$T/yards.err"; return 1; }; }
opening() { mono "$T/ring-shop-run.exe" "$T/Torchship.dll" "$DATA" 2>"$T/ring-shop.err" || { tail -20 "$T/ring-shop.err"; return 1; }; }
reading() { mono "$T/air-data-tests.exe" "$DATA" 2>"$T/air-data.err" || { grep -A12 "Unhandled" "$T/air-data.err" || tail -20 "$T/air-data.err"; return 1; }; }
meeting() { mono "$T/intercept-run.exe" "$DATA" 2>"$T/intercept.err" || { grep -A12 "Unhandled" "$T/intercept.err" || tail -20 "$T/intercept.err"; return 1; }; }
# A drydock's plan by the game's rules, and that the ship file in the DLL is the one made from it.
drawing() {
  python3 -B tools/station-plan.py check "Torchship/ships/$1.plan" --game "$GAME" &&
  python3 -B tools/station-plan.py build "Torchship/ships/$1.plan" --game "$GAME" -o "$T/$2.json" --deck "$T/$3.txt" &&
  { cmp "$T/$2.json" "Torchship/res/$2.json" && cmp "$T/$3.txt" "Torchship/res/$3.txt" || { echo "the ship file or the deck's is not the plan's: build it again with tools/station-plan.py"; return 1; }; }
}
# One after the other: the tool keeps its stand-ins in one place.
plans() { drawing huygens-drydock Station_TsHuygens TsHuygensDeck && drawing mars-drydock Station_TsMars TsMarsDeck; }
# The swap of stock coolers when a ship is spawned, over every stock ship that has one.
swapping() {
  python3 tools/migration_check.py lay-out --game "$SA" --parts "$T/ships/parts" --to "$T/ships/migration-ships.json" &&
  mono "$T/migration-tests.exe" "$T/ships/migration-ships.json" "$T/ships/migration-answers.json" &&
  python3 tools/migration_check.py check --game "$SA" --parts "$T/ships/parts" --answers "$T/ships/migration-answers.json"
}
start equipment mono "$T/equipment-tests.exe" "$T/Torchship.dll" "$DATA" Torchship/art/ART-MANIFEST.json ${EXPECT:-}
[ -n "${EXPECT:-}" ] || start airlock mono "$T/airlock-tests.exe" "$T/Torchship.dll" "$DATA" "$T/Quartermaster.dll"
start ship mono "$T/ship-tests.exe" "$T/Torchship.dll" "$DATA" "$T/ships" ${EXPECT:-}
if [ -z "${EXPECT:-}" ]; then
  start watch watching
  start peroxide running
  start rail lighting
  start ring ringing
  start wide fitting
  start availability finding
  start yards standing
  start ring-shop opening
  start air-data reading
  start intercept meeting
  start drydock-plans plans
  # The rest read the parts, and the last of them the variations too, that ship-tests writes.
  until [ -e "$T/ships/parts.ready" ] || [ -e "$T/logs/ship.exit" ]; do sleep 0.2; done
  if [ -e "$T/ships/parts.ready" ]; then
    start swap swapping
    # The refits' pictures for the ship brokers are of the refits as they are now. Nothing is drawn.
    start refit-pictures python3 -B tools/refit-pictures.py check --game "$GAME" --parts "$T/ships/parts"
    # Layouts with deliberate mistakes, among them refits as first drawn: the tool must refuse each for the right reason.
    start refused python3 tools/ship-variations.py check --game "$GAME" --parts "$T/ships/parts" --recipe Torchship/Tests/refused-variations.json --expect-refused --no-pictures
  fi
  until [ -e "$T/logs/ship.exit" ]; do sleep 0.2; done
  if ended ship; then
    start variations python3 tools/ship-variations.py check --game "$GAME" --parts "$T/ships/parts" --compare "$T/ships/variations"
  fi
fi
finish
