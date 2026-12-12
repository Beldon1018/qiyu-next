#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
cd "$ROOT"
platforms/macos/scripts/build-app.sh >/tmp/qiyu-smoke-build.log 2>&1
pkill -x QiyuNext 2>/dev/null || true
QIYU_SMOKE=1 QIYU_REDUCE_MOTION=0 QIYU_THEME=graphite QIYU_OLED_SHIFT=0 \
  platforms/macos/.build/QiyuNext.app/Contents/MacOS/QiyuNext >/tmp/qiyu-smoke.log 2>&1 &
pid=$!
for _ in {1..80}; do
  if rg -q 'QIYU_SMOKE_OK' /tmp/qiyu-smoke.log; then
    disown "$pid" 2>/dev/null || true
    echo 'QIYU_SMOKE_OK'
    exit 0
  fi
  if rg -q 'QIYU_SMOKE_FAIL' /tmp/qiyu-smoke.log; then
    cat /tmp/qiyu-smoke.log
    exit 1
  fi
  if ! kill -0 "$pid" 2>/dev/null; then
    cat /tmp/qiyu-smoke.log
    exit 1
  fi
  sleep 0.1
done
cat /tmp/qiyu-smoke.log
exit 1
