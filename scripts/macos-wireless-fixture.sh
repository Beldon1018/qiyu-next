#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
OUT="${1:-$ROOT/tests/visual/golden/wireless}"
cd "$ROOT"
platforms/macos/scripts/build-app.sh >/tmp/qiyu-wireless-fixture-build.log 2>&1
snapshot='{"devices":[{"id":"airpods-pro","name":"AirPods Pro","kind":"earbuds","connected":true,"address":"AA:BB:CC:DD:EE:FF","batteryParts":[{"id":"left","label":"L","level":82,"charging":false},{"id":"right","label":"R","level":77,"charging":false},{"id":"case","label":"Case","level":61,"charging":false}]}],"bluetoothAvailable":true}'
QIYU_SKIP_BUILD=1 QIYU_OVERVIEW=1 QIYU_WIRELESS_FIXTURE_JSON="$snapshot" \
  scripts/macos-visual-capture.sh "$OUT"
echo "QIYU_WIRELESS_FIXTURE_OK $OUT"
