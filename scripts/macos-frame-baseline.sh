#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
cd "$ROOT"
QIYU_STRICT_FRAME_BASELINE=1 scripts/macos-smoke.sh >/dev/null
baseline="$(rg 'QIYU_FRAME_BASELINE' /tmp/qiyu-smoke.log | tail -1)"
if [[ -z "$baseline" ]]; then
  echo "missing frame baseline output" >&2
  exit 1
fi
echo "$baseline"
echo 'QIYU_FRAME_BASELINE_OK'
