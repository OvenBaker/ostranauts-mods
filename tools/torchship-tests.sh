#!/usr/bin/env bash
# Builds and runs Torchship's checks on its stage A equipment (milestone 1: the tanks, their designations, station fill
# marks, shop stock and regional lookups; milestone 2: the gas fittings and the pressure valve; the L-pump): the game's
# own data files, read with the game's own loader, the parts made from them by the built DLL, and the game's own wiring
# of jobs into actions. No Unity needed; nothing runs the game.
# Usage: GAME="/path/to/Ostranauts" ./tools/torchship-tests.sh   (after ./build.sh, which makes out/Torchship.dll)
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
  Torchship/Tests/EquipmentTests.cs
cp out/Torchship.dll "$B"/*.dll "$T"/
for f in "$M"/*.dll; do
  case "$(basename "$f")" in mscorlib.dll|System.dll|System.*.dll|Mono.*.dll) ;; *) cp --update=none "$f" "$T"/ ;; esac
done
mono "$T/equipment-tests.exe" "$T/Torchship.dll" "$DATA" Torchship/art/ART-MANIFEST.json ${EXPECT:-}
