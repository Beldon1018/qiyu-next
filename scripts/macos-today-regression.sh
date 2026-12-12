#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
CURRENT="$ROOT/work/today-current"
GOLDEN="$ROOT/tests/visual/golden/today"
cd "$ROOT"
scripts/macos-today-fixture.sh "$CURRENT" >/tmp/qiyu-today-fixture-regression.log 2>&1
for file in collapsed.png expanded.png; do
  if ! cmp -s "$GOLDEN/$file" "$CURRENT/$file"; then
    echo "today visual mismatch: $file" >&2
    exit 1
  fi
done
echo 'QIYU_TODAY_REGRESSION_OK'
