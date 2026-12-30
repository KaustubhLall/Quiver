#!/usr/bin/env bash
# Run the official scanner without access to the network, checkout or credentials.
set -euo pipefail
dir=$(realpath -e "$1")
test -n "$(find "$dir" -type f -print -quit)"
image=clamav/clamav:stable
docker pull "$image"
digest=$(docker image inspect --format '{{index .RepoDigests 0}}' "$image")
echo "Scanning with $digest"
# Update definitions separately, without mounting repository files or release contents.
db=$(docker volume create)
report=$(mktemp)
trap 'docker volume rm "$db" >/dev/null; rm -f "$report"' EXIT
docker run --rm --mount "type=volume,src=$db,dst=/var/lib/clamav" \
  --entrypoint freshclam "$digest" --stdout

docker run --rm --network none --cap-drop ALL --security-opt no-new-privileges \
  --mount "type=volume,src=$db,dst=/var/lib/clamav,readonly" \
  --read-only --tmpfs /tmp:rw,noexec,nosuid,size=1g --mount "type=bind,src=$dir,dst=/scan,readonly" \
  --entrypoint clamscan "$digest" --recursive --infected --fail-if-cvd-older-than=7 \
  --max-filesize=128M --max-scansize=512M --alert-exceeds-max=yes /scan | tee "$report"
grep -Eq '^Scanned files: [1-9][0-9]*$' "$report"
grep -Fxq 'Infected files: 0' "$report"
