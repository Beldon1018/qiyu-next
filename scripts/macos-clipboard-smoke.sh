#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
cd "$ROOT"
if [[ "${QIYU_SKIP_BUILD:-0}" != "1" ]]; then
  platforms/macos/scripts/build-app.sh >/tmp/qiyu-clipboard-smoke-build.log 2>&1
fi
pkill -x QiyuNext 2>/dev/null || true
QIYU_CLIPBOARD_SMOKE=1 platforms/macos/.build/QiyuNext.app/Contents/MacOS/QiyuNext \
  >/tmp/qiyu-clipboard-smoke.log 2>&1 &
pid=$!
for _ in {1..100}; do
  if rg -q 'QIYU_CLIPBOARD_SMOKE_OK' /tmp/qiyu-clipboard-smoke.log; then
    wait "$pid" || true
    echo 'QIYU_CLIPBOARD_SMOKE_OK'
    exit 0
  fi
  if rg -q 'QIYU_CLIPBOARD_SMOKE_FAIL' /tmp/qiyu-clipboard-smoke.log; then
    cat /tmp/qiyu-clipboard-smoke.log
    exit 1
  fi
  if ! kill -0 "$pid" 2>/dev/null; then
    cat /tmp/qiyu-clipboard-smoke.log
    exit 1
  fi
  sleep 0.1
done
cat /tmp/qiyu-clipboard-smoke.log
exit 1
