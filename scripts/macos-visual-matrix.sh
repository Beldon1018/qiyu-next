#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
OUT="${1:-$ROOT/tests/visual/golden/matrix}"
cd "$ROOT"
platforms/macos/scripts/build-app.sh >/tmp/qiyu-visual-matrix-build.log 2>&1
rm -rf "$OUT"
mkdir -p "$OUT"

capture_pixels() {
  local name="$1"
  local pixel_scale="$2"
  QIYU_SKIP_BUILD=1 QIYU_CAPTURE_SCALE="$pixel_scale"     scripts/macos-visual-capture.sh "$OUT/$name"
}

capture() {
  local name="$1"
  local theme="$2"
  local dock="$3"
  local scale="$4"
  QIYU_SKIP_BUILD=1 QIYU_THEME="$theme" QIYU_DOCK="$dock" QIYU_SCALE="$scale" \
    scripts/macos-visual-capture.sh "$OUT/$name"
}

capture "scale-080" graphite top 0.8
capture "scale-100" graphite top 1.0
capture "scale-120" graphite top 1.2
capture "scale-140" graphite top 1.4
capture_pixels "pixels-100" 1.0
capture_pixels "pixels-125" 1.25
capture_pixels "pixels-150" 1.5
capture_pixels "pixels-200" 2.0
capture "theme-graphite" graphite top 1.0
capture "theme-paper" paper top 1.0
capture "theme-nord" nord top 1.0
capture "theme-solar" solar top 1.0
capture "dock-top" graphite top 1.0
capture "dock-bottom" graphite bottom 1.0
capture "dock-left" graphite left 1.0
capture "dock-right" graphite right 1.0
echo "QIYU_VISUAL_MATRIX_OK $OUT"
