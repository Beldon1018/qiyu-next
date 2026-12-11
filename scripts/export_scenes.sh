#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
cd "$ROOT"
mkdir -p tests/visual/scenes
for mode in collapsed expanded; do
  for dock in top bottom left right; do
    cargo run -q -p qiyu-core --example export_scene -- "$mode" "$dock" > "tests/visual/scenes/${mode}-${dock}.json"
  done
done
