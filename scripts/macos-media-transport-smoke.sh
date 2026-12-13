#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
cd "$ROOT"

platforms/macos/scripts/build-app.sh >/tmp/qiyu-media-transport-smoke-build.log 2>&1
QIYU_MEDIA_TRANSPORT_SMOKE=1 \
  platforms/macos/.build/QiyuNext.app/Contents/MacOS/QiyuNext
