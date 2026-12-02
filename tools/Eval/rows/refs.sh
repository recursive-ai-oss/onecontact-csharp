#!/usr/bin/env bash
# Runs the reference systems over every frozen evaluation set in sets.tsv and writes one prediction file per system, for the trained-row table.
#
#   usage: refs.sh <output directory> [status ...]        (default statuses: every set but the retired ones)
#
# Layout: <output>/<set key>/<kind>-<country>/
#   address sets: libpostal.jsonl, senzing.jsonl                      (no country given)
#                 libpostal-country-text.jsonl, senzing-country-text.jsonl   (the country's English name appended, see run-libpostal.py)
#   name sets:    names/probablepeople.jsonl, nameparser.jsonl, cleanco.jsonl, versions.json
# then <output>/refs.sha256 (every file's SHA-256) and <output>/reuse.tsv (whether each no-country file equals the one stored with the set).
# The reference systems are only run. Predictions are as private as the sets: they hold item text and stay where the sets are.
#
# Environment: ONECONTACT_EVAL (private evaluation root), ONECONTACT_ORACLES (oracle installs), PARALLEL (parallel runs, default 4).
# The libpostal, names and spaCy installs are run through an interpreter given by LP_PYTHON / NAMES_PYTHON; when an install has lost its
# own interpreter, the matching uv-managed CPython is used with the install's site-packages on PYTHONPATH (same minor version).
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
repo=$(cd "$here/../../.." && pwd)
out=${1:?output directory}; shift || true
statuses=${*:-"gating gating-hinted touched superseded"}
root=${ONECONTACT_EVAL:-$HOME/onecontact/eval/private}
oracles=${ONECONTACT_ORACLES:-$HOME/onecontact/oracles}
jobs=${PARALLEL:-4}
uvpy=$HOME/.local/share/uv/python
lp=$oracles/libpostal
lpenv=$lp/mamba/envs/lp
mkdir -p "$out"

run_lp() { # gold out data-dir mode
  if [ -x "$lpenv/bin/python" ]; then
    PATH=$lpenv/bin:$PATH python "$repo/tools/Oracles/LibPostal/run-libpostal.py" "$1" "$2" "$3" ${4:-} > /dev/null
  else
    LD_LIBRARY_PATH=$lpenv/lib PYTHONPATH=$lpenv/lib/python3.12/site-packages \
      "$uvpy/cpython-3.12-linux-x86_64-gnu/bin/python3.12" "$repo/tools/Oracles/LibPostal/run-libpostal.py" "$1" "$2" "$3" ${4:-} > /dev/null
  fi
}
run_names() { # gold out-dir
  if [ -x "$oracles/names-venv/bin/python" ]; then
    "$oracles/names-venv/bin/python" -W ignore "$repo/tools/Oracles/Names/run-eval-names.py" "$1" "$2" > /dev/null
  else
    PYTHONPATH=$oracles/names-venv/lib/python3.13/site-packages \
      "$uvpy/cpython-3.13-linux-x86_64-gnu/bin/python3.13" -W ignore "$repo/tools/Oracles/Names/run-eval-names.py" "$1" "$2" > /dev/null
  fi
}

if [ "${ONE:-}" ]; then # worker mode: ONE="key dir kind cc"
  read -r key dir kind cc <<< "$ONE"
  case "$kind" in address|name) ;; *) exit 0;; esac
  d=$out/$key/$kind-$cc; mkdir -p "$d"
  if [ "$kind" = address ]; then
    g=$root/$dir/gold-address-$cc.jsonl
    run_lp "$g" "$d/libpostal.jsonl" "$lp/data-base"
    run_lp "$g" "$d/senzing.jsonl" "$lp/data-senzing"
    run_lp "$g" "$d/libpostal-country-text.jsonl" "$lp/data-base" country-text
    run_lp "$g" "$d/senzing-country-text.jsonl" "$lp/data-senzing" country-text
  else
    mkdir -p "$d/names"
    run_names "$root/$dir/gold-name-$cc.jsonl" "$d/names"
  fi
  echo "done $key $kind $cc"
  exit 0
fi

# The driver: one worker per set file.
grep -v '^#' "$here/sets.tsv" | tail -n +2 | while IFS=$'\t' read -r key dir kind cc n h status note; do
  case " $statuses " in *" $status "*) case "$kind" in address|name) printf "%s %s %s %s\n" "$key" "$dir" "$kind" "$cc";; esac;; esac
done > "$out/todo.txt"
export out root oracles uvpy lp lpenv repo here
xargs -P "$jobs" -I{} env ONE="{}" bash "$here/refs.sh" "$out" < "$out/todo.txt"

# Hashes, and the comparison with the predictions stored next to the sets by the earlier runs.
( cd "$out" && find . -name '*.jsonl' -o -name versions.json | sort | xargs sha256sum > refs.sha256 )
: > "$out/reuse.tsv"
while read -r key dir kind cc; do
  d=$out/$key/$kind-$cc
  if [ "$kind" = address ]; then pairs="libpostal.jsonl:libpostal-address.jsonl senzing.jsonl:senzing-address.jsonl"; else pairs="names/probablepeople.jsonl:names/probablepeople.jsonl names/nameparser.jsonl:names/nameparser.jsonl names/cleanco.jsonl:names/cleanco.jsonl"; fi
  for p in $pairs; do
    new=${p%%:*}; old=${p##*:}
    stored=""
    for c in "$root/$dir/pred-$cc/$old" "$root/$dir/pred-$kind-$cc/$old"; do [ -f "$c" ] && stored=$c && break; done
    if [ -z "$stored" ]; then echo -e "$key\t$kind\t$cc\t$new\tno-stored-file" >> "$out/reuse.tsv"
    elif cmp -s "$d/$new" "$stored"; then echo -e "$key\t$kind\t$cc\t$new\tidentical" >> "$out/reuse.tsv"
    else echo -e "$key\t$kind\t$cc\t$new\tDIFFERS" >> "$out/reuse.tsv"; fi
  done
done < "$out/todo.txt"
echo "sets: $(wc -l < "$out/todo.txt"); files: $(wc -l < "$out/refs.sha256")"
cut -f5 "$out/reuse.tsv" | sort | uniq -c
