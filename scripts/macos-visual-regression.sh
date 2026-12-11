#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
CURRENT="$ROOT/work/visual-current"
GOLDEN="$ROOT/tests/visual/golden/default"
cd "$ROOT"
rm -rf "$CURRENT"
mkdir -p "$CURRENT"
scripts/macos-visual-capture.sh "$CURRENT" >/tmp/qiyu-visual-regression-capture.log 2>&1
for file in collapsed.png expanded.png; do
  if ! cmp -s "$GOLDEN/$file" "$CURRENT/$file"; then
    echo "visual mismatch: $file" >&2
    exit 1
  fi
done
echo 'QIYU_VISUAL_REGRESSION_OK'
