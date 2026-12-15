#!/bin/zsh
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
export QIYU_VERSION="${1:-${QIYU_VERSION:-0.1.0-shell3}}"
exec zsh "$ROOT/platforms/windows-shell/scripts/package-macos.sh"
