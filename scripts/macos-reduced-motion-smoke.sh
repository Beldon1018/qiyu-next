#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
cd "$ROOT"
platforms/macos/scripts/build-app.sh >/tmp/qiyu-reduced-motion-build.log 2>&1
pkill -x QiyuNext 2>/dev/null || true
python3 - "$ROOT/platforms/macos/.build/QiyuNext.app/Contents/MacOS/QiyuNext" <<'PY'
import os
import subprocess
import sys

environment = os.environ.copy()
environment.update({
    "QIYU_SMOKE": "1",
    "QIYU_REDUCE_MOTION": "1",
    "QIYU_THEME": "graphite",
    "QIYU_LOCALE": "en",
    "QIYU_DOCK": "top",
    "QIYU_SCALE": "1",
    "QIYU_MASCOT": "idle",
    "QIYU_OLED_SHIFT": "0",
})
with open("/tmp/qiyu-reduced-motion-smoke.log", "w", encoding="utf-8") as log:
    try:
        subprocess.run([sys.argv[1]], env=environment, stdout=log, stderr=subprocess.STDOUT, timeout=20)
    except subprocess.TimeoutExpired:
        pass
PY
if ! rg -q 'QIYU_SMOKE_OK' /tmp/qiyu-reduced-motion-smoke.log; then
  cat /tmp/qiyu-reduced-motion-smoke.log
  exit 1
fi
echo 'QIYU_REDUCED_MOTION_SMOKE_OK'
