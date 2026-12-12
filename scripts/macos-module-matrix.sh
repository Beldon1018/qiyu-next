#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
OUT="${1:-$ROOT/tests/visual/golden/modules}"
cd "$ROOT"
platforms/macos/scripts/build-app.sh >/tmp/qiyu-module-matrix-build.log 2>&1
rm -rf "$OUT"
mkdir -p "$OUT"

for module in music focus tasks today shelf mail; do
  QIYU_SKIP_BUILD=1 QIYU_THEME=graphite QIYU_MODULE="$module" \
    QIYU_MODULES=music,focus,tasks,today,shelf,mail QIYU_MASCOT=idle \
    scripts/macos-visual-capture.sh "$OUT/$module"
done

echo "QIYU_MODULE_MATRIX_OK $OUT"
