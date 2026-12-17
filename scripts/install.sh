#!/bin/bash
# Build "DeX Display.app" from this folder and install it.
#
#   ./scripts/install.sh            install into /Applications
#   ./scripts/install.sh --dist     only build dist/DeX Display.app (and a .zip)
#
# Also offers to install scrcpy and adb with Homebrew if they're missing.
set -euo pipefail

ROOT=$(cd "$(dirname "$0")/.." && pwd)
APP="DeX Display.app"
DIST="$ROOT/dist"

rm -rf "${DIST:?}/$APP"
mkdir -p "$DIST"
cp -R "$ROOT/app" "$DIST/$APP"
chmod +x "$DIST/$APP/Contents/MacOS/dex-display"

if [[ "$(uname)" != "Darwin" ]]; then
  (cd "$DIST" && rm -f DeX-Display.zip && zip -qry DeX-Display.zip "$APP")
  echo "Built $DIST/$APP and $DIST/DeX-Display.zip (not on a Mac, so nothing installed)."
  exit 0
fi

# Built locally, so clear any quarantine flag and give it an ad-hoc signature
# so Gatekeeper opens it without the "unidentified developer" detour.
xattr -cr "$DIST/$APP" 2>/dev/null || true
codesign --force --deep --sign - "$DIST/$APP" >/dev/null 2>&1 || true

if [[ "${1:-}" == "--dist" ]]; then
  (cd "$DIST" && rm -f DeX-Display.zip && ditto -c -k --keepParent "$APP" DeX-Display.zip)
  echo "Built $DIST/$APP and $DIST/DeX-Display.zip"
  exit 0
fi

DEST="/Applications"
[[ -w "$DEST" ]] || DEST="$HOME/Applications"
mkdir -p "$DEST"
rm -rf "${DEST:?}/$APP"
cp -R "$DIST/$APP" "$DEST/"
echo "Installed $DEST/$APP"

# Optional command-line shortcut.
for bin in /usr/local/bin /opt/homebrew/bin; do
  if [[ -d "$bin" && -w "$bin" ]]; then
    ln -sf "$DEST/$APP/Contents/MacOS/dex-display" "$bin/dex-display"
    echo "Linked $bin/dex-display (run 'dex-display start' from Terminal)"
    break
  fi
done

need=()
command -v scrcpy >/dev/null 2>&1 || [[ -x /usr/local/bin/scrcpy || -x /opt/homebrew/bin/scrcpy ]] || need+=(scrcpy)
command -v adb >/dev/null 2>&1 || [[ -x /usr/local/bin/adb || -x /opt/homebrew/bin/adb ]] || need+=(android-platform-tools)
if ((${#need[@]})); then
  BREW=$(command -v brew || ls /usr/local/bin/brew /opt/homebrew/bin/brew 2>/dev/null | head -n1 || true)
  if [[ -n "$BREW" ]]; then
    read -r -p "Install ${need[*]} with Homebrew now? [Y/n] " yn
    [[ "${yn:-y}" =~ ^[Yy] ]] && "$BREW" install "${need[@]}"
  else
    echo
    echo "Still needed: ${need[*]}. Install Homebrew from https://brew.sh, then run:"
    echo "  brew install scrcpy android-platform-tools"
  fi
fi

echo
echo "Done. Open '$APP' from $DEST (or Launchpad)."
