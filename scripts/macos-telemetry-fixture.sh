#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
OUT="${1:-$ROOT/tests/visual/golden/telemetry}"
cd "$ROOT"
platforms/macos/scripts/build-app.sh >/tmp/qiyu-telemetry-fixture-build.log 2>&1
snapshot='{"cpuPercent":18,"gpuPercent":42,"memoryUsedBytes":8589934592,"memoryTotalBytes":17179869184,"networkRxBps":2097152,"networkTxBps":1024,"temperatureC":52,"dateLabel":"12月12日 周六","lunarLabel":"冬月初四","solarTerm":"大雪"}'
QIYU_SKIP_BUILD=1 QIYU_OVERVIEW=1 QIYU_TELEMETRY_FIXTURE_JSON="$snapshot" \
  scripts/macos-visual-capture.sh "$OUT"
echo "QIYU_TELEMETRY_FIXTURE_OK $OUT"
