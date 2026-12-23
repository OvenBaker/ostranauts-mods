#!/usr/bin/env bash
# Builds and runs Torchship's checks on its stage A equipment (milestone 1: the tanks, their designations, station fill
# marks, shop stock and regional lookups; milestone 2: the gas fittings and the pressure valve; the L-pump; milestone 4:
# the ship variations and K-Leg's counter; the nav console with two panels): the game's own data files, read with the game's own loader, the parts and
# the variations made from them by the built DLL, and the game's own wiring of jobs into actions. Then
# tools/ship-variations.py builds every variation again on its own and checks what the mod cannot check at load
# (placing, rooms, doors, power, reach, what each fitting feeds, what cools each room), compares it with the mod's build and draws it, and
# refuses a set of deliberate mistakes (Torchship/Tests/refused-variations.json). No Unity needed;
# nothing runs the game. Ad Aspera, which Torchship requires, reweighs the stock gas vessels first, as in the game.
# Usage: GAME="/path/to/Ostranauts" ./tools/torchship-tests.sh   (after ./build.sh, which makes out/Torchship.dll, out/AdAspera.dll and out/AbleSpacer.dll)
#        DATA=/one/data:/another/data to read each kind of data from the first of those folders that has it.
#        EXPECT=refuse for data the parts cannot be made from (1.1.0.4): checks the mod refuses and changes nothing.
set -euo pipefail
cd "$(dirname "$0")/.."
: "${GAME:?Set GAME to your Ostranauts install folder}"
M="$GAME/Ostranauts_Data/Managed"
B="$GAME/BepInEx/core"
DATA="${DATA:-$GAME/Ostranauts_Data/StreamingAssets/data}"
CSC="${CSC:-$(ls -d "$(dirname "$(readlink -f "$(command -v dotnet)")")"/sdk/*/Roslyn/bincore/csc.dll | tail -1)}"
L=/usr/lib/mono/4.5
T="out/torchship-tests/$(printf %s "$GAME" | md5sum | cut -c1-8)"
rm -rf "$T"
mkdir -p "$T"
dotnet "$CSC" -nologo -nostdlib -noconfig -target:exe -optimize+ -langversion:7.3 -out:"$T/equipment-tests.exe" \
  -r:$L/mscorlib.dll -r:$L/System.dll -r:$L/System.Core.dll -r:"$M/netstandard.dll" \
  -r:"$M/Assembly-CSharp.dll" -r:"$M/UnityEngine.CoreModule.dll" \
  Torchship/Tests/EquipmentTests.cs Torchship/Tests/SleeveTests.cs Torchship/Tests/ConsoleTests.cs Torchship/Tests/ScanTests.cs \
  Torchship/Torch/MigrationModel.cs Torchship/Torch/CoolantModel.cs Torchship/Torch/FittingModel.cs Torchship/Torch/TankModel.cs
dotnet "$CSC" -nologo -nostdlib -noconfig -target:exe -optimize+ -langversion:7.3 -out:"$T/ship-tests.exe" -main:ShipTests \
  -r:$L/mscorlib.dll -r:$L/System.dll -r:$L/System.Core.dll -r:"$M/netstandard.dll" \
  -r:"$M/Assembly-CSharp.dll" -r:"$M/UnityEngine.CoreModule.dll" \
  Torchship/Tests/ShipTests.cs Torchship/Tests/CoolantCases.cs Torchship/Tests/EquipmentTests.cs Torchship/Tests/SleeveTests.cs Torchship/Tests/ConsoleTests.cs Torchship/Tests/ScanTests.cs \
  Torchship/Torch/MigrationModel.cs Torchship/Torch/CoolantModel.cs Torchship/Torch/FittingModel.cs Torchship/Torch/TankModel.cs AdAspera/Torch/HeatPump.cs
dotnet "$CSC" -nologo -nostdlib -noconfig -target:exe -optimize+ -langversion:7.3 -out:"$T/migration-tests.exe" \
  -r:$L/mscorlib.dll -r:$L/System.dll -r:$L/System.Core.dll -r:"$M/netstandard.dll" -r:"$M/Assembly-CSharp.dll" \
  Torchship/Tests/MigrationTests.cs Torchship/Torch/MigrationModel.cs Torchship/Torch/CoolantModel.cs Torchship/Torch/FittingModel.cs Torchship/Torch/TankModel.cs
refs=()
for f in "$M"/*.dll; do case "$(basename "$f")" in Mono.*.dll) ;; *) refs+=("-r:$f") ;; esac; done
dotnet "$CSC" -nologo -nostdlib -noconfig -target:exe -optimize+ -langversion:7.3 -nowarn:0618 -out:"$T/watch-tests.exe" \
  "${refs[@]}" -r:"$B/BepInEx.dll" -r:"$B/0Harmony.dll" Torchship/Tests/WatchTests.cs
cp out/Torchship.dll out/AdAspera.dll out/AbleSpacer.dll "$B"/*.dll "$T"/
for f in "$M"/*.dll; do
  case "$(basename "$f")" in mscorlib.dll|System.dll|System.*.dll|Mono.*.dll) ;; *) cp --update=none "$f" "$T"/ ;; esac
done
# A copy, never the game's own file: without this the tests cannot handle the game's objects.
dotnet "$CSC" -nologo -nostdlib -noconfig -target:exe -optimize+ -langversion:7.3 -out:"$T/no-engine.exe" \
  -r:$L/mscorlib.dll -r:$L/System.dll -r:$L/System.Core.dll -r:"$B/Mono.Cecil.dll" Torchship/Tests/NoEngine.cs
mono "$T/no-engine.exe" "$T/UnityEngine.CoreModule.dll"
mono "$T/equipment-tests.exe" "$T/Torchship.dll" "$DATA" Torchship/art/ART-MANIFEST.json ${EXPECT:-}
echo
mono "$T/ship-tests.exe" "$T/Torchship.dll" "$DATA" "$T/ships" ${EXPECT:-}
if [ -z "${EXPECT:-}" ]; then
  echo
  # mono grumbles about engine calls it cannot find while Harmony reads the routines; nothing here calls them.
  mono "$T/watch-tests.exe" "$T/Torchship.dll" "$T/AbleSpacer.dll" 2>"$T/watch.err" || { tail -20 "$T/watch.err"; exit 1; }
  echo
  # The swap of stock coolers when a ship is spawned, over every stock ship that has one.
  python3 tools/migration_check.py lay-out --game "$GAME" --parts "$T/ships/parts" --to "$T/ships/migration-ships.json"
  mono "$T/migration-tests.exe" "$T/ships/migration-ships.json" "$T/ships/migration-answers.json"
  python3 tools/migration_check.py check --game "$GAME" --parts "$T/ships/parts" --answers "$T/ships/migration-answers.json"
  echo
  python3 tools/ship-variations.py check --game "$GAME" --parts "$T/ships/parts" --compare "$T/ships/variations"
  # Layouts with deliberate mistakes, among them refits as first drawn: the tool must refuse each for the right reason.
  python3 tools/ship-variations.py check --game "$GAME" --parts "$T/ships/parts" --recipe Torchship/Tests/refused-variations.json --expect-refused --no-pictures
fi
