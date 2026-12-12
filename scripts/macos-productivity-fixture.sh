#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
OUT="${1:-$ROOT/tests/visual/golden/productivity}"
cd "$ROOT"
platforms/macos/scripts/build-app.sh >/tmp/qiyu-productivity-fixture-build.log 2>&1
rm -rf "$OUT"
mkdir -p "$OUT"
snapshot='{"tasks":[{"id":"t1","title":"Send project update","dueAtMs":null,"dueLabel":"Today 16:00","completed":false,"reminded":false},{"id":"t2","title":"Review accessibility fixes","dueAtMs":null,"dueLabel":"Today 17:30","completed":false,"reminded":false},{"id":"t3","title":"Prepare release notes","dueAtMs":null,"dueLabel":"Tomorrow 09:00","completed":false,"reminded":false},{"id":"t4","title":"Archive design references","dueAtMs":null,"dueLabel":"","completed":true,"reminded":true}],"focus":{"phase":"focus","remainingSeconds":923,"totalSeconds":1500}}'
for module in tasks focus; do
  QIYU_SKIP_BUILD=1 QIYU_MODULE="$module" QIYU_PRODUCTIVITY_FIXTURE_JSON="$snapshot" \
    scripts/macos-visual-capture.sh "$OUT/$module"
done
echo "QIYU_PRODUCTIVITY_FIXTURE_OK $OUT"
