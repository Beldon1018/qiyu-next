#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
OUT="${1:-$ROOT/work/localization}"
cd "$ROOT"
platforms/macos/scripts/build-app.sh >/tmp/qiyu-localization-build.log 2>&1
rm -rf "$OUT"
mkdir -p "$OUT"

QIYU_SKIP_BUILD=1 QIYU_LOCALE=zh-cn QIYU_THEME=graphite QIYU_DOCK=top \
  QIYU_SCALE=1 QIYU_MODULE=music QIYU_MASCOT=idle \
  scripts/macos-visual-capture.sh "$OUT/island"
QIYU_LOCALE=zh-cn scripts/macos-onboarding-capture.sh "$OUT/onboarding" >/dev/null
QIYU_LOCALE=zh-cn scripts/macos-settings-capture.sh "$OUT/settings" >/dev/null
QIYU_LOCALE=zh-cn scripts/macos-theme-editor-capture.sh "$OUT/theme-editor" >/dev/null
QIYU_LOCALE=zh-cn scripts/macos-about-capture.sh "$OUT/about" >/dev/null

echo "QIYU_LOCALIZATION_CAPTURE_OK $OUT"
