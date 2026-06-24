#!/usr/bin/env bash
#
# Build a Nexus-ready release zip with the install layout already laid out:
#
#   CombinedAlbums-<version>.zip
#   ├── BepInEx/plugins/CombinedAlbums/CombinedAlbums.dll
#   ├── README.md
#   └── CHANGELOG.md
#
# Users drop the zip's contents straight into their game root (or install via a mod manager).
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"
PROJECT="$ROOT/CombinedAlbums"
CSPROJ="$PROJECT/CombinedAlbums.csproj"

VERSION="$(awk -F'[<>]' '/<Version>/{print $3}' "$CSPROJ" | tr -d '[:space:]')"
if [ -z "$VERSION" ]; then
  echo "[release] could not read <Version> from $CSPROJ" >&2
  exit 1
fi

echo "[release] building CombinedAlbums $VERSION…"
dotnet build "$CSPROJ" -c Release -nologo "${@}"

DLL="$PROJECT/bin/Release/CombinedAlbums.dll"
if [ ! -f "$DLL" ]; then
  echo "[release] build did not produce $DLL" >&2
  exit 1
fi

STAGE="$(mktemp -d)"
trap 'rm -rf "$STAGE"' EXIT
mkdir -p "$STAGE/BepInEx/plugins/CombinedAlbums"
cp "$DLL" "$STAGE/BepInEx/plugins/CombinedAlbums/CombinedAlbums.dll"
cp "$ROOT/README.md" "$ROOT/CHANGELOG.md" "$STAGE/"

mkdir -p "$ROOT/releases"
ZIP="$ROOT/releases/CombinedAlbums-$VERSION.zip"
rm -f "$ZIP"
( cd "$STAGE" && zip -qr "$ZIP" . )
echo "[release] -> ${ZIP#$ROOT/}"
( cd "$STAGE" && find . -type f | sort )
