#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
OUT="${1:-$ROOT/tests/visual/golden/mascot}"
cd "$ROOT"
platforms/macos/scripts/build-app.sh >/tmp/qiyu-mascot-matrix-build.log 2>&1
mkdir -p "$OUT"

capture() {
  local expression="$1"
  QIYU_SKIP_BUILD=1 QIYU_OVERVIEW=1 QIYU_MASCOT="$expression" \
    scripts/macos-visual-capture.sh "$OUT/$expression"
}

for expression in idle happy curious sleepy alert focus; do
  capture "$expression"
done

echo "QIYU_MASCOT_MATRIX_OK $OUT"
