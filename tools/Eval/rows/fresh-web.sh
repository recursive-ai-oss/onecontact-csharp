#!/usr/bin/env bash
# Runs the references and our configurations over the fresh extraction WEB set and scores them once (aggregate JSON/text only).
#   usage: fresh-web.sh <output directory>
# Environment: BIN (built Eval tools: Extract, ExtractMixed, NerInfo), WEIGHTS, ONECONTACT_EVAL, DOTNET.
# Steps: reference predictions (libphonenumber jar, Recognizers, spaCy: tools/Eval/extraction/run-baselines.sh; OneNLP 1.0 NER as information),
# ours (rules, tier1, models, accurate+models) with the stored page list, a hash comparison of the four, then the scorer per reference.
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
out=${1:?output directory}
: "${BIN:?}" "${WEIGHTS:?}"
root=${ONECONTACT_EVAL:-$HOME/onecontact/eval/private}
fz=$root/fresh2/extraction/frozen/web
set_dir=$root/fresh2/extraction/web
dn=${DOTNET:-dotnet}
mkdir -p "$out"
cp "$fz/gold-web.jsonl" "$out/gold.jsonl"
printf '#!/usr/bin/env bash\nexec %s %s "$@"\n' "$dn" "$BIN/Extract/RecursiveAI.OneContact.Eval.dll" > "$out/eval-extract"; chmod +x "$out/eval-extract"
EVAL_EXTRACT=$out/eval-extract bash "$here/../extraction/run-baselines.sh" web "$set_dir" "$out"
python3 -c "
import json
for l in open('$out/gold.jsonl'): print(json.loads(l)['id'])" > "$out/web.ids"
for m in english multilingual; do
  "$dn" "$BIN/NerInfo/RecursiveAI.OneContact.Eval.dll" ner "$out/in.jsonl" "$out/ner-$m.chars.jsonl" "$m"
  "$dn" "$BIN/NerInfo/RecursiveAI.OneContact.Eval.dll" map "$set_dir" "$out/ner-$m.chars.jsonl" "$out/ner-$m.jsonl"
done
t=$BIN/Extract/RecursiveAI.OneContact.Eval.dll; m=$BIN/ExtractMixed/RecursiveAI.OneContact.Eval.dll
env -u ONECONTACT_TIER1_MODEL -u ONECONTACT_MODELS_MODEL -u ONECONTACT_ACCURATE_MODEL "$dn" "$t" ours-web "$set_dir" "$out/ours-rules.jsonl" --ids "$out/web.ids" > /dev/null
ONECONTACT_TIER1_MODEL=$WEIGHTS/tier1/tier1.onenlp "$dn" "$t" ours-web "$set_dir" "$out/ours-tier1.jsonl" --ids "$out/web.ids" > /dev/null
ONECONTACT_MODELS_MODEL=$WEIGHTS/models/models.onenlp "$dn" "$t" ours-web "$set_dir" "$out/ours-models.jsonl" --ids "$out/web.ids" > /dev/null
ONECONTACT_MODELS_MODEL=$WEIGHTS/models/models.onenlp ONECONTACT_ACCURATE_MODEL=$WEIGHTS/accurate/accurate.onenlp "$dn" "$m" ours-web "$set_dir" "$out/ours-accurate.jsonl" --ids "$out/web.ids" > /dev/null
( cd "$out" && sha256sum ours-*.jsonl > ours.sha256; sha256sum jar.jsonl mstext.jsonl spacy.jsonl ner-*.jsonl > refs.sha256 )
cut -c1-12 "$out/ours.sha256"
score() { # mentions reference [extra args]
  local mentions=$1 ref=$2; shift 2
  python3 "$here/../score-extraction.py" --gold "$out/gold.jsonl" --mentions "$mentions" \
    --pred "rules=$out/ours-rules.jsonl" --pred "tier1=$out/ours-tier1.jsonl" --pred "models=$out/ours-models.jsonl" --pred "accurate=$out/ours-accurate.jsonl" \
    --pred "libphonenumber=$out/jar.jsonl" --produces libphonenumber=phone \
    --pred "recognizers=$out/mstext.jsonl" --produces recognizers=phone,email,website \
    --pred "spacy=$out/spacy.jsonl" --produces spacy=person,org \
    --pred "onenlp-english=$out/ner-english.jsonl" --produces onenlp-english=person,org \
    --pred "onenlp-multilingual=$out/ner-multilingual.jsonl" --produces onenlp-multilingual=person,org \
    --reference "$ref" --json "$out/scores-web-$mentions-$ref.json" > "$out/scores-web-$mentions-$ref.txt"
}
for ref in libphonenumber recognizers spacy rules; do score text "$ref"; done
score all rules
echo done
