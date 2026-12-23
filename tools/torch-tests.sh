#!/usr/bin/env bash
# Builds and runs the fusion drive model's fixtures. Needs the .NET SDK (for its C# compiler) and mono.
set -euo pipefail
cd "$(dirname "$0")/.."
CSC="${CSC:-$(ls -d "$(dirname "$(readlink -f "$(command -v dotnet)")")"/sdk/*/Roslyn/bincore/csc.dll | tail -1)}"
L=/usr/lib/mono/4.5
mkdir -p out
dotnet "$CSC" -nologo -nostdlib -noconfig -target:exe -optimize+ -langversion:7.3 -out:out/torch-tests.exe \
  -r:$L/mscorlib.dll -r:$L/System.dll -r:$L/System.Core.dll Torchship/Torch/*.cs AdAspera/Torch/JacketModel.cs AdAspera/Torch/StationModel.cs AdAspera/Torch/HeatPump.cs AdAspera/Torch/AirModel.cs Torchship/Torch/Tests/*.cs
mono out/torch-tests.exe
