#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
CURRENT="$ROOT/work/mail-current"
GOLDEN="$ROOT/tests/visual/golden/mail"
cd "$ROOT"
scripts/macos-mail-fixture.sh "$CURRENT" >/tmp/qiyu-mail-fixture-regression.log 2>&1
for attempt in {1..5}; do
  mismatch=""
  for file in collapsed.png expanded.png; do
    if ! cmp -s "$GOLDEN/$file" "$CURRENT/$file"; then
      mismatch="$file"
      break
    fi
  done
  if [[ -z "$mismatch" ]]; then
    echo 'QIYU_MAIL_REGRESSION_OK'
    exit 0
  fi
  sleep 0.2
done
echo "mail visual mismatch: $mismatch" >&2
exit 1
