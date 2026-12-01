#!/usr/bin/env bash
# usage: tools/bench/model-load.sh <label>      (ONECONTACT_WEIGHTS names the folder with tier1/, models/ and accurate/)
# For each model package tier, three fresh processes: model load time, first address, name and extraction calls, and the process's peak
# resident set (from the operating system's time tool, which counts the runtime and the harness too). Results: $ONECONTACT_WORK/bench/results/<label>/model-load.txt.
set -uf
cd "$(dirname "$0")/../.."
. tools/bench/env.sh
export DOTNET_PROCESSOR_COUNT=4
label=$1
OUT=${ONECONTACT_WORK:-$HOME/onecontact/work}/bench/results/$label
mkdir -p "$OUT"
DLL="${SNAP:-$ONECONTACT_ARTIFACTS/$(basename "$PWD")/bin/OneContact.Bench/release}/RecursiveAI.OneContact.Bench.dll"
if [ "$(uname)" = Darwin ]; then TIMEV="/usr/bin/time -l"; else TIMEV="/usr/bin/time -v"; fi
peak() { if [ "$(uname)" = Darwin ]; then awk '/maximum resident set size/ {printf "%.0f", $1/1048576}' "$1"; else awk -F: '/Maximum resident set size/ {printf "%.0f", $2/1024}' "$1"; fi; }
: > "$OUT/model-load.txt"
for tier in tier1 models accurate; do
  for i in 1 2 3; do
    line=$($TIMEV dotnet "$DLL" model-first-use $tier 2> "$OUT/t.tmp")
    echo "$line | $(peak "$OUT/t.tmp") MB peak resident |" >> "$OUT/model-load.txt"
  done
done
rm -f "$OUT/t.tmp"
cat "$OUT/model-load.txt"
