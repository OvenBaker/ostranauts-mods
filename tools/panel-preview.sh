#!/usr/bin/env bash
# Draws the rail reactor's two panels outside the game: the mod's own drawing code and pictures, in the states below, to images.
# Usage: tools/panel-preview.sh [outdir] [states]   (needs the .NET SDK's compiler, mono, and python3 with opencv; PYTHON names another python)
# With a folder of states from tools/ring-panels/states.mjs it draws the ring reactor's two panels instead, in those.
set -euo pipefail
cd "$(dirname "$0")/.."
OUT="${1:-out/panels}"; mkdir -p out "$OUT"
CSC="${CSC:-$(ls -d "$(dirname "$(readlink -f "$(command -v dotnet)")")"/sdk/*/Roslyn/bincore/csc.dll | tail -1)}"
L=/usr/lib/mono/4.5; T=Torchship/Torch
dotnet "$CSC" -nologo -nostdlib -noconfig -target:exe -optimize+ -langversion:7.3 -nowarn:0649 -out:out/panel-preview.exe \
  -r:$L/mscorlib.dll -r:$L/System.dll -r:$L/System.Core.dll $T/TorchPlant.cs $T/RailModel.cs $T/RailStart.cs $T/BnwFace.cs $T/RailFaces.cs $T/RailPages.cs \
  $T/Game/TubeArt.cs $T/Game/RailTubeArt.cs tools/tube-preview/Shim.cs tools/panel-preview/Program.cs \
  tools/panel-preview/Ring.cs $T/RingModel.cs $T/RingFace.cs $T/RingScope.cs $T/RingArcs.cs $T/RingBook.cs
if [ -n "${2:-}" ]; then mono out/panel-preview.exe Torchship/res/RingParts.txt "$OUT" "$2"; else mono out/panel-preview.exe Torchship/res/BnwParts.txt "$OUT"; fi
"${PYTHON:-python3}" -I tools/panel-preview/render.py "$OUT" Torchship/res ${FONTS:-}
