#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
OUT="${1:-$ROOT/work/module-settings}"
cd "$ROOT"
platforms/macos/scripts/build-app.sh >/tmp/qiyu-module-settings-build.log 2>&1
pkill -x QiyuNext 2>/dev/null || true
python3 - "$ROOT/platforms/macos/.build/QiyuNext.app/Contents/MacOS/QiyuNext" "$OUT" <<'PY'
import os
import subprocess
import sys
environment = os.environ.copy()
environment.update({
    "QIYU_SMOKE": "1",
    "QIYU_MODULE_SETTINGS_DIR": sys.argv[2],
    "QIYU_REDUCE_MOTION": "0",
    "QIYU_THEME": "graphite",
    "QIYU_DOCK": "top",
    "QIYU_SCALE": "1",
    "QIYU_MASCOT": "idle",
    "QIYU_OLED_SHIFT": "0",
    "QIYU_LOCALE": "en",
})
with open("/tmp/qiyu-module-settings.log", "w", encoding="utf-8") as log:
    try:
        subprocess.run([sys.argv[1]], env=environment, stdout=log, stderr=subprocess.STDOUT, timeout=20)
    except subprocess.TimeoutExpired:
        pass
PY
if ! rg -q 'QIYU_SMOKE_OK' /tmp/qiyu-module-settings.log || [[ ! -f "$OUT/modules.png" ]]; then
  cat /tmp/qiyu-module-settings.log
  exit 1
fi
echo "QIYU_MODULE_SETTINGS_OK $OUT/modules.png"
