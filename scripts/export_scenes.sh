#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
cd "$ROOT"
mkdir -p tests/visual/scenes
cargo run -q -p qiyu-core --example export_scene -- collapsed > tests/visual/scenes/collapsed.json
cargo run -q -p qiyu-core --example export_scene -- expanded > tests/visual/scenes/expanded.json
