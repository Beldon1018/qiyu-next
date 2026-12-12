#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
CURRENT="$ROOT/work/productivity-current"
GOLDEN="$ROOT/tests/visual/golden/productivity"
cd "$ROOT"
scripts/macos-productivity-fixture.sh "$CURRENT" >/tmp/qiyu-productivity-fixture-regression.log 2>&1
for module in tasks focus; do
  for file in collapsed.png expanded.png; do
    if ! cmp -s "$GOLDEN/$module/$file" "$CURRENT/$module/$file"; then
      echo "productivity visual mismatch: $module/$file" >&2
      exit 1
    fi
  done
done
echo 'QIYU_PRODUCTIVITY_REGRESSION_OK'
