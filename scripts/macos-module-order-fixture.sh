#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
OUT="${1:-$ROOT/tests/visual/golden/module-order}"
cd "$ROOT"
if [[ "${QIYU_SKIP_BUILD:-0}" != "1" ]]; then
  platforms/macos/scripts/build-app.sh >/tmp/qiyu-module-order-build.log 2>&1
fi
QIYU_SKIP_BUILD=1 QIYU_MODULE=tasks \
  QIYU_MODULE_ORDER=tasks,shelf,music,focus,today \
  QIYU_MODULES=music,tasks,focus,shelf \
  scripts/macos-visual-capture.sh "$OUT"
echo "QIYU_MODULE_ORDER_FIXTURE_OK $OUT"
