#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/../../.." && pwd)"
cd "$ROOT/platforms/macos"
"$ROOT/platforms/macos/scripts/build-rust.sh"
if [[ ! -x .build/debug/QiyuNext || Vendor/QiyuCore/libqiyu_ffi.a -nt .build/debug/QiyuNext ]]; then
  swift package clean >/dev/null
fi
swift build -c debug
mkdir -p .build/QiyuNext.app/Contents/{MacOS,Resources}
cp .build/debug/QiyuNext_QiyuApp.bundle/{InterVariable.ttf,Inter-OFL.txt} .build/QiyuNext.app/Contents/Resources/
cp .build/debug/QiyuNext .build/QiyuNext.app/Contents/MacOS/QiyuNext
cat > .build/QiyuNext.app/Contents/Info.plist <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>CFBundleDisplayName</key><string>Qiyu Next</string>
  <key>CFBundleExecutable</key><string>QiyuNext</string>
  <key>CFBundleIdentifier</key><string>io.github.beldon1018.qiyu.next</string>
  <key>CFBundleName</key><string>Qiyu Next</string>
  <key>CFBundlePackageType</key><string>APPL</string>
  <key>CFBundleShortVersionString</key><string>0.1.0</string>
  <key>CFBundleVersion</key><string>1</string>
  <key>LSMinimumSystemVersion</key><string>13.0</string>
  <key>NSHighResolutionCapable</key><true/>
  <key>NSScreenCaptureUsageDescription</key><string>Qiyu uses a local screenshot of the active music player window to show its album artwork in the island.</string>
  <key>NSCalendarsUsageDescription</key><string>Qiyu reads your local calendar only to show upcoming events in the Today module.</string>
  <key>NSCalendarsFullAccessUsageDescription</key><string>Qiyu reads your local calendar only to show upcoming events in the Today module.</string>
</dict>
</plist>
PLIST
SIGN_IDENTITY="${QIYU_CODESIGN_IDENTITY:--}"
codesign --force --deep --sign "$SIGN_IDENTITY" --identifier io.github.beldon1018.qiyu.next .build/QiyuNext.app >/dev/null
echo "$ROOT/platforms/macos/.build/QiyuNext.app"
