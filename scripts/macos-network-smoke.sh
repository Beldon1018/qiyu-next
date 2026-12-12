#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
cd "$ROOT"
if [[ "${QIYU_SKIP_BUILD:-0}" != "1" ]]; then
  platforms/macos/scripts/build-app.sh >/tmp/qiyu-network-build.log 2>&1
fi
QIYU_NETWORK_SMOKE=1 platforms/macos/.build/QiyuNext.app/Contents/MacOS/QiyuNext
