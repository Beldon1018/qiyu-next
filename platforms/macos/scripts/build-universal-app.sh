#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/../../.." && pwd)"
cd "$ROOT"
VERSION="${QIYU_VERSION:-$(python3 - <<'PY'
from pathlib import Path
import re
text = Path('Cargo.toml').read_text()
match = re.search(r'^version\s*=\s*"([^"]+)"', text, re.M)
print(match.group(1) if match else '0.1.0')
PY
)}"
BUILD="${QIYU_BUILD:-$(git rev-list --count HEAD 2>/dev/null || echo 1)}"
OUTPUT="${1:-$ROOT/outputs/release/$VERSION/macos-universal/QiyuNext.app}"
if [[ -e "$OUTPUT" ]]; then
  mv "$OUTPUT" "$OUTPUT.previous-$(date +%s)"
fi
if [[ "${QIYU_SKIP_RUST:-0}" != "1" ]]; then
  platforms/macos/scripts/build-rust-universal.sh
fi
for pair in \
  "x86_64:x86_64-apple-macosx13.0:universal-x86_64" \
  "arm64:arm64-apple-macosx13.0:universal-arm64"; do
  arch="${pair%%:*}"
  rest="${pair#*:}"
  triple="${rest%%:*}"
  scratch="${rest##*:}"
  (
    cd platforms/macos
    swift build -c release \
      --triple "$triple" \
      --scratch-path ".build/$scratch"
  )
  test -x "platforms/macos/.build/$scratch/$arch-apple-macosx/release/QiyuNext"
done
mkdir -p "$OUTPUT/Contents/MacOS" "$OUTPUT/Contents/Resources"
lipo -create \
  platforms/macos/.build/universal-x86_64/x86_64-apple-macosx/release/QiyuNext \
  platforms/macos/.build/universal-arm64/arm64-apple-macosx/release/QiyuNext \
  -output "$OUTPUT/Contents/MacOS/QiyuNext"
lipo "$OUTPUT/Contents/MacOS/QiyuNext" -verify_arch x86_64 arm64
RESOURCE_BUNDLE="platforms/macos/.build/universal-x86_64/x86_64-apple-macosx/release/QiyuNext_QiyuApp.bundle"
cp "$RESOURCE_BUNDLE/InterVariable.ttf" "$OUTPUT/Contents/Resources/"
cp "$RESOURCE_BUNDLE/Inter-OFL.txt" "$OUTPUT/Contents/Resources/"
cat > "$OUTPUT/Contents/Info.plist" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>CFBundleDisplayName</key><string>Qiyu Next</string>
  <key>CFBundleExecutable</key><string>QiyuNext</string>
  <key>CFBundleIdentifier</key><string>io.github.beldon1018.qiyu.next</string>
  <key>CFBundleInfoDictionaryVersion</key><string>6.0</string>
  <key>CFBundleName</key><string>Qiyu Next</string>
  <key>CFBundlePackageType</key><string>APPL</string>
  <key>CFBundleShortVersionString</key><string>$VERSION</string>
  <key>CFBundleVersion</key><string>$BUILD</string>
  <key>LSMinimumSystemVersion</key><string>13.0</string>
  <key>LSUIElement</key><true/>
  <key>NSHighResolutionCapable</key><true/>
  <key>NSScreenCaptureUsageDescription</key><string>Qiyu uses a local screenshot of the active music player window to show its album artwork in the island.</string>
  <key>NSCalendarsUsageDescription</key><string>Qiyu reads your local calendar only to show upcoming events in the Today module.</string>
  <key>NSCalendarsFullAccessUsageDescription</key><string>Qiyu reads your local calendar only to show upcoming events in the Today module.</string>
</dict>
</plist>
PLIST
plutil -lint "$OUTPUT/Contents/Info.plist" >/dev/null
SIGN_IDENTITY="${QIYU_CODESIGN_IDENTITY:--}"
codesign --force --deep --sign "$SIGN_IDENTITY" --identifier io.github.beldon1018.qiyu.next "$OUTPUT" >/dev/null
codesign --verify --deep --strict "$OUTPUT"
echo "QIYU_UNIVERSAL_APP_OK $OUTPUT"
