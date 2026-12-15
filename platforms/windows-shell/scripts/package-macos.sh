#!/bin/zsh
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
SHELL_DIR="$ROOT"
REPO_ROOT="$(cd "$SHELL_DIR/../.." && pwd)"

VERSION="${QIYU_VERSION:-$(awk -F '"' '/^version = / {print $2; exit}' "$REPO_ROOT/Cargo.toml")}"
if [[ -z "$VERSION" ]]; then
  echo "cannot read package version from Cargo.toml" >&2
  exit 1
fi
OUTPUT_ROOT="${QIYU_OUTPUT_ROOT:-$REPO_ROOT/outputs/release/$VERSION}"
case "$OUTPUT_ROOT" in
  "$REPO_ROOT"/outputs/release/*) ;;
  *) echo "refusing to clean output outside outputs/release: $OUTPUT_ROOT" >&2; exit 1 ;;
esac

PROFILE="${QIYU_PROFILE:-release}"
BACKEND_PROFILE="${QIYU_BACKEND_PROFILE:-$PROFILE}"
if [[ "$PROFILE" != "release" && "$PROFILE" != "debug" ]]; then
  echo "QIYU_PROFILE must be release or debug" >&2
  exit 1
fi

zsh "$REPO_ROOT/scripts/prepare-macos-shell-backend.sh" --universal "--$BACKEND_PROFILE"

build_shell() {
  local target="$1"
  cd "$SHELL_DIR"
  if [[ "$PROFILE" == "release" ]]; then
    if [[ "${QIYU_FAST_RELEASE:-0}" == "1" ]]; then
      cargo build --release --locked --target "$target" --bin qiyu \
        --config profile.release.lto=false --config profile.release.codegen-units=16
    else
      cargo build --release --locked --target "$target" --bin qiyu
    fi
  else
    cargo build --locked --target "$target" --bin qiyu
  fi
}

for target in x86_64-apple-darwin aarch64-apple-darwin; do
  build_shell "$target"
done

APP="$OUTPUT_ROOT/QiyuNext.app"
ZIP="$OUTPUT_ROOT/QiyuNext-$VERSION-macos-universal.zip"
DMG="$OUTPUT_ROOT/QiyuNext-$VERSION-macos-universal.dmg"
rm -rf "$APP" "$ZIP" "$DMG"
mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources" "$APP/Contents/Frameworks"
lipo -create \
  "$SHELL_DIR/target/x86_64-apple-darwin/$PROFILE/qiyu" \
  "$SHELL_DIR/target/aarch64-apple-darwin/$PROFILE/qiyu" \
  -output "$APP/Contents/MacOS/qiyu"
lipo "$APP/Contents/MacOS/qiyu" -verify_arch x86_64 arm64
chmod +x "$APP/Contents/MacOS/qiyu"

cp "$SHELL_DIR/crates/qiyu-backend-bridge/native/libqiyu_ffi.dylib" "$APP/Contents/Frameworks/libqiyu_ffi.dylib"
chmod +x "$APP/Contents/Frameworks/libqiyu_ffi.dylib"
install_name_tool -id @rpath/libqiyu_ffi.dylib "$APP/Contents/Frameworks/libqiyu_ffi.dylib"
if ! otool -L "$APP/Contents/MacOS/qiyu" | grep -q '@rpath/libqiyu_ffi.dylib'; then
  echo "qiyu binary does not link @rpath/libqiyu_ffi.dylib" >&2
  otool -L "$APP/Contents/MacOS/qiyu" >&2
  exit 1
fi

cp "$SHELL_DIR/assets/qiyu-logo.png" "$APP/Contents/Resources/Qiyu.png"
cp "$SHELL_DIR/LICENSE" "$APP/Contents/Resources/LICENSE"
cp "$SHELL_DIR/THIRD_PARTY_NOTICES.txt" "$APP/Contents/Resources/THIRD_PARTY_NOTICES.txt"
if [[ -f "$REPO_ROOT/LICENSE-MIT" ]]; then cp "$REPO_ROOT/LICENSE-MIT" "$APP/Contents/Resources/LICENSE-MIT"; fi
if [[ -f "$REPO_ROOT/LICENSE-APACHE" ]]; then cp "$REPO_ROOT/LICENSE-APACHE" "$APP/Contents/Resources/LICENSE-APACHE"; fi
if [[ -f "$SHELL_DIR/README.md" ]]; then cp "$SHELL_DIR/README.md" "$APP/Contents/Resources/README.md"; fi
if [[ -f "$REPO_ROOT/sbom/qiyu-next.cdx.json" ]]; then cp "$REPO_ROOT/sbom/qiyu-next.cdx.json" "$OUTPUT_ROOT/qiyu-next.cdx.json"; fi

ICONSET="$OUTPUT_ROOT/Qiyu.iconset"
rm -rf "$ICONSET"
mkdir -p "$ICONSET"
for size in 16 32 128 256 512; do
  sips -z "$size" "$size" "$SHELL_DIR/assets/qiyu-logo.png" --out "$ICONSET/icon_${size}x${size}.png" >/dev/null
  double=$((size * 2))
  sips -z "$double" "$double" "$SHELL_DIR/assets/qiyu-logo.png" --out "$ICONSET/icon_${size}x${size}@2x.png" >/dev/null
done
iconutil -c icns "$ICONSET" -o "$APP/Contents/Resources/Qiyu.icns"
rm -rf "$ICONSET"

cat > "$APP/Contents/Info.plist" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>CFBundleDevelopmentRegion</key><string>zh_CN</string>
  <key>CFBundleDisplayName</key><string>栖屿</string>
  <key>CFBundleExecutable</key><string>qiyu</string>
  <key>CFBundleIconFile</key><string>Qiyu.icns</string>
  <key>CFBundleIdentifier</key><string>io.github.beldon1018.qiyu.next</string>
  <key>CFBundleInfoDictionaryVersion</key><string>6.0</string>
  <key>CFBundleName</key><string>栖屿</string>
  <key>CFBundlePackageType</key><string>APPL</string>
  <key>CFBundleShortVersionString</key><string>${VERSION}</string>
  <key>CFBundleVersion</key><string>${VERSION}</string>
  <key>LSMinimumSystemVersion</key><string>13.0</string>
  <key>NSHighResolutionCapable</key><true/>
  <key>NSAppleEventsUsageDescription</key><string>栖屿需要读取并控制 Apple Music、Spotify 等播放器。</string>
  <key>NSCalendarsUsageDescription</key><string>栖屿读取本地日历，仅用于在岛内显示近期日程与提醒。</string>
  <key>NSCalendarsFullAccessUsageDescription</key><string>栖屿读取本地日历，仅用于在岛内显示近期日程与提醒。</string>
</dict>
</plist>
PLIST

cat > "$APP/Contents/Resources/PORTABLE-README.txt" <<TXT
栖屿 Qiyu Next $VERSION (macOS Universal: Intel x86_64 + Apple Silicon arm64)

启动：打开 QiyuNext.app（主程序 Contents/MacOS/qiyu，Contents/Frameworks 内携带 libqiyu_ffi.dylib，即 qiyu-next 新后端 C ABI）。
与 Windows 版共用同一套 Rust + egui 界面、主题、玻璃材质、刘海/胶囊形态与宠物动画。
macOS 应用数据：~/Library/Application Support/QiyuNext（SQLite 与旧版 macOS 壳共用）。
macOS 壳配置：~/Library/Application Support/Qiyu。

维护命令（在 QiyuNext.app/Contents/MacOS 下运行）：
  ./qiyu --next-backup  <备份文件.json>   导出新后端备份
  ./qiyu --next-restore <备份文件.json>   从备份恢复
  ./qiyu --next-selftest [目录]           契约级自测
  ./qiyu --next-sync-test                 壳设置保存/读回自测

关闭同步开关：设置环境变量 QIYU_NEXT_SYNC=0。
当前为 ad-hoc 签名开发包；正式分发需 Developer ID 签名与公证。
TXT

SIGN_IDENTITY="${QIYU_CODESIGN_IDENTITY:--}"
codesign --force --sign "$SIGN_IDENTITY" --identifier io.github.beldon1018.qiyu.next "$APP/Contents/Frameworks/libqiyu_ffi.dylib"
codesign --force --deep --sign "$SIGN_IDENTITY" --identifier io.github.beldon1018.qiyu.next "$APP"
codesign --verify --deep --strict "$APP"
hdiutil create -volname "栖屿" -srcfolder "$APP" -ov -format UDZO "$DMG" >/dev/null
hdiutil verify "$DMG" >/dev/null
ditto -c -k --sequesterRsrc --keepParent "$APP" "$ZIP"
(
  cd "$OUTPUT_ROOT"
  shasum -a 256 "$(basename "$DMG")" "$(basename "$ZIP")" > SHA256SUMS-macos.txt
  shasum -a 256 "$(basename "$ZIP")" > "$(basename "$ZIP").sha256"
)
echo "$APP"
echo "$DMG"
echo "$ZIP"
