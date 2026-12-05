#!/usr/bin/env bash
# Copies the files of a published release to the download mirror the launcher tries first
# (https://spiderhead.dev/downloads/cs-plus-plus/<tag>/<file>), after checking them against the release's SHA256SUMS,
# and GitHub's release list beside them (releases.json, drafts left out): with the download source "mirror only" the
# launcher reads that copy, and the copy of SHA256SUMS, when GitHub does not answer.
#
#   MIRROR_SSH=user@host MIRROR_DIR=/srv/www/downloads/cs-plus-plus tools/mirror-release.sh v0.3.0-rc3
#
# Needs gh (logged in), sha256sum or shasum, ssh and rsync. The launcher checks every file against GitHub's SHA256SUMS
# whenever GitHub answers, so a wrong copy on the mirror is refused, not installed.
set -euo pipefail

tag="${1:?usage: tools/mirror-release.sh <tag>}"
: "${MIRROR_SSH:?set MIRROR_SSH (user@host of the mirror)}"
: "${MIRROR_DIR:?set MIRROR_DIR (folder served as /downloads/cs-plus-plus/)}"
repo="${REPO:-PavloSEO/cs-plus-plus}"

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
gh release download "$tag" -R "$repo" -D "$work/$tag"
cd "$work/$tag"
if command -v sha256sum >/dev/null; then sha256sum -c SHA256SUMS; else shasum -a 256 -c SHA256SUMS; fi
cd "$work"
ssh "$MIRROR_SSH" "mkdir -p '$MIRROR_DIR'"
gh api "repos/$repo/releases?per_page=50" --jq '[.[] | select(.draft | not)]' > releases.json
rsync -a "$tag" releases.json "$MIRROR_SSH:$MIRROR_DIR/"
ssh "$MIRROR_SSH" "chmod 755 '$MIRROR_DIR/$tag' && chmod 644 '$MIRROR_DIR/$tag'/* '$MIRROR_DIR/releases.json'"
echo "mirrored $tag to $MIRROR_SSH:$MIRROR_DIR/$tag"
