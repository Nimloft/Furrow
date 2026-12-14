#!/usr/bin/env bash
# Generate Furrow's update signing key into OUT_DIR (keep it outside the repo).
#
#   scripts/release-keys.sh OUT_DIR
#
# Produces:
#   update.key       Ed25519 private key, PKCS#8 PEM (secret)
#   update-key.pub   Ed25519 public key, SPKI PEM
#
# Refuses to overwrite existing files. The private key is never printed.
set -euo pipefail

if [ $# -ne 1 ]; then
  echo "usage: $0 OUT_DIR" >&2
  exit 2
fi
out=$1
files=(update.key update-key.pub)

umask 077
mkdir -p "$out"
chmod 700 "$out"
for f in "${files[@]}"; do
  if [ -e "$out/$f" ]; then
    echo "refusing to overwrite existing file: $out/$f" >&2
    exit 1
  fi
done

openssl genpkey -algorithm ed25519 -out "$out/update.key"
openssl pkey -in "$out/update.key" -pubout -out "$out/update-key.pub"

chmod 600 "$out"/*
echo "Keys written to $out."
cat <<NEXT
Next steps:
  gh secret set UPDATE_SIGNING_KEY --repo minimalhandle/Furrow < "$out/update.key"
  cp "$out/update-key.pub" app/src/main/resources/update-key.pub
Then back up $out offline.
NEXT
