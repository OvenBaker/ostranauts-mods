#!/usr/bin/env bash
# Draws the Approach View module's panel outside the game: its own sums, drawing code and plate, in a few approaches, to one image.
# Usage: tools/approach-preview.sh [out.png]   (needs the .NET SDK's compiler, mono, and python3 with opencv and Pillow)
set -euo pipefail
cd "$(dirname "$0")/.."
OUT="${1:-out/approach-view.png}"; rm -rf out/approach-preview; mkdir -p out/approach-preview
CSC="${CSC:-$(ls -d "$(dirname "$(readlink -f "$(command -v dotnet)")")"/sdk/*/Roslyn/bincore/csc.dll | tail -1)}"
L=/usr/lib/mono/4.5; T=Torchship/Torch
dotnet "$CSC" -nologo -nostdlib -noconfig -target:exe -optimize+ -langversion:7.3 -nowarn:0649 -out:out/approach-preview.exe \
  -r:$L/mscorlib.dll -r:$L/System.dll -r:$L/System.Core.dll $T/TorchPlant.cs $T/RingModel.cs $T/RailModel.cs $T/RailStart.cs $T/BnwFace.cs $T/RailFaces.cs $T/RailPages.cs \
  $T/ApproachModel.cs $T/Game/TubeArt.cs $T/Game/ApproachArt.cs tools/tube-preview/Shim.cs tools/approach-preview/Program.cs
mono out/approach-preview.exe out/approach-preview
"${PYTHON:-python3}" tools/approach-preview/render.py out/approach-preview Torchship/res "$OUT"
