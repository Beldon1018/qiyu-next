#!/bin/zsh
set -euo pipefail

if [[ -z "${QIYU_CODESIGN_IDENTITY:-}" ]]; then
  echo "QIYU_CODESIGN_IDENTITY is required (Developer ID Application: ...)" >&2
  exit 78
fi
if [[ -z "${QIYU_NOTARY_PROFILE:-}" && -z "${QIYU_NOTARY_APPLE_ID:-}" ]]; then
  echo "Set QIYU_NOTARY_PROFILE or Apple notary credentials" >&2
  exit 78
fi

ROOT="$(cd "$(dirname "$0")/../../.." && pwd)"
VERSION="${QIYU_VERSION:-$(python3 - "$ROOT/Cargo.toml" <<'PY'
from pathlib import Path
import re, sys
text = Path(sys.argv[1]).read_text()
print(re.search(r'^version\s*=\s*"([^"]+)"', text, re.M).group(1))
PY
)}"
APP="${1:-$ROOT/outputs/release/$VERSION/macos-universal/QiyuNext.app}"
DMG="${2:-$ROOT/outputs/release/$VERSION/QiyuNext-$VERSION-macos-universal.dmg}"

test -d "$APP"
test -f "$DMG"

codesign --force --deep --options runtime --timestamp \
  --sign "$QIYU_CODESIGN_IDENTITY" "$APP"
codesign --verify --deep --strict --verbose=2 "$APP"

if [[ -n "${QIYU_NOTARY_PROFILE:-}" ]]; then
  xcrun notarytool submit "$DMG" --keychain-profile "$QIYU_NOTARY_PROFILE" --wait
else
  xcrun notarytool submit "$DMG" \
    --apple-id "$QIYU_NOTARY_APPLE_ID" \
    --team-id "$QIYU_NOTARY_TEAM_ID" \
    --password "$QIYU_NOTARY_PASSWORD" --wait
fi
xcrun stapler staple "$DMG"
xcrun stapler validate "$DMG"
shasum -a 256 "$DMG" > "$DMG.sha256"
echo "QIYU_SIGN_NOTARIZE_OK $DMG"
