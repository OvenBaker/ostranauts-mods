#!/usr/bin/env bash
# Builds and runs Able Spacer's checks on its new fittings, the EVA suit locker and the tool rack: the game's own data
# files, read with the game's own loader, each fitting made from them by the built DLL, and the game's own wiring of jobs
# into actions. And on its lamps, battery rule, garbage furnace and rules on strangers, storage and what is known about whom, compiled together with the mod's sources, with their
# hooks fitted by the real Harmony to the game's own routines (AbleSpacer/Tests/LampTests.cs, FurnaceTests.cs, StrangerTests.cs, KnownTests.cs, SightTests.cs and PickTests.cs say what
# is stood in for). No Unity needed.
# Usage: GAME="/path/to/Ostranauts" ./tools/ablespacer-tests.sh   (after ./build.sh, which makes out/AbleSpacer.dll)
#        CORE=/other/BepInEx/core if the one in GAME lacks MonoMod.Utils.dll (the lamp checks need it).
#        DATA=/one/data:/another/data to read each kind of data from the first of those folders that has it.
set -euo pipefail
cd "$(dirname "$0")/.."
: "${GAME:?Set GAME to your Ostranauts install folder}"
M="$GAME/Ostranauts_Data/Managed"
B="$GAME/BepInEx/core"
CORE="${CORE:-$B}"
DATA="${DATA:-$GAME/Ostranauts_Data/StreamingAssets/data}"
CSC="${CSC:-$(ls -d "$(dirname "$(readlink -f "$(command -v dotnet)")")"/sdk/*/Roslyn/bincore/csc.dll | tail -1)}"
L=/usr/lib/mono/4.5
T="out/ablespacer-tests/$(printf %s "$GAME" | md5sum | cut -c1-8)"
rm -rf "$T"
mkdir -p "$T"
# Built at the same time, and run at the same time; the results are shown one after another.
jobs=()
for t in EvaLocker ToolRack; do
  dotnet "$CSC" -nologo -nostdlib -noconfig -target:exe -optimize+ -langversion:7.3 -out:"$T/$(echo $t | tr 'A-Z' 'a-z')-tests.exe" \
    -r:$L/mscorlib.dll -r:$L/System.dll -r:$L/System.Core.dll -r:"$M/netstandard.dll" \
    -r:"$M/Assembly-CSharp.dll" -r:"$M/UnityEngine.CoreModule.dll" \
    "AbleSpacer/Tests/${t}Tests.cs" &
  jobs+=($!)
done
refs=()
for f in "$M"/*.dll; do case "$(basename "$f")" in Mono.*.dll) ;; *) refs+=("-r:$f") ;; esac; done
dotnet "$CSC" -nologo -nostdlib -noconfig -target:exe -main:LampTests -optimize+ -langversion:7.3 -nowarn:0618 -out:"$T/lamp-tests.exe" \
  "${refs[@]}" -r:"$CORE/BepInEx.dll" -r:"$CORE/0Harmony.dll" AbleSpacer/Tests/LampTests.cs AbleSpacer/Tests/FurnaceTests.cs AbleSpacer/Tests/StrangerTests.cs AbleSpacer/Tests/KnownTests.cs AbleSpacer/Tests/SightTests.cs AbleSpacer/Tests/PickTests.cs AbleSpacer/AbleSpacer.cs AbleSpacer/Torch/Game/*.cs &
jobs+=($!)
cp out/AbleSpacer.dll "$CORE"/*.dll "$T"/
for f in "$M"/*.dll; do
  case "$(basename "$f")" in mscorlib.dll|System.dll|System.*.dll|Mono.*.dll) ;; *) cp --update=none "$f" "$T"/ ;; esac
done
for j in "${jobs[@]}"; do wait "$j"; done
status=0
mono "$T/evalocker-tests.exe" "$T/AbleSpacer.dll" "$DATA" > "$T/1.log" 2>&1 & one=$!
mono "$T/toolrack-tests.exe" "$T/AbleSpacer.dll" "$DATA" > "$T/2.log" 2>&1 & two=$!
# mono grumbles about engine calls it cannot find while Harmony reads the routines; nothing here calls them.
mono "$T/lamp-tests.exe" "${DATA%%:*}" 2>/dev/null > "$T/3.log" & three=$!
mono "$T/lamp-tests.exe" "${DATA%%:*}" furnace 2>/dev/null > "$T/4.log" & four=$!
mono "$T/lamp-tests.exe" "${DATA%%:*}" strangers 2>/dev/null > "$T/5.log" & five=$!
mono "$T/lamp-tests.exe" "${DATA%%:*}" known 2>/dev/null > "$T/6.log" & six=$!
mono "$T/lamp-tests.exe" "${DATA%%:*}" sights 2>/dev/null > "$T/7.log" & seven=$!
mono "$T/lamp-tests.exe" "${DATA%%:*}" picks 2>/dev/null > "$T/8.log" & eight=$!
wait $one || status=1; cat "$T/1.log"
wait $two || status=1; cat "$T/2.log"
wait $three || status=1; cat "$T/3.log"
wait $four || status=1; cat "$T/4.log"
wait $five || status=1; cat "$T/5.log"
wait $six || status=1; cat "$T/6.log"
wait $seven || status=1; cat "$T/7.log"
wait $eight || status=1; cat "$T/8.log"
exit $status
