#!/usr/bin/env bash
#
# Dev convenience: copy the freshly built plugin DLL into your local game install so you can
# test it. This is NOT the release path — use release.sh for a Nexus-ready zip.
#
# The game location is auto-detected per OS from Steam's default paths. Override with:
#   GAME_DIR=/path/to/TCG\ Card\ Shop\ Simulator ./scripts/deploy.sh
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"
DLL="${1:-$ROOT/CombinedAlbums/bin/Release/CombinedAlbums.dll}"

detect_game() {
  local p
  case "$(uname -s)" in
    MINGW*|MSYS*|CYGWIN*)
      for p in \
        "C:/Program Files (x86)/Steam/steamapps/common/TCG Card Shop Simulator" \
        "C:/Program Files/Steam/steamapps/common/TCG Card Shop Simulator" \
        "D:/Steam/steamapps/common/TCG Card Shop Simulator"; do
        [ -d "$p" ] && { printf '%s' "$p"; return; }
      done ;;
    Darwin)
      for p in \
        "$HOME/Library/Application Support/Steam/steamapps/common/TCG Card Shop Simulator"; do
        [ -d "$p" ] && { printf '%s' "$p"; return; }
      done ;;
    Linux)
      for p in \
        "$HOME/.local/share/Steam/steamapps/common/TCG Card Shop Simulator" \
        "$HOME/.steam/steam/steamapps/common/TCG Card Shop Simulator" \
        "$HOME/.var/app/com.valvesoftware.Steam/data/Steam/steamapps/common/TCG Card Shop Simulator"; do
        [ -d "$p" ] && { printf '%s' "$p"; return; }
      done ;;
  esac
}

GAME="${GAME_DIR:-$(detect_game)}"
if [ -z "$GAME" ] || [ ! -d "$GAME" ]; then
  echo "[deploy] could not find the game on this machine." >&2
  echo "[deploy] set GAME_DIR=/path/to/TCG\ Card\ Shop\ Simulator and re-run." >&2
  exit 0
fi

if [ ! -f "$DLL" ]; then
  echo "[deploy] built DLL not found: $DLL" >&2
  echo "[deploy] build first: dotnet build CombinedAlbums/CombinedAlbums.csproj -c Release" >&2
  exit 1
fi

DEST="$GAME/BepInEx/plugins/CombinedAlbums"
mkdir -p "$DEST"
cp -f "$DLL" "$DEST/CombinedAlbums.dll"
echo "[deploy] CombinedAlbums.dll -> $DEST"
