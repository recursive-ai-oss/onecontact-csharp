#!/usr/bin/env bash
# Runs our extractor over the frozen extraction sets with the shipped weights, in each configuration, and scores it next to the stored reference predictions.
#
#   usage: extract.sh <output directory>
# Configurations: rules (no model package), tier1, models (`.Models`), accurate (`.Models` and `.Models.Accurate` both referenced; the accurate tier
# reads running text). The model's default span cut is used: nothing is tuned on the sets.
# Writes <out>/<set>-<config>.jsonl and, per set, the scorer's JSON for the references that produce each type (<out>/scores-<set>-<mentions>-<reference>.json).
#
# Environment: BIN (the built tools, one folder each: Extract, ExtractMixed), WEIGHTS, REFS (the reference prediction folder of refs.sh, with extraction/), ONECONTACT_EVAL, DOTNET.
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
out=${1:?output directory}
: "${BIN:?}" "${WEIGHTS:?}" "${REFS:?}"
root=${ONECONTACT_EVAL:-$HOME/onecontact/eval/private}
frozen=$root/extraction/frozen
web_set=${WEB_SET:-$root/extraction/web}
base=${BASELINES:-$HOME/onecontact/u18}
dn=${DOTNET:-dotnet}
mkdir -p "$out"
t=$BIN/Extract/RecursiveAI.OneContact.Eval.dll
m=$BIN/ExtractMixed/RecursiveAI.OneContact.Eval.dll
python3 -c "
import json, sys
for l in open(sys.argv[1]): print(json.loads(l)['id'])" "$frozen/gold-web.jsonl" > "$out/web.ids"

run() { # tool config set(web|text)
  local tool=$1 cfg=$2 set=$3
  if [ "$set" = web ]; then "$dn" "$tool" ours-web "$web_set" "$out/$set-$cfg.jsonl" --ids "$out/web.ids" > /dev/null
  else "$dn" "$tool" ours-text "$base/ugc/in.jsonl" "$out/$set-$cfg.jsonl" > /dev/null; fi
}
for set in web text; do
  env -u ONECONTACT_TIER1_MODEL -u ONECONTACT_MODELS_MODEL -u ONECONTACT_ACCURATE_MODEL "$dn" "$t" $([ $set = web ] && echo "ours-web $web_set $out/$set-rules.jsonl --ids $out/web.ids" || echo "ours-text $base/ugc/in.jsonl $out/$set-rules.jsonl") > /dev/null
  ONECONTACT_TIER1_MODEL=$WEIGHTS/tier1/tier1.onenlp run "$t" tier1 $set
  ONECONTACT_MODELS_MODEL=$WEIGHTS/models/models.onenlp run "$t" models $set
  ONECONTACT_MODELS_MODEL=$WEIGHTS/models/models.onenlp ONECONTACT_ACCURATE_MODEL=$WEIGHTS/accurate/accurate.onenlp run "$m" accurate $set
done

score() { # set gold mentions refdir-in-REFS reference
  local set=$1 gold=$2 mentions=$3 r=$REFS/extraction/$4 ref=$5
  local args=(--gold "$gold" --mentions "$mentions")
  for c in rules tier1 models accurate; do args+=(--pred "$c=$out/$set-$c.jsonl"); done
  if [ "$mentions" = text ]; then
    args+=(--pred "libphonenumber=$r/jar.jsonl" --produces libphonenumber=phone
           --pred "recognizers=$r/mstext.jsonl" --produces recognizers=phone,email,website
           --pred "spacy=$r/spacy.jsonl" --produces spacy=person,org)
  fi
  python3 "$here/../score-extraction.py" "${args[@]}" --reference "$ref" --json "$out/scores-$set-$mentions-$ref.json" > "$out/scores-$set-$mentions-$ref.txt"
}
for ref in libphonenumber recognizers spacy rules; do
  score web "$frozen/gold-web.jsonl" text web "$ref"
  score text "$frozen/gold-ugc.jsonl" text ugc "$ref"
done
score web "$frozen/gold-web.jsonl" all web rules
score text "$frozen/gold-ugc.jsonl" all ugc rules
( cd "$out" && sha256sum web-*.jsonl text-*.jsonl > extraction.sha256 )
echo done
