#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
CURRENT="$ROOT/work/wireless-current"
GOLDEN="$ROOT/tests/visual/golden/wireless"
cd "$ROOT"
scripts/macos-wireless-fixture.sh "$CURRENT" >/tmp/qiyu-wireless-fixture-regression.log 2>&1
for file in collapsed.png expanded.png; do
  if ! cmp -s "$GOLDEN/$file" "$CURRENT/$file"; then
    echo "wireless visual mismatch: $file" >&2
    exit 1
  fi
done
echo 'QIYU_WIRELESS_REGRESSION_OK'
