#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/../../.." && pwd)"
cd "$ROOT"
export MACOSX_DEPLOYMENT_TARGET="${MACOSX_DEPLOYMENT_TARGET:-13.0}"
cargo build --locked -p qiyu-ffi --release
mkdir -p platforms/macos/Vendor/QiyuCore
if ! cmp -s target/release/libqiyu_ffi.a platforms/macos/Vendor/QiyuCore/libqiyu_ffi.a; then
  cp target/release/libqiyu_ffi.a platforms/macos/Vendor/QiyuCore/libqiyu_ffi.a
fi
if ! cmp -s crates/qiyu-ffi/include/qiyu_ffi.h platforms/macos/Sources/CQiyuFFI/include/qiyu_ffi.h; then
  cp crates/qiyu-ffi/include/qiyu_ffi.h platforms/macos/Sources/CQiyuFFI/include/qiyu_ffi.h
fi
