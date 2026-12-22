#!/usr/bin/env bash
# Builds and runs the checks on Ad Aspera's cooler and radiator arithmetic. Needs the .NET SDK (for its C# compiler) and mono, not the game.
set -euo pipefail
cd "$(dirname "$0")/.."
CSC="${CSC:-$(ls -d "$(dirname "$(readlink -f "$(command -v dotnet)")")"/sdk/*/Roslyn/bincore/csc.dll | tail -1)}"
L=/usr/lib/mono/4.5
mkdir -p out
dotnet "$CSC" -nologo -nostdlib -noconfig -target:exe -optimize+ -langversion:7.3 -out:out/cooler-tests.exe \
  -r:$L/mscorlib.dll -r:$L/System.dll -r:$L/System.Core.dll AdAspera/Torch/*.cs AdAspera/Tests/CoolerTests.cs
mono out/cooler-tests.exe
