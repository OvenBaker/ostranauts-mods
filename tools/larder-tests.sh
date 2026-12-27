#!/usr/bin/env bash
# Builds and runs Larder's checks on Discard Leftovers, compiled together with the mod's sources, on the game's own data and
# routines (Larder/Tests/LeftoverTests.cs says what is stood in for). No Unity needed.
# Usage: GAME="/path/to/Ostranauts" ./tools/larder-tests.sh
#        CORE=/other/BepInEx/core if the one in GAME lacks MonoMod.Utils.dll.
#        DATA=/other/data to read the game's data from there.
set -euo pipefail
cd "$(dirname "$0")/.."
: "${GAME:?Set GAME to your Ostranauts install folder}"
M="$GAME/Ostranauts_Data/Managed"
CORE="${CORE:-$GAME/BepInEx/core}"
DATA="${DATA:-$GAME/Ostranauts_Data/StreamingAssets/data}"
CSC="${CSC:-$(ls -d "$(dirname "$(readlink -f "$(command -v dotnet)")")"/sdk/*/Roslyn/bincore/csc.dll | tail -1)}"
T="out/larder-tests/$(printf %s "$GAME" | md5sum | cut -c1-8)"
rm -rf "$T"
mkdir -p "$T"
refs=()
for f in "$M"/*.dll; do case "$(basename "$f")" in Mono.*.dll) ;; *) refs+=("-r:$f") ;; esac; done
dotnet "$CSC" -nologo -nostdlib -noconfig -target:exe -main:LeftoverTests -optimize+ -langversion:7.3 -nowarn:0618 -out:"$T/leftover-tests.exe" \
  "${refs[@]}" -r:"$CORE/BepInEx.dll" -r:"$CORE/0Harmony.dll" Larder/Tests/*.cs Larder/Larder.cs Larder/Torch/Game/*.cs
cp "$CORE"/*.dll "$T"/
for f in "$M"/*.dll; do
  case "$(basename "$f")" in mscorlib.dll|System.dll|System.*.dll|Mono.*.dll) ;; *) cp --update=none "$f" "$T"/ ;; esac
done
# mono grumbles about engine calls it cannot find while Harmony reads the routines; nothing here calls them.
status=0
mono "$T/leftover-tests.exe" "$DATA" > "$T/out.log" 2>&1 || status=$?
noise='^$|out of sync|update one from git|^the other too|Do not report this|broken mono install|other errors or faults|fix your mono|cant resolve internal call'
grep -v -E "$noise" "$T/out.log" || true
exit $status
