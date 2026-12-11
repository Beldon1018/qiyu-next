#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/../../.." && pwd)"
cd "$ROOT"
cargo build --locked -p qiyu-ffi --release
mkdir -p platforms/macos/Vendor/QiyuCore
cp target/release/libqiyu_ffi.a platforms/macos/Vendor/QiyuCore/libqiyu_ffi.a
cp crates/qiyu-ffi/include/qiyu_ffi.h platforms/macos/Sources/CQiyuFFI/include/qiyu_ffi.h
