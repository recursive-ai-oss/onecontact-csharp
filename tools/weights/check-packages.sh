#!/usr/bin/env bash
# usage: tools/weights/check-packages.sh <package dir> <weights dir>
# For each model package in <package dir>, checks that the assembly inside embeds the weight file its manifest lists, byte for byte (the weights are
# embedded as uncompressed resources), so a package built without its weights, or with other ones, never goes out.
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
# shellcheck source=tools/weights/lib.sh
. "$here/lib.sh"
[ "$#" -eq 2 ] || { echo "usage: check-packages.sh <package dir> <weights dir>" >&2; exit 2; }
packages=$1; weights=$2
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
for package in $weight_packages; do
  # "[0-9]*" keeps RecursiveAI.OneContact.Models from matching the packages named RecursiveAI.OneContact.Models.Tier1 and .Accurate.
  nupkg=$(find "$packages" -maxdepth 1 -name "RecursiveAI.$package.[0-9]*.nupkg" | head -1)
  [ -n "$nupkg" ] || { echo "check-packages: no package for $package in $packages" >&2; exit 1; }
  name=$(manifest_rows "$package" | cut -d' ' -f1)
  unzip -q -o "$nupkg" 'lib/*/*.dll' -d "$work/$package"
  dll=$(find "$work/$package/lib" -name "RecursiveAI.$package.dll" | head -1)
  python3 - "$dll" "$weights/$name" "$package" <<'PY'
import sys
dll, weights, package = sys.argv[1:4]
with open(weights, 'rb') as f:
    w = f.read()
with open(dll, 'rb') as f:
    d = f.read()
if d.find(w) < 0:
    sys.exit(f"{package}: the assembly does not embed {weights}")
print(f"{package}: embeds {len(w)} bytes of the weights")
PY
done
