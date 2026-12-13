#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
cd "$ROOT"
if [[ "${QIYU_SKIP_BUILD:-0}" != "1" ]]; then
  platforms/macos/scripts/build-app.sh >/tmp/qiyu-productivity-smoke-build.log 2>&1
fi
pkill -x QiyuNext 2>/dev/null || true
QIYU_PRODUCTIVITY_SMOKE=1 QIYU_FOCUS_WORK_SECONDS=1 QIYU_FOCUS_BREAK_SECONDS=1 \
  platforms/macos/.build/QiyuNext.app/Contents/MacOS/QiyuNext \
  >/tmp/qiyu-productivity-smoke.log 2>&1 &
pid=$!
for _ in {1..100}; do
  if grep -q 'QIYU_PRODUCTIVITY_SMOKE_OK' /tmp/qiyu-productivity-smoke.log; then
    wait "$pid" || true
    echo 'QIYU_PRODUCTIVITY_SMOKE_OK'
    exit 0
  fi
  if grep -q 'QIYU_PRODUCTIVITY_SMOKE_FAIL' /tmp/qiyu-productivity-smoke.log; then
    cat /tmp/qiyu-productivity-smoke.log
    exit 1
  fi
  if ! kill -0 "$pid" 2>/dev/null; then
    cat /tmp/qiyu-productivity-smoke.log
    exit 1
  fi
  sleep 0.1
done
cat /tmp/qiyu-productivity-smoke.log
exit 1
