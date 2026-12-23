#!/usr/bin/env bash
# Builds and runs Ad Aspera's orbit checks against the game's own BodyOrbit (no Unity needed).
# Usage: GAME="/path/to/Ostranauts" ./tools/orbit-tests.sh   (after ./build.sh, which makes out/AdAspera.dll)
#        GAME=... ./tools/orbit-tests.sh traffic             (one section alone; several names also work)
#        ORBIT_JOBS=8 GAME=... ./tools/orbit-tests.sh        (at most this many processes at once; 20 if not given)
# The sections (OrbitTests.Sections) run side by side, a process each. A section with a long table has several
# processes fly its rows (its shares) and one more, afterwards, print and check them all together (Rows.cs). A section
# that checks a time on the clock runs last, by itself. The output is in the sections' own order, then the total.
# Each process's output is kept in out/orbit-tests/<install>/run/.
set -euo pipefail
cd "$(dirname "$0")/.."
: "${GAME:?Set GAME to your Ostranauts install folder}"
M="$GAME/Ostranauts_Data/Managed"
B="$GAME/BepInEx/core"
CSC="${CSC:-$(ls -d "$(dirname "$(readlink -f "$(command -v dotnet)")")"/sdk/*/Roslyn/bincore/csc.dll | tail -1)}"
L=/usr/lib/mono/4.5
# One folder per game install, so a beta and a release are never mixed.
T="out/orbit-tests/$(printf %s "$GAME" | md5sum | cut -c1-8)"
rm -rf "$T"
mkdir -p "$T/run"
dotnet "$CSC" -nologo -nostdlib -noconfig -target:exe -optimize+ -langversion:7.3 -out:"$T/orbit-tests.exe" \
  -r:$L/mscorlib.dll -r:$L/System.dll -r:$L/System.Core.dll -r:"$M/netstandard.dll" \
  -r:"$M/Assembly-CSharp.dll" -r:"$M/UnityEngine.CoreModule.dll" \
  AdAspera/Tests/OrbitTests.cs AdAspera/Tests/Rows.cs AdAspera/Tests/HoldTests.cs AdAspera/Tests/ReleaseTests.cs AdAspera/Tests/CarryTests.cs AdAspera/Tests/AccurateTests.cs AdAspera/Tests/TrafficTests.cs AdAspera/Tests/ScrubberTests.cs AdAspera/Tests/KioskTests.cs AdAspera/Tests/AirTests.cs AdAspera/Tests/ViewTests.cs
cp out/AdAspera.dll "$B"/*.dll "$T"/
# The game's own libraries, but not its copy of the .NET core, which belongs to Unity's runtime.
for f in "$M"/*.dll; do
  case "$(basename "$f")" in mscorlib.dll|System.dll|System.*.dll|Mono.*.dll) ;; *) cp --update=none "$f" "$T"/ ;; esac
done

# The sections, from the program itself: name, shares, alone or beside.
plan=$(mono "$T/orbit-tests.exe" "$T/AdAspera.dll" plan)
names=() ; declare -A shares mode
while read -r name n how; do names+=("$name"); shares[$name]=$n; mode[$name]=$how; done <<< "$plan"
if [ $# -gt 0 ]; then
  for name in "$@"; do
    [ -n "${shares[$name]:-}" ] || { echo "No section \"$name\". Sections: ${names[*]}"; exit 2; }
  done
  wanted=" $* " ; all=("${names[@]}") ; names=()
  for name in "${all[@]}"; do case "$wanted" in *" $name "*) names+=("$name") ;; esac; done
fi

# Processes, at most $jobs at once. Each has a label, and code[label] holds how it ended.
jobs="${ORBIT_JOBS:-20}"
running=0
declare -A label code
trap 'left=$(jobs -rp); [ -z "$left" ] || kill $left 2>/dev/null || true' EXIT
trap 'exit 130' INT TERM
reap() {
  local pid="" rc=0
  wait -n -p pid || rc=$?
  code[${label[$pid]}]=$rc
  running=$((running - 1))
}
finish() { while [ $running -gt 0 ]; do reap; done; }
start() {   # start <label> <arguments for the program>
  while [ "$running" -ge "$jobs" ]; do reap; done
  mono "$T/orbit-tests.exe" "$T/AdAspera.dll" "${@:2}" > "$T/run/$1.log" 2>&1 &
  label[$!]=$1
  running=$((running + 1))
}

for name in "${names[@]}"; do
  if [ "${shares[$name]}" = 1 ] && [ "${mode[$name]}" != alone ]; then start "$name" "$name"; fi
done
for name in "${names[@]}"; do
  [ "${shares[$name]}" -gt 1 ] || continue
  for ((k = 1; k <= shares[$name]; k++)); do start "$name.$k" "$name" "$k/${shares[$name]}" "$T/run"; done
done
finish
for name in "${names[@]}"; do
  if [ "${shares[$name]}" -gt 1 ]; then start "$name" "$name" rows "$T/run"; fi
done
finish
for name in "${names[@]}"; do
  if [ "${mode[$name]}" = alone ]; then start "$name" "$name"; finish; fi
done

# What each section printed, less its own count, and the counts added up. A section that did not end as it should
# (stopped, no count, nothing checked, or a share of its rows not flown) is a failure of its own.
passed=0 ; failed=0 ; bad=()
for name in "${names[@]}"; do
  log="$T/run/$name.log" ; wrong=()
  for ((k = 1; shares[$name] > 1 && k <= shares[$name]; k++)); do
    rc="${code[$name.$k]:-missing}"
    if [ "$rc" != 0 ]; then
      wrong+=("share $k of ${shares[$name]} did not finish (exit code $rc)")
      cat "$T/run/$name.$k.log" || true
    fi
  done
  rc="${code[$name]:-missing}"
  count=$(tail -n 1 "$log" 2>/dev/null || true)
  if [[ "$count" =~ ^([0-9]+)\ passed,\ ([0-9]+)\ failed\.$ ]]; then
    p=${BASH_REMATCH[1]} ; f=${BASH_REMATCH[2]}
    head -n -2 "$log"
    passed=$((passed + p)) ; failed=$((failed + f))
    [ "$f" = 0 ] || bad+=("$name")
    [ $((p + f)) -gt 0 ] || wrong+=("it checked nothing")
    if [ "$rc" != $((f > 0)) ]; then wrong+=("exit code $rc with $f failed"); fi
  else
    cat "$log" 2>/dev/null || true
    wrong+=("it did not finish (exit code $rc, no count)")
  fi
  for w in "${wrong[@]}"; do echo "FAIL: section $name: $w"; failed=$((failed + 1)); done
  [ ${#wrong[@]} = 0 ] || bad+=("$name")
done
echo
[ ${#bad[@]} = 0 ] || echo "Failed in: $(printf '%s\n' "${bad[@]}" | uniq | paste -sd ' ')."
echo "$passed passed, $failed failed."
[ "$failed" = 0 ]
