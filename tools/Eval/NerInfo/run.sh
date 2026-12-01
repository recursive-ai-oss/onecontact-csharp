#!/usr/bin/env bash
# Runs OneNLP 1.0's English entities (fast tier, then the distilled multilingual model) over the visible text of the extraction evaluation sets and
# scores person and organization against spaCy's transformer pipeline, as aggregate rows only.
#   usage: run.sh <tool dll> <work dir>
# Needs the stored reference predictions and visible text of the sets (BASELINES, default ~/onecontact/u18) and the frozen gold (FROZEN).
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
dll=${1:?tool dll}; work=${2:?work dir}
root=${ONECONTACT_EVAL:-$HOME/onecontact/eval/private}
frozen=${FROZEN:-$root/extraction/frozen}
base=${BASELINES:-$HOME/onecontact/u18}
web_set=${WEB_SET:-$root/extraction/web}
which=${WHICH:-"english multilingual"}
mkdir -p "$work"
for m in $which; do
  dotnet "$dll" ner "$base/web/in.jsonl" "$work/web-$m.chars.jsonl" "$m"
  dotnet "$dll" map "$web_set" "$work/web-$m.chars.jsonl" "$work/web-$m.jsonl"
  dotnet "$dll" ner "$base/ugc/in.jsonl" "$work/text-$m.jsonl" "$m"
done
for set in web text; do
  gold=$frozen/gold-$([ $set = web ] && echo web || echo ugc).jsonl
  b=$base/$([ $set = web ] && echo web || echo ugc)
  args=(--gold "$gold" --mentions text --pred "spacy=$b/spacy.jsonl" --produces spacy=person,org)
  for m in $which; do args+=(--pred "onenlp-$m=$work/$set-$m.jsonl" --produces "onenlp-$m=person,org"); done
  python3 "$here/../score-extraction.py" "${args[@]}" --reference spacy --json "$work/scores-$set.json"
done
