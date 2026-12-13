#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
cd "$ROOT"
if [[ "${QIYU_SKIP_BUILD:-0}" != "1" ]]; then
  platforms/macos/scripts/build-app.sh >/tmp/qiyu-long-run-build.log 2>&1
fi

APP="platforms/macos/.build/QiyuNext.app/Contents/MacOS/QiyuNext"
LOG=/tmp/qiyu-long-run.log
: > "$LOG"
QIYU_ALLOW_MULTIPLE_INSTANCES=1 \
QIYU_DOCK=top \
QIYU_SCALE=1 \
QIYU_OLED_SHIFT=0 \
QIYU_REDUCE_MOTION=1 \
"$APP" >>"$LOG" 2>&1 &
PID=$!
trap 'kill -TERM "$PID" 2>/dev/null || true; wait "$PID" 2>/dev/null || true' EXIT

sleep 3
if ! kill -0 "$PID" 2>/dev/null; then
  cat "$LOG"
  echo "long-run app exited during warmup" >&2
  exit 1
fi

min=0
max=0
for _ in {1..15}; do
  sleep 1
  if ! kill -0 "$PID" 2>/dev/null; then
    cat "$LOG"
    echo "long-run app exited unexpectedly" >&2
    exit 1
  fi
  rss=$(ps -o rss= -p "$PID" | tr -d ' ')
  [[ -z "$rss" ]] && continue
  [[ "$min" -eq 0 || "$rss" -lt "$min" ]] && min="$rss"
  [[ "$rss" -gt "$max" ]] && max="$rss"
done

growth=$((max - min))
if [[ "$growth" -gt 98304 ]]; then
  echo "RSS grew by ${growth} KiB" >&2
  exit 1
fi
echo "QIYU_LONG_RUN_OK rss_min_kib=$min rss_max_kib=$max growth_kib=$growth"
