#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
OUT="${1:-$ROOT/tests/visual/golden/shelf}"
cd "$ROOT"
if [[ "${QIYU_SKIP_BUILD:-0}" != "1" ]]; then
  platforms/macos/scripts/build-app.sh >/tmp/qiyu-shelf-fixture-build.log 2>&1
fi
snapshot='{"items":[{"id":"c1","text":"cargo test --workspace --locked","pinned":true,"createdAt":4},{"id":"c2","text":"https://github.com/beldon1018/qiyu-next","pinned":true,"createdAt":3},{"id":"c3","text":"swift build --package-path platforms/macos","pinned":false,"createdAt":2},{"id":"c4","text":"Open-Meteo forecast request for Shanghai","pinned":false,"createdAt":1}]}'
QIYU_SKIP_BUILD=1 QIYU_MODULE=shelf QIYU_MODULES=music,focus,tasks,today,shelf \
  QIYU_SHELF_FIXTURE_JSON="$snapshot" scripts/macos-visual-capture.sh "$OUT"
echo "QIYU_SHELF_FIXTURE_OK $OUT"
