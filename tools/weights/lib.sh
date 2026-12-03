# shellcheck shell=bash
# Shared by the scripts in this folder. The weights of the two model packages that ship are listed in each package's weights.manifest.props
# (file name, size, sha256); those committed values are the only thing a downloaded or staged file is trusted by.

root=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)

# The packages that carry weights and ship (the accurate-tier package is a preview and is not fetched here), and the environment variable each one's build and tests read.
weight_packages="OneContact.Models.Tier1 OneContact.Models"

# manifest_rows <package>: prints "name size sha256" for each weight the package lists.
manifest_rows() {
  sed -n 's/.*Include="\([^"]*\)" *Size="\([0-9]*\)" *Sha256="\([0-9a-fA-F]*\)".*/\1 \2 \3/p' "$root/src/$1/weights.manifest.props"
}

sha256_of() {
  # sha256sum on Windows (Git Bash) prefixes the hash with a backslash when the path holds one; drop it.
  if command -v sha256sum >/dev/null 2>&1; then sha256sum "$1" | cut -d' ' -f1 | tr -d '\\'; else shasum -a 256 "$1" | cut -d' ' -f1; fi
}

size_of() { wc -c < "$1" | tr -d '[:space:]'; }

# verify_weights <dir>: fails (exit 1) unless every file the manifests list is in <dir> with the listed size and sha256. Extra files are ignored.
verify_weights() {
  local dir=$1 package name size sha got found=0
  for package in $weight_packages; do
    while read -r name size sha; do
      [ -n "$name" ] || continue
      found=$((found + 1))
      [ -f "$dir/$name" ] || { echo "weights: $name is missing from $dir" >&2; return 1; }
      got=$(size_of "$dir/$name")
      [ "$got" = "$size" ] || { echo "weights: $name has $got bytes, the manifest of $package lists $size" >&2; return 1; }
      got=$(sha256_of "$dir/$name")
      [ "$got" = "$(echo "$sha" | tr 'A-F' 'a-f')" ] || { echo "weights: $name has sha256 $got, the manifest of $package lists $sha" >&2; return 1; }
    done < <(manifest_rows "$package")
  done
  [ "$found" -eq 2 ] || { echo "weights: expected two weight files in the manifests, found $found" >&2; return 1; }
  echo "weights: $found files in $dir match the manifests"
}
