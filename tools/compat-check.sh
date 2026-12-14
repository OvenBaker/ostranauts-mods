#!/usr/bin/env bash
# Checks every mod against another build of the game (a beta, or a new release) without running it.
#
#   tools/compat-check.sh <current game folder> <other Assembly-CSharp.dll>
#
# 1. Compiles every mod against the other build: catches anything the mods use by name that has gone or changed type.
# 2. Lists every game routine the mods hook and says whether it is unchanged, changed inside, re-shaped or gone.
# 3. Lists what else changed in the game, for a read-through.
#
# It cannot tell whether a hook that still attaches still does the right thing: "changed inside" needs a human look,
# and lookups made with names built at run time are not seen at all. Needs mono (for monodis) and the .NET SDK.
set -euo pipefail
cd "$(dirname "$0")/.."
GAME="${1:?current game folder}"; OTHER="${2:?path to the Assembly-CSharp.dll of the other build}"
export COMPAT_WORK="${COMPAT_WORK:-/tmp/compat}"
rm -rf "$COMPAT_WORK"; mkdir -p "$COMPAT_WORK/cur" "$COMPAT_WORK/new/Ostranauts_Data/Managed" "$COMPAT_WORK/new/BepInEx"
M="$GAME/Ostranauts_Data/Managed"
for f in "$M"/*; do ln -s "$f" "$COMPAT_WORK/cur/"; ln -s "$f" "$COMPAT_WORK/new/Ostranauts_Data/Managed/"; done
rm "$COMPAT_WORK/new/Ostranauts_Data/Managed/Assembly-CSharp.dll"
cp "$OTHER" "$COMPAT_WORK/new/Ostranauts_Data/Managed/Assembly-CSharp.dll"
ln -s "$GAME/BepInEx/core" "$COMPAT_WORK/new/BepInEx/core"

echo "== 1. Compile against the other build"
keep="$(mktemp -d)"; cp out/*.dll "$keep"/ 2>/dev/null || true
if GAME="$COMPAT_WORK/new" ./build.sh 2>&1 | grep -E 'error' ; then echo "   COMPILE ERRORS above"; else echo "   all mods compile"; fi
cp "$keep"/*.dll out/ 2>/dev/null || true       # leave out/ holding the builds for the current game

echo "== 2. Hooks"
(cd "$COMPAT_WORK/cur" && monodis Assembly-CSharp.dll > ../cur.il 2>/dev/null)
(cd "$COMPAT_WORK/new/Ostranauts_Data/Managed" && monodis Assembly-CSharp.dll > "$COMPAT_WORK/new.il" 2>/dev/null)
python3 -I tools/compat/ildiff.py | head -4
python3 -I tools/compat/hooks.py

echo "== 3. What else changed"
python3 -I tools/compat/changes.py
