#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
cd "$ROOT"
platforms/macos/scripts/build-app.sh >/tmp/qiyu-reduced-motion-build.log 2>&1
pkill -x QiyuNext 2>/dev/null || true
QIYU_SMOKE=1 QIYU_REDUCE_MOTION=1 QIYU_THEME=graphite QIYU_OLED_SHIFT=0 \
  platforms/macos/.build/QiyuNext.app/Contents/MacOS/QiyuNext >/tmp/qiyu-reduced-motion-smoke.log 2>&1 &
pid=$!
for _ in {1..80}; do
  if rg -q 'QIYU_SMOKE_OK' /tmp/qiyu-reduced-motion-smoke.log; then
    disown "$pid" 2>/dev/null || true
    echo 'QIYU_REDUCED_MOTION_SMOKE_OK'
    exit 0
  fi
  if rg -q 'QIYU_SMOKE_FAIL' /tmp/qiyu-reduced-motion-smoke.log; then
    cat /tmp/qiyu-reduced-motion-smoke.log
    exit 1
  fi
  if ! kill -0 "$pid" 2>/dev/null; then
    cat /tmp/qiyu-reduced-motion-smoke.log
    exit 1
  fi
  sleep 0.1
done
cat /tmp/qiyu-reduced-motion-smoke.log
exit 1
