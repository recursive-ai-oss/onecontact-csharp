#!/usr/bin/env bash
# Installs, or repairs, the black-box reference systems that the evaluation and parity tools run. They are only installed and executed; their
# installed files are never read.
#
#   usage: install.sh [jdk] [jars] [names] [spacy] [libpostal]        (default: all of them)
#   environment: ONECONTACT_ORACLES   install root (default $HOME/onecontact/oracles)
#
# Layout under the root:
#   jdk/jdk-21.0.13+9, jdk/current     Temurin 21.0.13+9 (Adoptium release archive, checked against Adoptium's published SHA-256)
#   libphonenumber/9.0.43/*.jar        libphonenumber 9.0.43 and its geocoder, carrier and prefix-mapper jars (Maven Central), deps/json-20240303.jar
#   libaddressinput/81eb9628/common.jar  built on the machine from the pinned data-repository archive; verified here, built by tools/Oracles/Addresses/build-oracle.sh
#   names-venv                         python-nameparser 2.8.2, probablepeople 0.5.6, cleanco 2.3 at the wheel hashes of Names/requirements-main.txt
#   spacy-venv, spacy-wheels           spaCy 3.8.18, spacy-transformers, CPU torch, en_core_web_trf 3.8.0 (wheel hash below)
#   libpostal                          micromamba 2.10.0, libpostal 1.1.4 (conda-forge build h96aee8b_0) with postal 1.1.10, parser data in data-base / data-senzing
#
# Each step first checks what is there and only installs what is missing or fails its hash, so it is also the repair after a directory loses
# its executables. Afterwards `install.sh` prints one version line per system.
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
root=${ONECONTACT_ORACLES:-$HOME/onecontact/oracles}
steps=${*:-jdk jars names spacy libpostal}
mkdir -p "$root"

JDK_VERSION=21.0.13+9
JDK_ARCHIVE=OpenJDK21U-jdk_x64_linux_hotspot_21.0.13_9.tar.gz
JDK_URL=https://github.com/adoptium/temurin21-binaries/releases/download/jdk-21.0.13%2B9/$JDK_ARCHIVE
SPACY_MODEL_SHA256=272a31e9d8530d1e075351d30a462d7e80e31da23574f1b274e200f3fff35bf5
MICROMAMBA_SHA256=9a97976244929bbae28fb1fae504e74a3e7e6d1932870e3a03321f01b7fbd07b

check_sha() { echo "$2  $1" | sha256sum -c --quiet -; }

install_jdk() {
  if [ -x "$root/jdk/current/bin/java" ] && "$root/jdk/current/bin/java" -version 2>&1 | grep -q "21.0.13"; then echo "jdk: present"; return; fi
  mkdir -p "$root/jdk" && cd "$root/jdk"
  [ -f "$JDK_ARCHIVE" ] || curl -sSL -o "$JDK_ARCHIVE" "$JDK_URL"
  want=$(curl -sSL "$JDK_URL.sha256.txt" | cut -d' ' -f1)
  check_sha "$JDK_ARCHIVE" "$want"
  rm -rf "jdk-$JDK_VERSION" && mkdir "jdk-$JDK_VERSION"
  tar -xzf "$JDK_ARCHIVE" -C "jdk-$JDK_VERSION" --strip-components=1
  ln -sfn "jdk-$JDK_VERSION" current
  echo "jdk: installed, archive sha256 $want"
}

verify_jars() {
  cd "$root"
  sha256sum -c --quiet - <<'E'
54a0d94c662cbbd766e0c28ef54dc40c54af6604f7e7de431cc12ac9f42caf36  libphonenumber/9.0.43/libphonenumber-9.0.43.jar
20b23b32b6b7002962c40df53c07bc950187f987204845e91c958c9fcbe7e889  libphonenumber/9.0.43/geocoder-3.43.jar
106c19547a755ba0c4c44d84ff936e3fcc111771112c3cd649b5c3eaae3cf4a9  libphonenumber/9.0.43/carrier-2.43.jar
0107c1569f81f7739ad889f0ed3713d30920ffe4084912c09bf7dd377b3d3696  libphonenumber/9.0.43/prefixmapper-3.43.jar
3cf6cd6892e32e2b4c1c39e0f52f5248a2f5b37646fdfbb79a66b46b618414ed  deps/json-20240303.jar
dafcc8caee00048a2525cbd8b002bc6117e760f1594c2a99367e8849a68b7292  libaddressinput/81eb9628/common.jar
E
  echo "jars: all six match their pinned SHA-256"
}

install_names() {
  if [ -x "$root/names-venv/bin/python" ] && "$root/names-venv/bin/python" -c "import nameparser, probablepeople, cleanco" 2>/dev/null; then echo "names: present"; return; fi
  bash "$here/Names/setup-oracles.sh" "$root/names-venv"
}

install_spacy() {
  if [ -x "$root/spacy-venv/bin/python" ] && "$root/spacy-venv/bin/python" -c "import spacy, en_core_web_trf" 2>/dev/null; then echo "spacy: present"; return; fi
  venv=$root/spacy-venv
  wheel=$root/spacy-wheels/en_core_web_trf-3.8.0-py3-none-any.whl
  mkdir -p "$root/spacy-wheels"
  [ -f "$wheel" ] || curl -sSL -o "$wheel" "https://github.com/explosion/spacy-models/releases/download/en_core_web_trf-3.8.0/en_core_web_trf-3.8.0-py3-none-any.whl"
  check_sha "$wheel" "$SPACY_MODEL_SHA256"
  uv venv --clear --python 3.13 "$venv"
  uv pip install --python "$venv/bin/python" torch --index-url https://download.pytorch.org/whl/cpu
  uv pip install --python "$venv/bin/python" "spacy==3.8.18" "spacy-transformers"
  uv pip install --python "$venv/bin/python" "$wheel"
}

install_libpostal() {
  lp=$root/libpostal
  if [ -x "$lp/mamba/envs/lp/bin/python" ] && PATH=$lp/mamba/envs/lp/bin:$PATH python -c "import postal" 2>/dev/null; then echo "libpostal: present"; return; fi
  mkdir -p "$lp" && cd "$lp"
  export MAMBA_ROOT_PREFIX=$lp/mamba
  [ -f mm.tar.bz2 ] || curl -sSL https://micro.mamba.pm/api/micromamba/linux-64/2.10.0 -o mm.tar.bz2
  check_sha mm.tar.bz2 "$MICROMAMBA_SHA256"
  mkdir -p mm && tar -xjf mm.tar.bz2 -C mm bin/micromamba
  rm -rf "$MAMBA_ROOT_PREFIX/envs/lp"
  ./mm/bin/micromamba create -y -p "$MAMBA_ROOT_PREFIX/envs/lp" -c conda-forge --override-channels "libpostal=1.1.4=h96aee8b_0" "postal=1.1.10" "python=3.12"
  # The parser data (Libpostal's own, and Senzing's 1.2.0 parser) is fetched by LibPostal/setup.sh; it is kept across a repair.
  [ -d data-base/address_parser ] && [ -d data-senzing/address_parser ] || bash "$here/LibPostal/setup.sh" "$lp"
}

for s in $steps; do
  case $s in
    jdk) install_jdk;; jars) verify_jars;; names) install_names;; spacy) install_spacy;; libpostal) install_libpostal;;
    *) echo "unknown step $s" >&2; exit 2;;
  esac
done

echo "== versions"
[ -x "$root/jdk/current/bin/java" ] && "$root/jdk/current/bin/java" -version 2>&1 | head -1
[ -x "$root/names-venv/bin/python" ] && "$root/names-venv/bin/python" -W ignore -c "from importlib import metadata as m; print({p: m.version(p) for p in ('nameparser','probablepeople','cleanco')})"
[ -x "$root/spacy-venv/bin/python" ] && "$root/spacy-venv/bin/python" -c "from importlib import metadata as m; print({p: m.version(p) for p in ('spacy','spacy-transformers','torch','en-core-web-trf')})"
[ -x "$root/libpostal/mamba/envs/lp/bin/python" ] && PATH=$root/libpostal/mamba/envs/lp/bin:$PATH python -c "from importlib import metadata as m; print({'postal': m.version('postal')})"
true
