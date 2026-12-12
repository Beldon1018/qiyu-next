#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
CURRENT="$ROOT/work/shelf-current"
GOLDEN="$ROOT/tests/visual/golden/shelf"
cd "$ROOT"
scripts/macos-shelf-fixture.sh "$CURRENT" >/tmp/qiyu-shelf-fixture-regression.log 2>&1
for attempt in {1..5}; do
  mismatch=""
  for file in collapsed.png expanded.png; do
    if ! cmp -s "$GOLDEN/$file" "$CURRENT/$file"; then
      mismatch="$file"
      break
    fi
  done
  if [[ -z "$mismatch" ]]; then
    echo 'QIYU_SHELF_REGRESSION_OK'
    exit 0
  fi
  sleep 0.2
done
echo "shelf visual mismatch: $mismatch" >&2
exit 1
