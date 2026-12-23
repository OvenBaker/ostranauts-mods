#!/usr/bin/env bash
# Builds every mod and runs every test suite at the same time, on a copy of this checkout so that work can go on in it.
# Tests what is in the working tree, committed or not (and says which), or a commit if one is named.
# Usage: GAME="/path/to/Ostranauts" ./tools/all-tests.sh [commit]
# The DLLs it tested are left in the copy (out/all-tests/tree/out), each suite's output in out/all-tests/<suite>.log.
# Ends with 0 only if the build and every suite passed. One suite on its own: ./tools/<suite>-tests.sh
set -uo pipefail
cd "$(dirname "$0")/.."
: "${GAME:?Set GAME to your Ostranauts install folder}"
export GAME
A="$PWD/out/all-tests"
rm -rf "$A"
mkdir -p "$A/tree"
if [ $# -gt 0 ]; then
  git archive "$1" | tar x -C "$A/tree" || exit 1
  echo "Testing commit $(git rev-parse --short "$1")"
else
  git ls-files -z -co --exclude-standard | while IFS= read -r -d '' f; do [ ! -e "$f" ] || printf '%s\0' "$f"; done | tar --null -T - -c | tar x -C "$A/tree" || exit 1
  echo "Testing $(git rev-parse --short HEAD)$([ -z "$(git status --porcelain)" ] || echo ' with changes that are not committed')"
fi
cd "$A/tree"
./build.sh > "$A/build.log" 2>&1 || { tail -20 "$A/build.log"; echo "The build FAILED: $A/build.log"; exit 1; }
suites=()
for f in tools/*-tests.sh; do
  t="$(basename "$f" -tests.sh)"
  [ "$t" = all ] || suites+=("$t")
done
for t in "${suites[@]}"; do
  ( s=$SECONDS; rc=0; "./tools/$t-tests.sh" > "$A/$t.log" 2>&1 || rc=$?; echo "$rc $((SECONDS - s))" > "$A/$t.exit" ) &
done
wait
bad=0
for t in "${suites[@]}"; do
  read -r rc took < "$A/$t.exit" || { rc=unknown; took=0; }
  if [ "$rc" = 0 ]; then echo "passed  $t (${took} s)"; else bad=$((bad + 1)); echo "FAILED  $t (exit $rc, ${took} s): $A/$t.log"; grep -E '^ *(FAIL|MISSED)|FAILED' "$A/$t.log" | head -5; fi
done
md5sum out/*.dll | sed 's#out/##' > "$A/built.md5"
if [ $bad = 0 ]; then echo "All ${#suites[@]} suites passed in $SECONDS s. Built DLLs: $A/tree/out, sums in $A/built.md5"; else echo "$bad of ${#suites[@]} suites FAILED"; exit 1; fi
