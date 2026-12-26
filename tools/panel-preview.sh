#!/usr/bin/env bash
# Draws the rail reactor's two panels outside the game: the mod's own drawing code and pictures, in the states below, to images.
# Usage: tools/panel-preview.sh [outdir]   (needs the .NET SDK's compiler, mono, and python3 with opencv; PYTHON names another python)
set -euo pipefail
cd "$(dirname "$0")/.."
OUT="${1:-out/panels}"; mkdir -p "$OUT"
CSC="${CSC:-$(ls -d "$(dirname "$(readlink -f "$(command -v dotnet)")")"/sdk/*/Roslyn/bincore/csc.dll | tail -1)}"
L=/usr/lib/mono/4.5; T=Torchship/Torch
dotnet "$CSC" -nologo -nostdlib -noconfig -target:exe -optimize+ -langversion:7.3 -nowarn:0649 -out:out/panel-preview.exe \
  -r:$L/mscorlib.dll -r:$L/System.dll -r:$L/System.Core.dll $T/TorchPlant.cs $T/RailModel.cs $T/RailStart.cs $T/BnwFace.cs $T/RailFaces.cs $T/RailPages.cs \
  $T/Game/TubeArt.cs $T/Game/RailTubeArt.cs tools/tube-preview/Shim.cs tools/panel-preview/Program.cs
mono out/panel-preview.exe Torchship/res/BnwParts.txt "$OUT"
"${PYTHON:-python3}" -I tools/panel-preview/render.py "$OUT" Torchship/res ${FONTS:-}
