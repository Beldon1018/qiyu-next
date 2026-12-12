#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
CURRENT="$ROOT/work/telemetry-current"
GOLDEN="$ROOT/tests/visual/golden/telemetry"
cd "$ROOT"
scripts/macos-telemetry-fixture.sh "$CURRENT" >/tmp/qiyu-telemetry-fixture-regression.log 2>&1
for file in collapsed.png expanded.png; do
  if ! cmp -s "$GOLDEN/$file" "$CURRENT/$file"; then
    echo "telemetry visual mismatch: $file" >&2
    exit 1
  fi
done
echo 'QIYU_TELEMETRY_REGRESSION_OK'
