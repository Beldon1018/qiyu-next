#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/../../.." && pwd)"
cd "$ROOT"
export MACOSX_DEPLOYMENT_TARGET="${MACOSX_DEPLOYMENT_TARGET:-13.0}"
TARGETS=(aarch64-apple-darwin x86_64-apple-darwin)
for target in "${TARGETS[@]}"; do
  cargo build --locked -p qiyu-ffi --release --target "$target"
done
mkdir -p platforms/macos/Vendor/QiyuCore
lipo -create \
  "target/aarch64-apple-darwin/release/libqiyu_ffi.a" \
  "target/x86_64-apple-darwin/release/libqiyu_ffi.a" \
  -output "platforms/macos/Vendor/QiyuCore/libqiyu_ffi.a"
cp crates/qiyu-ffi/include/qiyu_ffi.h \
  platforms/macos/Sources/CQiyuFFI/include/qiyu_ffi.h
lipo -info platforms/macos/Vendor/QiyuCore/libqiyu_ffi.a
