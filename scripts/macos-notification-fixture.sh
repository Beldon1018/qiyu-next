#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
OUT="${1:-$ROOT/tests/visual/golden/notification}"
cd "$ROOT"
platforms/macos/scripts/build-app.sh >/tmp/qiyu-notification-fixture-build.log 2>&1
snapshot='{"items":[{"id":"wechat-1","sourceId":"com.tencent.xinwechat","appName":"微信","title":"产品群","body":"明天十点评审，记得带原型","receivedAtMs":1,"priority":"high","hasAppIcon":true}],"previewMode":"full","doNotDisturb":false}'
QIYU_SKIP_BUILD=1 QIYU_NOTIFICATION_FIXTURE_JSON="$snapshot" \
  QIYU_NOTIFICATION_ICON_FILE="$ROOT/tests/visual/fixtures/album-art.png" \
  scripts/macos-visual-capture.sh "$OUT"
echo "QIYU_NOTIFICATION_FIXTURE_OK $OUT"
