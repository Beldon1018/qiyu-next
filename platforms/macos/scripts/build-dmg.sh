#!/bin/zsh
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/../../.." && pwd)"
cd "$ROOT"
VERSION="${QIYU_VERSION:-$(python3 - <<'PY'
from pathlib import Path
import re
text = Path('Cargo.toml').read_text()
match = re.search(r'^version\s*=\s*"([^"]+)"', text, re.M)
print(match.group(1) if match else '0.1.0')
PY
)}"
APP="${1:-$ROOT/outputs/release/$VERSION/macos-universal/QiyuNext.app}"
OUTPUT="${2:-$ROOT/outputs/release/$VERSION/QiyuNext-$VERSION-macos-universal.dmg}"
if [[ ! -d "$APP" && "${QIYU_SKIP_BUILD:-0}" != "1" ]]; then
  "$ROOT/platforms/macos/scripts/build-universal-app.sh" "$APP"
fi
test -d "$APP"
mkdir -p "$(dirname "$OUTPUT")"
mkdir -p "$ROOT/work"
STAGE="$(mktemp -d "$ROOT/work/dmg-stage.XXXXXX")"
ditto "$APP" "$STAGE/Qiyu Next.app"
ln -s /Applications "$STAGE/Applications"
hdiutil create \
  -volname "Qiyu Next $VERSION" \
  -srcfolder "$STAGE" \
  -ov -format UDZO "$OUTPUT" >/dev/null
hdiutil verify "$OUTPUT" >/dev/null
codesign --force --sign - "$OUTPUT" >/dev/null
codesign --verify --strict "$OUTPUT"
cp "$ROOT/sbom/qiyu-next.cdx.json" "$(dirname "$OUTPUT")/"
(
  cd "$(dirname "$OUTPUT")"
  shasum -a 256 "$(basename "$OUTPUT")" > "$(basename "$OUTPUT").sha256"
)
echo "QIYU_DMG_OK $OUTPUT"
