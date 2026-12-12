#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
OUT="${1:-$ROOT/tests/visual/golden/mail}"
cd "$ROOT"
if [[ "${QIYU_SKIP_BUILD:-0}" != "1" ]]; then
  platforms/macos/scripts/build-app.sh >/tmp/qiyu-mail-fixture-build.log 2>&1
fi
snapshot='{"state":"ready","accountLabel":"me@example.com","messages":[{"id":"m1","from":"GitHub","subject":"Your verification code","snippet":"Use 482193 to finish signing in. This code expires in 10 minutes.","receivedLabel":"12:40","unread":true,"verificationCode":"482193"},{"id":"m2","from":"Linear","subject":"Weekly project digest","snippet":"12 issues completed and 3 reviews are waiting for you.","receivedLabel":"11:18","unread":false,"verificationCode":null},{"id":"m3","from":"Apple","subject":"Your receipt from Apple","snippet":"Thanks for your purchase. Your receipt is attached to this message.","receivedLabel":"09:06","unread":false,"verificationCode":null}],"verificationCode":"482193","error":null}'
QIYU_SKIP_BUILD=1 QIYU_MODULE=mail QIYU_MODULES=music,focus,tasks,today,shelf,mail \
  QIYU_MAIL_FIXTURE_JSON="$snapshot" scripts/macos-visual-capture.sh "$OUT"
echo "QIYU_MAIL_FIXTURE_OK $OUT"
