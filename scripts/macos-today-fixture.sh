#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
OUT="${1:-$ROOT/tests/visual/golden/today}"
cd "$ROOT"
platforms/macos/scripts/build-app.sh >/tmp/qiyu-today-fixture-build.log 2>&1
snapshot='{"weather":{"location":"上海, 中国","temperatureC":12,"apparentC":10,"humidity":70,"windKph":12.5,"highC":14,"lowC":7,"weatherCode":3,"hourly":[{"time":"14:00","temperatureC":12,"weatherCode":3},{"time":"15:00","temperatureC":12,"weatherCode":3},{"time":"16:00","temperatureC":11,"weatherCode":3},{"time":"17:00","temperatureC":11,"weatherCode":3},{"time":"18:00","temperatureC":10,"weatherCode":1}]},"calendar":{"authorized":true,"entries":[{"id":"e1","title":"Design review","timeLabel":"14:00","allDay":false},{"id":"e2","title":"Release checklist","timeLabel":"16:30","allDay":false},{"id":"e3","title":"Deep work","timeLabel":"20:00","allDay":false}]}}'
QIYU_SKIP_BUILD=1 QIYU_MODULE=today QIYU_DAILY_FIXTURE_JSON="$snapshot" \
  scripts/macos-visual-capture.sh "$OUT"
echo "QIYU_TODAY_FIXTURE_OK $OUT"
