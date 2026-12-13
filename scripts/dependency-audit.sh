#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
cd "$ROOT"
if ! command -v cargo-deny >/dev/null 2>&1; then
  echo "cargo-deny is required: cargo install cargo-deny --locked --version 0.22.3" >&2
  exit 1
fi
cargo deny check advisories bans licenses sources
python3 scripts/generate_sbom.py --check
