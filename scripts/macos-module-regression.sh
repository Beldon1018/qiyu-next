#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
CURRENT="$ROOT/work/module-current"
GOLDEN="$ROOT/tests/visual/golden/modules"
cd "$ROOT"
scripts/macos-module-matrix.sh "$CURRENT" >/tmp/qiyu-module-regression.log 2>&1
for module in music focus tasks today shelf mail; do
  for file in collapsed.png expanded.png; do
    if ! cmp -s "$GOLDEN/$module/$file" "$CURRENT/$module/$file"; then
      echo "module visual mismatch: $module/$file" >&2
      exit 1
    fi
  done
done
echo 'QIYU_MODULE_REGRESSION_OK'
