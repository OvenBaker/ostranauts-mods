#!/usr/bin/env bash
# Builds Signals.dll, AdAspera.dll, Quartermaster.dll and MessHimUp.dll into out/.
# Usage: GAME="/path/to/Ostranauts" ./build.sh
# Needs the .NET SDK (for its bundled C# compiler) and BepInEx 5 installed in the game folder.
set -euo pipefail
: "${GAME:?Set GAME to your Ostranauts install folder}"
M="$GAME/Ostranauts_Data/Managed"
B="$GAME/BepInEx/core"
CSC="${CSC:-$(ls -d "$(dirname "$(readlink -f "$(command -v dotnet)")")"/sdk/*/Roslyn/bincore/csc.dll | tail -1)}"
refs=()
for r in mscorlib System System.Core netstandard UnityEngine UnityEngine.CoreModule UnityEngine.UI \
         UnityEngine.UIModule Unity.TextMeshPro UnityEngine.TextRenderingModule Unity.InputSystem \
         UnityEngine.InputLegacyModule UnityEngine.AudioModule UnityEngine.Physics2DModule \
         UnityEngine.PhysicsModule UnityEngine.AnimationModule UnityEngine.IMGUIModule \
         UnityEngine.ImageConversionModule \
         Assembly-CSharp Assembly-CSharp-firstpass Vectrosity; do
  refs+=("-r:$M/$r.dll")
done
mkdir -p out
for mod in Signals AdAspera Quartermaster MessHimUp Waterboy TinkerTailor Fender Larder NightSchool Logbook TakeASeat Paperwork Busywork AbleSpacer Torchship FlightPlan; do
  # Anything in a mod's res/ folder is built into its DLL.
  res=()
  if [ -d "$mod/res" ]; then
    for f in "$mod"/res/*; do res+=("-resource:$f,$(basename "$f")"); done
  fi
  # A mod's Torch/ folder holds pure model code compiled into the same DLL, and Torch/Game/ the parts that touch the game. Its Tests/ subfolder is not.
  extra=()
  for f in "$mod"/Torch/*.cs "$mod"/Torch/Game/*.cs; do if [ -e "$f" ]; then extra+=("$f"); fi; done
  # Torchship requires Ad Aspera and calls it for its wall coolers' radiators and its cooling sleeve: built first, above.
  with=(); if [ "$mod" = Torchship ]; then with=(-r:out/AdAspera.dll); fi
  # Flight Plan requires both, and sets the torch and steps the orbit through them.
  if [ "$mod" = FlightPlan ]; then with=(-r:out/AdAspera.dll -r:out/Torchship.dll); fi
  dotnet "$CSC" -nologo -nostdlib -noconfig -target:library -optimize+ -langversion:7.3 \
    -out:"out/$mod.dll" "${refs[@]}" "${res[@]}" "${with[@]}" -r:"$B/BepInEx.dll" -r:"$B/0Harmony.dll" "$mod/$mod.cs" "${extra[@]}"
  echo "built out/$mod.dll"
done

# A file that has been emptied by a slipped edit is easy to commit without noticing. Say so.
if command -v git >/dev/null 2>&1 && git rev-parse --git-dir >/dev/null 2>&1; then
  empty=$(git ls-files | while read -r f; do [ -e "$f" ] && [ ! -s "$f" ] && echo "$f"; done || true)
  if [ -n "$empty" ]; then echo "WARNING: these tracked files are empty:"; echo "$empty"; fi
fi
