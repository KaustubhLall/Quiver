#!/usr/bin/env bash
# Inspect the public files by digest. Never run downloaded game or mod code.
set -euo pipefail
pins=security/dependencies.json
tag=$(jq -er '.tag' "$pins")
zip=$(jq -er '.zip' "$pins")
member=$(jq -er '.binary' "$pins")
bin=$(basename "$member")
case "$tag" in
  quest-v*) branch=quest-beta ;;
  v*) branch=main ;;
  *) exit 1 ;;
esac
[[ "$tag" =~ ^[a-z0-9.-]+$ && "$zip" =~ ^[A-Za-z0-9.-]+\.zip$ && "$bin" =~ ^[A-Za-z0-9.-]+$ ]]
root=https://github.com/KaustubhLall/Quiver
d="$RUNNER_TEMP/release"
out="$RUNNER_TEMP/inventory"
mkdir -p "$d" "$out"
for name in "$zip" "$zip.sigstore.json" "$bin.sigstore.json" SHA256SUMS.txt; do
  curl --proto '=https' --proto-redir '=https' -fsSL --retry 3 -o "$d/$name" "$root/releases/download/$tag/$name"
done
echo "$(jq -er '.sha256' "$pins")  $d/$zip" | sha256sum -c
unzip -p "$d/$zip" "$member" > "$d/$bin"
echo "$(jq -er '.binarySha256' "$pins")  $d/$bin" | sha256sum -c
(
  cd "$d"
  sha256sum "$zip" "$bin" | diff - SHA256SUMS.txt
)
curl -fsSL --retry 3 -o "$RUNNER_TEMP/cosign" https://github.com/sigstore/cosign/releases/download/v3.1.7/cosign-linux-amd64
echo "51c91de4d1a42872db0067b48518175e8cb08f6c1d53c21bdc8cb1c552f53afe  $RUNNER_TEMP/cosign" | sha256sum -c
chmod 755 "$RUNNER_TEMP/cosign"
for name in "$zip" "$bin"; do
  "$RUNNER_TEMP/cosign" verify-blob --bundle "$d/$name.sigstore.json" \
    --certificate-identity "$root/.github/workflows/sign.yml@refs/heads/$branch" \
    --certificate-oidc-issuer https://token.actions.githubusercontent.com "$d/$name"
done
python3 security/inventory.py --zip "$d/$zip" --downloads "$d/downloads" --out "$out/$tag.cdx.json"
bash security/clamav.sh "$d"
echo "Verified both Sigstore signatures, SHA-256 and the file list for $tag. ClamAV scanned the release and pinned downloads." >> "$GITHUB_STEP_SUMMARY"
