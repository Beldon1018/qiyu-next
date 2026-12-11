#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
CURRENT="$ROOT/work/visual-matrix-current"
GOLDEN="$ROOT/tests/visual/golden/matrix"
cd "$ROOT"
scripts/macos-visual-matrix.sh "$CURRENT" >/tmp/qiyu-visual-matrix-regression.log 2>&1
for dir in "$GOLDEN"/*; do
  name="$(basename "$dir")"
  for file in collapsed.png expanded.png; do
    if ! cmp -s "$dir/$file" "$CURRENT/$name/$file"; then
      echo "visual mismatch: $name/$file" >&2
      exit 1
    fi
  done
done
echo 'QIYU_VISUAL_MATRIX_REGRESSION_OK'
