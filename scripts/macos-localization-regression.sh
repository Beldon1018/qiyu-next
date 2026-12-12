#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
CURRENT="$ROOT/work/localization-current"
GOLDEN="$ROOT/tests/visual/golden/localization/zh-cn"
cd "$ROOT"
scripts/macos-localization-capture.sh "$CURRENT" >/tmp/qiyu-localization-regression.log 2>&1
for file in collapsed.png expanded.png; do
  if ! cmp -s "$GOLDEN/island/$file" "$CURRENT/island/$file"; then
    echo "localization visual mismatch: $file" >&2
    exit 1
  fi
done
echo 'QIYU_LOCALIZATION_REGRESSION_OK'
