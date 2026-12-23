#!/usr/bin/env bash
# Builds and runs Ad Aspera's orbit checks against the game's own BodyOrbit (no Unity needed).
# Usage: GAME="/path/to/Ostranauts" ./tools/orbit-tests.sh   (after ./build.sh, which makes out/AdAspera.dll)
#        GAME=... ./tools/orbit-tests.sh traffic             (the traffic section alone, a few seconds)
#        GAME=... ./tools/orbit-tests.sh scrubber            (the suit scrubber section alone)
#        GAME=... ./tools/orbit-tests.sh kiosk               (the refuel kiosk section alone)
#        GAME=... ./tools/orbit-tests.sh air                 (the air section alone)
#        also core, hold, release and carry: the four parts a full run does side by side
set -euo pipefail
cd "$(dirname "$0")/.."
: "${GAME:?Set GAME to your Ostranauts install folder}"
M="$GAME/Ostranauts_Data/Managed"
B="$GAME/BepInEx/core"
CSC="${CSC:-$(ls -d "$(dirname "$(readlink -f "$(command -v dotnet)")")"/sdk/*/Roslyn/bincore/csc.dll | tail -1)}"
L=/usr/lib/mono/4.5
# One folder per game install, so a beta and a release are never mixed.
T="out/orbit-tests/$(printf %s "$GAME" | md5sum | cut -c1-8)"
rm -rf "$T"
mkdir -p "$T"
dotnet "$CSC" -nologo -nostdlib -noconfig -target:exe -optimize+ -langversion:7.3 -out:"$T/orbit-tests.exe" \
  -r:$L/mscorlib.dll -r:$L/System.dll -r:$L/System.Core.dll -r:"$M/netstandard.dll" \
  -r:"$M/Assembly-CSharp.dll" -r:"$M/UnityEngine.CoreModule.dll" \
  AdAspera/Tests/OrbitTests.cs AdAspera/Tests/HoldTests.cs AdAspera/Tests/ReleaseTests.cs AdAspera/Tests/CarryTests.cs AdAspera/Tests/AccurateTests.cs AdAspera/Tests/TrafficTests.cs AdAspera/Tests/ScrubberTests.cs AdAspera/Tests/KioskTests.cs AdAspera/Tests/AirTests.cs AdAspera/Tests/ViewTests.cs
cp out/AdAspera.dll "$B"/*.dll "$T"/
# The game's own libraries, but not its copy of the .NET core, which belongs to Unity's runtime.
for f in "$M"/*.dll; do
  case "$(basename "$f")" in mscorlib.dll|System.dll|System.*.dll|Mono.*.dll) ;; *) cp --update=none "$f" "$T"/ ;; esac
done
[ $# -eq 0 ] || exec mono "$T/orbit-tests.exe" "$T/AdAspera.dll" "$@"
# All of it: the slow sections side by side, printed one after another. Every section must pass.
parts=(core hold release carry); pids=(); bad=0
for p in "${parts[@]}"; do mono "$T/orbit-tests.exe" "$T/AdAspera.dll" "$p" > "$T/$p.log" 2>&1 & pids+=($!); done
for i in "${!parts[@]}"; do wait "${pids[$i]}" || bad=1; echo "== ${parts[$i]}"; cat "$T/${parts[$i]}.log"; done
exit $bad
