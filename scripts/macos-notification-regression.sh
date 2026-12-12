#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
CURRENT="$ROOT/work/notification-current"
GOLDEN="$ROOT/tests/visual/golden/notification"
cd "$ROOT"
scripts/macos-notification-fixture.sh "$CURRENT" >/tmp/qiyu-notification-fixture-regression.log 2>&1
for file in collapsed.png expanded.png; do
  if ! cmp -s "$GOLDEN/$file" "$CURRENT/$file"; then
    echo "notification visual mismatch: $file" >&2
    exit 1
  fi
done
echo 'QIYU_NOTIFICATION_REGRESSION_OK'
