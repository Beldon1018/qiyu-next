#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
CURRENT="$ROOT/work/module-order-current"
GOLDEN="$ROOT/tests/visual/golden/module-order"
cd "$ROOT"
scripts/macos-module-order-fixture.sh "$CURRENT" >/tmp/qiyu-module-order-regression.log 2>&1
for attempt in {1..5}; do
  mismatch=""
  for file in collapsed.png expanded.png; do
    if ! cmp -s "$GOLDEN/$file" "$CURRENT/$file"; then
      mismatch="$file"
      break
    fi
  done
  if [[ -z "$mismatch" ]]; then
    echo 'QIYU_MODULE_ORDER_REGRESSION_OK'
    exit 0
  fi
  sleep 0.2
done
echo "module order visual mismatch: $mismatch" >&2
exit 1
