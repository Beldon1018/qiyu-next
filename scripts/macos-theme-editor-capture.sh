#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
OUT="${1:-$ROOT/work/theme-editor}"
cd "$ROOT"
platforms/macos/scripts/build-app.sh >/tmp/qiyu-theme-editor-build.log 2>&1
pkill -x QiyuNext 2>/dev/null || true
QIYU_SMOKE=1 QIYU_REDUCE_MOTION=0 QIYU_THEME=graphite QIYU_OLED_SHIFT=0 \
  QIYU_THEME_EDITOR_DIR="$OUT" \
  platforms/macos/.build/QiyuNext.app/Contents/MacOS/QiyuNext >/tmp/qiyu-theme-editor.log 2>&1 &
pid=$!
for _ in {1..120}; do
  if rg -q 'QIYU_SMOKE_OK' /tmp/qiyu-theme-editor.log; then
    disown "$pid" 2>/dev/null || true
    echo "QIYU_THEME_EDITOR_OK $OUT/theme-editor.png"
    exit 0
  fi
  if rg -q 'QIYU_SMOKE_FAIL' /tmp/qiyu-theme-editor.log; then
    cat /tmp/qiyu-theme-editor.log
    exit 1
  fi
  if ! kill -0 "$pid" 2>/dev/null; then
    cat /tmp/qiyu-theme-editor.log
    exit 1
  fi
  sleep 0.1
done
cat /tmp/qiyu-theme-editor.log
exit 1
