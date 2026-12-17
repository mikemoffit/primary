#!/bin/bash
# Optional: install "DeX Display.app" from this folder into Applications and
# add a `dex-display` command for Terminal. (You can also just drag the app
# into Applications in Finder.) The app downloads scrcpy itself on first run.
#
#   ./scripts/install.sh            install
#   ./scripts/install.sh --dist     only build dist/DeX-Display.zip
set -euo pipefail

ROOT=$(cd "$(dirname "$0")/.." && pwd)
APP="DeX Display.app"
DIST="$ROOT/dist"

chmod +x "$ROOT/$APP/Contents/MacOS/dex-display"

if [[ "${1:-}" == "--dist" || "$(uname)" != "Darwin" ]]; then
  rm -rf "${DIST:?}"; mkdir -p "$DIST"
  cp -R "$ROOT/$APP" "$DIST/"
  if command -v ditto >/dev/null; then
    (cd "$DIST" && ditto -c -k --keepParent "$APP" DeX-Display.zip)
  else
    (cd "$DIST" && zip -qry DeX-Display.zip "$APP")
  fi
  echo "Built $DIST/DeX-Display.zip"
  exit 0
fi

DEST="/Applications"
[[ -w "$DEST" ]] || DEST="$HOME/Applications"
mkdir -p "$DEST"
rm -rf "${DEST:?}/$APP"
cp -R "$ROOT/$APP" "$DEST/"
# Installed locally, so clear the download quarantine flag and give it an
# ad-hoc signature so Gatekeeper opens it without the "unidentified developer" detour.
xattr -cr "$DEST/$APP" 2>/dev/null || true
codesign --force --deep --sign - "$DEST/$APP" >/dev/null 2>&1 || true
echo "Installed $DEST/$APP"

for bin in /usr/local/bin "$HOME/bin"; do
  if [[ -d "$bin" && -w "$bin" ]]; then
    ln -sf "$DEST/$APP/Contents/MacOS/dex-display" "$bin/dex-display"
    echo "Linked $bin/dex-display (run 'dex-display start' from Terminal)"
    break
  fi
done
echo "Done. Open '$APP' from $DEST or Launchpad."
