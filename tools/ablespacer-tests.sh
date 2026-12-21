#!/usr/bin/env bash
# Builds and runs Able Spacer's checks on its new fittings, the EVA suit locker and the tool rack: the game's own data
# files, read with the game's own loader, each fitting made from them by the built DLL, and the game's own wiring of jobs
# into actions. No Unity needed.
# Usage: GAME="/path/to/Ostranauts" ./tools/ablespacer-tests.sh   (after ./build.sh, which makes out/AbleSpacer.dll)
#        DATA=/one/data:/another/data to read each kind of data from the first of those folders that has it.
set -euo pipefail
cd "$(dirname "$0")/.."
: "${GAME:?Set GAME to your Ostranauts install folder}"
M="$GAME/Ostranauts_Data/Managed"
B="$GAME/BepInEx/core"
DATA="${DATA:-$GAME/Ostranauts_Data/StreamingAssets/data}"
CSC="${CSC:-$(ls -d "$(dirname "$(readlink -f "$(command -v dotnet)")")"/sdk/*/Roslyn/bincore/csc.dll | tail -1)}"
L=/usr/lib/mono/4.5
T="out/ablespacer-tests/$(printf %s "$GAME" | md5sum | cut -c1-8)"
rm -rf "$T"
mkdir -p "$T"
for t in EvaLocker ToolRack; do
  dotnet "$CSC" -nologo -nostdlib -noconfig -target:exe -optimize+ -langversion:7.3 -out:"$T/$(echo $t | tr 'A-Z' 'a-z')-tests.exe" \
    -r:$L/mscorlib.dll -r:$L/System.dll -r:$L/System.Core.dll -r:"$M/netstandard.dll" \
    -r:"$M/Assembly-CSharp.dll" -r:"$M/UnityEngine.CoreModule.dll" \
    "AbleSpacer/Tests/${t}Tests.cs"
done
cp out/AbleSpacer.dll "$B"/*.dll "$T"/
for f in "$M"/*.dll; do
  case "$(basename "$f")" in mscorlib.dll|System.dll|System.*.dll|Mono.*.dll) ;; *) cp --update=none "$f" "$T"/ ;; esac
done
status=0
mono "$T/evalocker-tests.exe" "$T/AbleSpacer.dll" "$DATA" || status=1
mono "$T/toolrack-tests.exe" "$T/AbleSpacer.dll" "$DATA" || status=1
exit $status
