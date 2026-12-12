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

cargo run -q -p qiyu-core --example export_scene -- expanded top focus > \
  "tests/visual/scenes/expanded-module-focus.json"
cargo run -q -p qiyu-core --example export_scene -- expanded top tasks > \
  "tests/visual/scenes/expanded-module-tasks.json"
cargo run -q -p qiyu-core --example export_scene -- expanded top today > \
  "tests/visual/scenes/expanded-module-today.json"
cargo run -q -p qiyu-core --example export_scene -- expanded top shelf > \
  "tests/visual/scenes/expanded-module-shelf.json"
cargo run -q -p qiyu-core --example export_scene -- expanded top mail > \
  "tests/visual/scenes/expanded-module-mail.json"
cargo run -q -p qiyu-core --example export_scene -- expanded top music false zh-cn > \
  "tests/visual/scenes/expanded-zh-cn.json"
