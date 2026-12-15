#!/bin/zsh
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
NATIVE="$ROOT/platforms/windows-shell/crates/qiyu-backend-bridge/native"
PROFILE="${QIYU_BACKEND_PROFILE:-release}"
UNIVERSAL=0

for arg in "$@"; do
  case "$arg" in
    --universal) UNIVERSAL=1 ;;
    --debug) PROFILE=debug ;;
    --release) PROFILE=release ;;
    *) echo "unknown argument: $arg" >&2; exit 2 ;;
  esac
done
if [[ "$PROFILE" != "release" && "$PROFILE" != "debug" ]]; then
  echo "QIYU_BACKEND_PROFILE must be release or debug" >&2
  exit 2
fi

cd "$ROOT"
mkdir -p "$NATIVE"

build_ffi() {
  local target="$1"
  if [[ "$PROFILE" == "release" ]]; then
    if [[ -n "$target" ]]; then
      cargo build --release --locked -p qiyu-ffi --target "$target"
    else
      cargo build --release --locked -p qiyu-ffi
    fi
  else
    if [[ -n "$target" ]]; then
      cargo build --locked -p qiyu-ffi --target "$target"
    else
      cargo build --locked -p qiyu-ffi
    fi
  fi
}

if [[ "$UNIVERSAL" == "1" ]]; then
  for target in x86_64-apple-darwin aarch64-apple-darwin; do
    build_ffi "$target"
  done
  lipo -create \
    "$ROOT/target/x86_64-apple-darwin/$PROFILE/libqiyu_ffi.dylib" \
    "$ROOT/target/aarch64-apple-darwin/$PROFILE/libqiyu_ffi.dylib" \
    -output "$NATIVE/libqiyu_ffi.dylib"
else
  build_ffi ""
  HOST="$(rustc -vV | awk '/host:/ {print $2}')"
  for dir in "$ROOT/target/$HOST/$PROFILE" "$ROOT/target/$PROFILE"; do
    if [[ -f "$dir/libqiyu_ffi.dylib" ]]; then
      cp "$dir/libqiyu_ffi.dylib" "$NATIVE/libqiyu_ffi.dylib"
      break
    fi
  done
fi

if [[ ! -f "$NATIVE/libqiyu_ffi.dylib" ]]; then
  echo "libqiyu_ffi.dylib was not produced; ensure macOS Rust targets are installed" >&2
  exit 1
fi
install_name_tool -id @rpath/libqiyu_ffi.dylib "$NATIVE/libqiyu_ffi.dylib"
codesign --force --sign - "$NATIVE/libqiyu_ffi.dylib" >/dev/null 2>&1 || true
lipo -info "$NATIVE/libqiyu_ffi.dylib"
echo "macOS backend bridge ready: $NATIVE/libqiyu_ffi.dylib"
