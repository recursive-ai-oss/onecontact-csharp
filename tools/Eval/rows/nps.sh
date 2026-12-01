#!/usr/bin/env bash
# Runs NameParserSharp (a released package, only executed) over every name set in sets.tsv and writes names/nps.jsonl beside the other references' predictions
# (the same {"id", "parts"} lines as nameparser.jsonl), for the information row "person tokens vs NameParserSharp".
#
#   usage: nps.sh <refs directory> [status ...]        (default statuses: gating gating-hinted)
#
# Environment: BIN (a directory holding the built tools/Oracles/Names tool as Names/RecursiveAI.OneContact.Oracles.Names.dll), ONECONTACT_EVAL, DOTNET.
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
refs=${1:?refs directory}; shift || true
statuses=${*:-"gating gating-hinted"}
root=${ONECONTACT_EVAL:-$HOME/onecontact/eval/private}
: "${BIN:?}"
dn=${DOTNET:-dotnet}
grep -v '^#' "$here/sets.tsv" | tail -n +2 | while IFS=$'\t' read -r key dir kind cc n h status note; do
  [ "$kind" = name ] || continue
  case " $statuses " in *" $status "*) ;; *) continue;; esac
  mkdir -p "$refs/$key/name-$cc/names"
  "$dn" "$BIN/Names/RecursiveAI.OneContact.Oracles.Names.dll" nps "$root/$dir/gold-name-$cc.jsonl" "$refs/$key/name-$cc/names/nps.jsonl"
  echo "done $key $cc"
done
