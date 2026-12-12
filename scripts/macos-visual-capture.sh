#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
OUT="${1:-$ROOT/tests/visual/golden/default}"
cd "$ROOT"
if [[ "${QIYU_SKIP_BUILD:-0}" != "1" ]]; then
  platforms/macos/scripts/build-app.sh >/tmp/qiyu-visual-build.log 2>&1
fi
mkdir -p "$OUT"
if [[ -z "${QIYU_MASCOT:-}" ]]; then
  export QIYU_MASCOT=idle
fi
if [[ -z "${QIYU_THEME:-}" ]]; then
  export QIYU_THEME=graphite
fi
if [[ -z "${QIYU_MODULE:-}" ]]; then
  export QIYU_MODULE=music
fi
if [[ -z "${QIYU_DOCK:-}" ]]; then
  export QIYU_DOCK=top
fi
if [[ -z "${QIYU_SCALE:-}" ]]; then
  export QIYU_SCALE=1
fi
if [[ -z "${QIYU_LOCALE:-}" ]]; then
  export QIYU_LOCALE=en
fi
# Pin user-overridable preferences. Only fixtures choose additional modules.
export QIYU_MODULES="${QIYU_MODULES:-music,focus,tasks,today}"
export QIYU_MODULE_ORDER="${QIYU_MODULE_ORDER:-music,focus,tasks,today,shelf,mail}"
export QIYU_OLED_SHIFT=0
export QIYU_VISUAL_DIR="$OUT"
python3 - "$ROOT/platforms/macos/.build/QiyuNext.app/Contents/MacOS/QiyuNext" <<'PYTHON'
import subprocess
import sys

result = subprocess.run([sys.argv[1]], capture_output=True, text=True, timeout=20)
if result.returncode or "QIYU_VISUAL_OK" not in result.stdout:
    sys.exit(result.stdout + result.stderr)
PYTHON
echo "QIYU_VISUAL_OK $OUT"
