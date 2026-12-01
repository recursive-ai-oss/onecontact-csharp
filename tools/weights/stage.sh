#!/usr/bin/env bash
# usage: tools/weights/stage.sh <output dir> <tier1.onenlp> <models.onenlp> <accurate.onenlp>
# Copies the three weight files into <output dir>, which must not exist yet, after checking each against the manifest of its package, and writes
# SHA256SUMS beside them. Upload the files of that directory as the assets of the GitHub release named by ONECONTACT_WEIGHTS_RELEASE in
# the workflows; the workflows fetch them with tools/weights/fetch.sh and check them against the manifests again.
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
# shellcheck source=tools/weights/lib.sh
. "$here/lib.sh"
[ "$#" -eq 4 ] || { sed -n '2,6p' "$0" | sed 's/^# \{0,1\}//' >&2; exit 2; }
out=$1; shift
[ ! -e "$out" ] || { echo "stage: $out exists" >&2; exit 2; }
mkdir -p "$out"
i=0
for package in $weight_packages; do
  i=$((i + 1))
  src=${!i}
  name=$(manifest_rows "$package" | cut -d' ' -f1)
  cp "$src" "$out/$name"
done
verify_weights "$out"
( cd "$out" && for f in *.onenlp; do printf '%s  %s\n' "$(sha256_of "$f")" "$f"; done > SHA256SUMS )
cat "$out/SHA256SUMS"
