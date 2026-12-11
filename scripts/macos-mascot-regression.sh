#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
CURRENT="$ROOT/work/mascot-current"
GOLDEN="$ROOT/tests/visual/golden/mascot"
cd "$ROOT"
scripts/macos-mascot-matrix.sh "$CURRENT" >/tmp/qiyu-mascot-regression.log 2>&1
for expression in idle happy curious sleepy alert focus; do
  for file in collapsed.png expanded.png; do
    if ! cmp -s "$GOLDEN/$expression/$file" "$CURRENT/$expression/$file"; then
      echo "mascot visual mismatch: $expression/$file" >&2
      exit 1
    fi
  done
done
echo 'QIYU_MASCOT_REGRESSION_OK'
