#!/usr/bin/env bash
# Publishes a GitHub release of Castle Story++ for the version in CastleStoryPlus/Plugin.cs, from the PC that builds it
# (git bash). Assets, all in dist/:
#   CastleStoryPlusPlus-v<version>-windows.zip              the package: run tools/package-windows.ps1 -Base <unpacked CSP release> first
#   CastleStoryPlusPlus-Essentials-v<version>-windows.zip   the Essentials package, if it was made (optional)
#   CastleStoryPlusPlusLauncher.exe                         Castle Story++ Launcher, published here (single file, self-contained)
#   game-files-windows.sha256                               the game manifest the package is made for (the launcher reads it
#                                                           before downloading, to say "waiting for a compatible release")
#   SHA256SUMS                                              the hash of every file above (sha256sum format); the launcher
#                                                           refuses a download that does not match
# Then it tags v<version>, pushes the tag and creates the release with the GitHub CLI; the notes are the version's changes
# (CHANGELOG.md or tools/release-changes/) and the install instructions (tools/release-notes.md). The launcher and the
# in-game update find the release by its package name, CastleStoryPlusPlus-v*-windows.zip, not by "latest".
# Bump Plugin.Version (and CHANGELOG.md) and commit before running.
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
REPO="PavloSEO/castle-story-plus-plus"
NUMBER="$(sed -n 's/.*public const string Version = "\(.*\)";.*/\1/p' "$ROOT/CastleStoryPlus/Plugin.cs")"
VERSION="v$NUMBER"
DIST="$ROOT/dist"
DOTNET="${DOTNET:-dotnet}"

if [ -n "$(git -C "$ROOT" status --porcelain)" ]; then
    echo "Commit your changes first." >&2
    exit 1
fi
if git -C "$ROOT" rev-parse "$VERSION" >/dev/null 2>&1; then
    echo "Tag $VERSION already exists; bump Version in CastleStoryPlus/Plugin.cs." >&2
    exit 1
fi
FULL="CastleStoryPlusPlus-$VERSION-windows.zip"
ESSENTIALS="CastleStoryPlusPlus-Essentials-$VERSION-windows.zip"
if [ ! -f "$DIST/$FULL" ]; then
    echo "No $DIST/$FULL: run tools/package-windows.ps1 first." >&2
    exit 1
fi

# The launcher, with the plugin's version, as one file that needs nothing installed.
"$DOTNET" publish "$ROOT/CastleStoryPlusPlus.Launcher" -c Release -r win-x64 --self-contained true -p:Version="$NUMBER" \
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true \
    -o "$DIST/launcher" -nologo
cp "$DIST/launcher/CastleStoryPlusPlusLauncher.exe" "$DIST/CastleStoryPlusPlusLauncher.exe"
cp "$ROOT/CastleStoryPlus.Port/Data/game-files-windows.sha256" "$DIST/game-files-windows.sha256"

ASSETS=("$FULL")
if [ -f "$DIST/$ESSENTIALS" ]; then
    ASSETS+=("$ESSENTIALS")
fi
ASSETS+=("CastleStoryPlusPlusLauncher.exe" "game-files-windows.sha256")
if command -v sha256sum >/dev/null 2>&1; then
    (cd "$DIST" && sha256sum "${ASSETS[@]}" > SHA256SUMS)
else
    (cd "$DIST" && shasum -a 256 "${ASSETS[@]}" > SHA256SUMS)
fi
ASSETS+=("SHA256SUMS")

NOTES="$(mktemp)"
trap 'rm -f "$NOTES"' EXIT
PREVIOUS="$(git -C "$ROOT" describe --tags --abbrev=0 2>/dev/null || true)"
"$ROOT/tools/release-notes.sh" "$VERSION" "$PREVIOUS" > "$NOTES"
git -C "$ROOT" tag "$VERSION"
git -C "$ROOT" push origin "$VERSION"
# The package first: it is the asset the launcher looks for.
UPLOAD=()
for asset in "${ASSETS[@]}"; do
    UPLOAD+=("$DIST/$asset")
done
gh release create "$VERSION" "${UPLOAD[@]}" --repo "$REPO" --title "Castle Story++ $VERSION" --notes-file "$NOTES"
