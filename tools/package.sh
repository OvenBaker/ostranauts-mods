#!/usr/bin/env bash
# Builds the mods and lays out what gets published:
#   dist/workshop/<Mod>/   the folder to copy into Ostranauts_Data/Mods and upload to the Workshop
#   dist/<Mod>-<version>.zip   for installing by hand (unzip into the game folder)
# Usage: GAME="<game folder>" tools/package.sh
set -euo pipefail
cd "$(dirname "$0")/.."
./build.sh
rm -rf dist && mkdir -p dist/workshop
for mod in AdAspera Signals Quartermaster TinkerTailor; do
  ver=$(grep -o 'Version = "[0-9.]*"' "$mod/$mod.cs" | head -1 | grep -o '[0-9.]*')
  listed=$(grep -o '"strModVersion": *"[0-9.]*"' "$mod/workshop/mod_info.json" | grep -o '[0-9.]*')
  if [ "$ver" != "$listed" ]; then echo "$mod: source says $ver but mod_info.json says $listed" >&2; exit 1; fi
  if ! grep -q "^## $ver\$" "$mod/CHANGELOG.md"; then echo "$mod: no changelog entry for $ver" >&2; exit 1; fi
  w="dist/workshop/$mod"
  mkdir -p "$w/BepInEx/plugins" "$w/data"
  cp "out/$mod.dll" "$w/BepInEx/plugins/"
  cp "$mod/workshop/mod_info.json" "$mod/workshop/preview.png" "$w/"
  cp "$mod/workshop/data/readme.txt" "$w/data/"
  cp "$mod/$mod.cs" "$w/$mod.cs.txt"
  for f in "$mod"/Torch/*.cs "$mod"/Torch/Game/*.cs; do if [ -e "$f" ]; then cp "$f" "$w/$(basename "$f").txt"; fi; done
  (cd "$w" && zip -q -r "../../$mod-$ver.zip" BepInEx)
  echo "packaged $mod $ver"
done
