#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
OUT="${1:-$ROOT/tests/visual/golden/media}"
cd "$ROOT"
platforms/macos/scripts/build-app.sh >/tmp/qiyu-media-fixture-build.log 2>&1
session='{"id":"fixture","source":"Spotify","title":"Midnight Drive","artist":"Qiyu Signal","album":"Night Transit","durationMs":255000,"positionMs":72000,"state":"playing","canPrevious":true,"canNext":true,"artworkRef":"media-artwork-v1","lyricLine":"A shared signal in the night","systemVolume":0.62,"systemMuted":false}'
QIYU_SKIP_BUILD=1 QIYU_MODULE=music QIYU_STATE=expanded \
  QIYU_MEDIA_FIXTURE_JSON="$session" \
  QIYU_MEDIA_ARTWORK_FILE="$ROOT/tests/visual/fixtures/midnight-drive.png" \
  scripts/macos-visual-capture.sh "$OUT"
echo "QIYU_MEDIA_FIXTURE_OK $OUT"
