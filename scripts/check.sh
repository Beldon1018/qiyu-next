#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
cd "$ROOT"
cargo fmt --all -- --check
cargo test --workspace --locked
cargo clippy --workspace --all-targets --locked -- -D warnings
python3 scripts/generate_tokens.py --check
python3 scripts/update_checklist_progress.py --check
platforms/macos/scripts/build-rust.sh
(cd platforms/macos && swift build && QIYU_STORAGE_SMOKE=1 .build/debug/QiyuNext)
