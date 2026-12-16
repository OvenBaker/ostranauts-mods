#!/usr/bin/env bash
# Draws the engineering screen's tube outside the game: the same drawing code, rendered to images with the glow worked out by the game's own code.
# Usage: tools/tube-preview.sh [outdir] [width] [height]   (needs the .NET SDK's compiler, mono, and python3 with opencv)
set -euo pipefail
cd "$(dirname "$0")/.."
OUT="${1:-out/tube}"; mkdir -p "$OUT"
CSC="${CSC:-$(ls -d "$(dirname "$(readlink -f "$(command -v dotnet)")")"/sdk/*/Roslyn/bincore/csc.dll | tail -1)}"
L=/usr/lib/mono/4.5
dotnet "$CSC" -nologo -nostdlib -noconfig -target:exe -optimize+ -langversion:7.3 -out:out/tube-preview.exe \
  -r:$L/mscorlib.dll -r:$L/System.dll -r:$L/System.Core.dll Torchship/Torch/TorchPlant.cs Torchship/Torch/Game/TubeArt.cs Torchship/Torch/Game/TubeBloom.cs tools/tube-preview/*.cs
mono out/tube-preview.exe "$OUT" "${2:-709.5}" "${3:-249}"
python3 -I tools/tube-preview/render.py "$OUT"
