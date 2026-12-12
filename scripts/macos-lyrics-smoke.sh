#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
cd "$ROOT"
trap 'pkill -x QiyuNext 2>/dev/null || true' EXIT
platforms/macos/scripts/build-app.sh >/tmp/qiyu-lyrics-smoke-build.log 2>&1
pkill -x QiyuNext 2>/dev/null || true
QIYU_LYRICS_SMOKE=1 platforms/macos/.build/QiyuNext.app/Contents/MacOS/QiyuNext \
  >/tmp/qiyu-lyrics-smoke.log 2>&1 &
pid=$!
for _ in {1..320}; do
  if rg -q 'QIYU_LYRICS_SMOKE_(OK|FAIL)' /tmp/qiyu-lyrics-smoke.log; then
    break
  fi
  if ! kill -0 "$pid" 2>/dev/null; then
    break
  fi
  sleep 0.1
done
if rg -q 'QIYU_LYRICS_SMOKE_OK' /tmp/qiyu-lyrics-smoke.log; then
  rg 'QIYU_LYRICS_SMOKE_(LINE|OK)' /tmp/qiyu-lyrics-smoke.log
  exit 0
fi
cat /tmp/qiyu-lyrics-smoke.log
exit 1
