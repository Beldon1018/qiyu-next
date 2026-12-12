#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
CURRENT="$ROOT/work/media-current"
GOLDEN="$ROOT/tests/visual/golden/media"
cd "$ROOT"
scripts/macos-media-fixture.sh "$CURRENT" >/tmp/qiyu-media-fixture-regression.log 2>&1
for file in collapsed.png expanded.png; do
  if ! cmp -s "$GOLDEN/$file" "$CURRENT/$file"; then
    echo "media visual mismatch: $file" >&2
    exit 1
  fi
done
echo 'QIYU_MEDIA_REGRESSION_OK'
