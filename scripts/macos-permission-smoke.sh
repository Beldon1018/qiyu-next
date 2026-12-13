#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
OUT="${1:-$ROOT/work/permissions}"
cd "$ROOT"
if [[ "${QIYU_SKIP_BUILD:-0}" != "1" ]]; then
  platforms/macos/scripts/build-app.sh >/tmp/qiyu-permission-build.log 2>&1
fi
python3 - "$ROOT/platforms/macos/.build/QiyuNext.app/Contents/MacOS/QiyuNext" "$OUT" <<'PY'
import os
import subprocess
import sys

environment = os.environ.copy()
environment.update({
    "QIYU_SMOKE": "1",
    "QIYU_REDUCE_MOTION": "0",
    "QIYU_THEME": "graphite",
    "QIYU_DOCK": "top",
    "QIYU_SCALE": "1",
    "QIYU_MASCOT": "idle",
    "QIYU_OLED_SHIFT": "0",
    "QIYU_PERMISSION_DIR": sys.argv[2],
})
if "QIYU_LOCALE" not in environment:
    environment["QIYU_LOCALE"] = "en"
with open("/tmp/qiyu-permission.log", "w", encoding="utf-8") as log:
    try:
        subprocess.run([sys.argv[1]], env=environment, stdout=log, stderr=subprocess.STDOUT, timeout=30)
    except subprocess.TimeoutExpired:
        pass
PY
if ! grep -q 'QIYU_SMOKE_OK' /tmp/qiyu-permission.log || [[ ! -f "$OUT/permissions.png" ]]; then
  cat /tmp/qiyu-permission.log
  exit 1
fi
echo "QIYU_PERMISSION_OK $OUT/permissions.png"
