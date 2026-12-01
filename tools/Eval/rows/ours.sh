#!/usr/bin/env bash
# Runs our parsers over every frozen set file in sets.tsv whose status is gating, with the shipped weights, and writes one prediction file per configuration.
#
#   usage: ours.sh <output directory> [status ...]        (default statuses: gating gating-hinted)
#
# Layout: <output>/<set key>/<kind>-<country>/
#   address sets: models-address.jsonl, models-hint-address.jsonl      rules first, then the Tier 1 + Tier 2 model (`.Models`), without and with the country hint
#                 accurate-address.jsonl, accurate-hint-address.jsonl   the accurate tier alone (information)
#                 mixed-address.jsonl, mixed-hint-address.jsonl         `.Models` and `.Models.Accurate` both referenced
#   name sets:    models-name.jsonl, tier1-name.jsonl (US and Canada only), accurate-name.jsonl, mixed-name.jsonl
# then <output>/ours.sha256, and <output>/mixed-vs-models.tsv: whether the mixed configuration's address and name files equal the `.Models` files.
#
# Environment: KINDS ("address", "name" or both, default both), BIN (a directory holding the tools built from tools/Eval/{Rules,Models,ModelsAccurate,ModelsMixed}, one folder each), WEIGHTS (a directory with
# tier1/tier1.onenlp, models/models.onenlp, accurate/accurate.onenlp), ONECONTACT_EVAL, PARALLEL (default 4), DOTNET.
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
out=${1:?output directory}; shift || true
statuses=${*:-"gating gating-hinted"}
root=${ONECONTACT_EVAL:-$HOME/onecontact/eval/private}
: "${BIN:?}" "${WEIGHTS:?}"
dn=${DOTNET:-dotnet}
jobs=${PARALLEL:-4}
mkdir -p "$out"
tool() { echo "$BIN/$1/RecursiveAI.OneContact.Eval.$1.dll"; }

if [ "${ONE:-}" ]; then
  read -r key dir kind cc <<< "$ONE"
  d=$out/$key/$kind-$cc; mkdir -p "$d"
  [ -f "$d/.done" ] && exit 0   # a set already finished by an earlier chunk of the run
  fast=$WEIGHTS/models/models.onenlp; acc=$WEIGHTS/accurate/accurate.onenlp; t1=$WEIGHTS/tier1/tier1.onenlp
  if [ "$kind" = address ]; then
    g=$root/$dir/gold-address-$cc.jsonl
    ONECONTACT_MODELS_MODEL=$fast "$dn" "$(tool Models)" address "$g" "$d/models-address.jsonl" > /dev/null
    ONECONTACT_MODELS_MODEL=$fast "$dn" "$(tool Models)" address "$g" "$d/models-hint-address.jsonl" hint > /dev/null
    ONECONTACT_ACCURATE_MODEL=$acc "$dn" "$(tool ModelsAccurate)" address "$g" "$d/accurate-address.jsonl" > /dev/null
    ONECONTACT_ACCURATE_MODEL=$acc "$dn" "$(tool ModelsAccurate)" address "$g" "$d/accurate-hint-address.jsonl" hint > /dev/null
    ONECONTACT_MODELS_MODEL=$fast ONECONTACT_ACCURATE_MODEL=$acc "$dn" "$(tool ModelsMixed)" address "$g" "$d/mixed-address.jsonl" > /dev/null
    ONECONTACT_MODELS_MODEL=$fast ONECONTACT_ACCURATE_MODEL=$acc "$dn" "$(tool ModelsMixed)" address "$g" "$d/mixed-hint-address.jsonl" hint > /dev/null
    if [ "$cc" = US ] || [ "$cc" = CA ]; then
      ONECONTACT_TIER1_MODEL=$t1 "$dn" "$(tool Models)" address "$g" "$d/tier1-address.jsonl" > /dev/null
      ONECONTACT_TIER1_MODEL=$t1 "$dn" "$(tool Models)" address "$g" "$d/tier1-hint-address.jsonl" hint > /dev/null
    fi
  else
    g=$root/$dir/gold-name-$cc.jsonl
    ONECONTACT_MODELS_MODEL=$fast "$dn" "$(tool Models)" name "$g" "$d/models-name.jsonl" > /dev/null
    ONECONTACT_ACCURATE_MODEL=$acc "$dn" "$(tool ModelsAccurate)" name "$g" "$d/accurate-name.jsonl" > /dev/null
    ONECONTACT_MODELS_MODEL=$fast ONECONTACT_ACCURATE_MODEL=$acc "$dn" "$(tool ModelsMixed)" name "$g" "$d/mixed-name.jsonl" > /dev/null
    if [ "$cc" = US ] || [ "$cc" = CA ]; then
      ONECONTACT_TIER1_MODEL=$t1 "$dn" "$(tool Models)" name "$g" "$d/tier1-name.jsonl" > /dev/null
    fi
  fi
  touch "$d/.done"; echo "done $key $kind $cc"
  exit 0
fi

grep -v '^#' "$here/sets.tsv" | tail -n +2 | while IFS=$'\t' read -r key dir kind cc n h status note; do
  case " $statuses " in *" $status "*) case " ${KINDS:-address name} " in *" $kind "*) printf '%s %s %s %s\n' "$key" "$dir" "$kind" "$cc";; esac;; esac
done > "$out/todo.txt"
export out root BIN WEIGHTS dn here
xargs -P "$jobs" -I{} env ONE="{}" bash "$here/ours.sh" "$out" < "$out/todo.txt"
( cd "$out" && find . -name '*.jsonl' | sort | xargs sha256sum > ours.sha256 )
: > "$out/mixed-vs-models.tsv"
while read -r key dir kind cc; do
  d=$out/$key/$kind-$cc
  if [ "$kind" = address ]; then pairs="address hint-address"; else pairs="name"; fi
  for p in $pairs; do
    if cmp -s "$d/models-$p.jsonl" "$d/mixed-$p.jsonl"; then r=identical; else r=DIFFERS; fi
    echo -e "$key\t$kind\t$cc\t$p\t$r" >> "$out/mixed-vs-models.tsv"
  done
done < "$out/todo.txt"
cut -f5 "$out/mixed-vs-models.tsv" | sort | uniq -c
