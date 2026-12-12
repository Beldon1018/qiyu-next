#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
OUT="${1:-$ROOT/tests/visual/golden/default}"
cd "$ROOT"
if [[ "${QIYU_SKIP_BUILD:-0}" != "1" ]]; then
  platforms/macos/scripts/build-app.sh >/tmp/qiyu-visual-build.log 2>&1
fi
pkill -x QiyuNext 2>/dev/null || true
mkdir -p "$OUT"
if [[ -z "${QIYU_MASCOT:-}" ]]; then
  export QIYU_MASCOT=idle
fi
if [[ -z "${QIYU_THEME:-}" ]]; then
  export QIYU_THEME=graphite
fi
if [[ -z "${QIYU_MODULE:-}" ]]; then
  export QIYU_MODULE=music
fi
if [[ -z "${QIYU_DOCK:-}" ]]; then
  export QIYU_DOCK=top
fi
if [[ -z "${QIYU_SCALE:-}" ]]; then
  export QIYU_SCALE=1
fi
if [[ -z "${QIYU_LOCALE:-}" ]]; then
  export QIYU_LOCALE=en
fi
QIYU_VISUAL_DIR="$OUT" platforms/macos/.build/QiyuNext.app/Contents/MacOS/QiyuNext >/tmp/qiyu-visual.log 2>&1 &
pid=$!
for _ in {1..100}; do
  if rg -q 'QIYU_VISUAL_OK' /tmp/qiyu-visual.log; then
    echo "QIYU_VISUAL_OK $OUT"
    exit 0
  fi
  if ! kill -0 "$pid" 2>/dev/null; then
    cat /tmp/qiyu-visual.log
    exit 1
  fi
  sleep 0.1
done
cat /tmp/qiyu-visual.log
exit 1
