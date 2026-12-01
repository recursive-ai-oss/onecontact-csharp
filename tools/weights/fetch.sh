#!/usr/bin/env bash
# usage: tools/weights/fetch.sh <output dir>
# Downloads the assets of the GitHub release named by ONECONTACT_WEIGHTS_RELEASE (repository GITHUB_REPOSITORY, or ONECONTACT_WEIGHTS_REPOSITORY)
# with the GitHub CLI into <output dir> and checks every file against the manifests of the packages: a missing, short or different file fails
# (exit 1), so nothing unchecked is ever embedded in a package. A release that does not exist exits 3, which a workflow may treat as "no weights".
# On success, when GITHUB_ENV is set, the variables the model builds and tests read are appended to it. ONECONTACT_REQUIRE_MODELS=1 makes the model
# tests fail instead of skipping when a weights file is not named.
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
# shellcheck source=tools/weights/lib.sh
. "$here/lib.sh"
[ "$#" -eq 1 ] || { echo "usage: fetch.sh <output dir>" >&2; exit 2; }
out=$1
release=${ONECONTACT_WEIGHTS_RELEASE:?set ONECONTACT_WEIGHTS_RELEASE to the name of the weights release}
repo=${ONECONTACT_WEIGHTS_REPOSITORY:-${GITHUB_REPOSITORY:?set GITHUB_REPOSITORY or ONECONTACT_WEIGHTS_REPOSITORY}}
mkdir -p "$out"
log=$(mktemp)
if ! gh release download "$release" --repo "$repo" --dir "$out" --clobber --pattern '*.onenlp' 2>"$log"; then
  if grep -qi 'release not found' "$log"; then
    echo "fetch: release $release does not exist in $repo" >&2
    rm -f "$log"
    exit 3
  fi
  cat "$log" >&2
  rm -f "$log"
  exit 1
fi
rm -f "$log"
verify_weights "$out"
if [ -n "${GITHUB_ENV:-}" ]; then
  # MSBuild and the tests need a path in the runner's own form (Git Bash writes /d/a/... on Windows).
  if command -v cygpath >/dev/null 2>&1; then out=$(cygpath -m "$out"); fi
  {
    echo "ONECONTACT_TIER1_WEIGHTS=$out"
    echo "ONECONTACT_MODELS_WEIGHTS=$out"
    echo "ONECONTACT_ACCURATE_WEIGHTS=$out"
    echo "ONECONTACT_TIER1_MODEL=$out/tier1.onenlp"
    echo "ONECONTACT_MODELS_MODEL=$out/models.onenlp"
    echo "ONECONTACT_ACCURATE_MODEL=$out/accurate.onenlp"
    echo "ONECONTACT_REQUIRE_MODELS=1"
  } >> "$GITHUB_ENV"
fi
