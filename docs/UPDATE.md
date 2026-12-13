# Update Channel

The native shells read `QIYU_UPDATE_FEED`, an HTTPS JSON URL that passes the
shared update host allowlist. A package URL must be a direct artifact URL with
a matching SHA-256 and size; a release-page URL is only opened in the browser
and is never installed automatically.

Generate a manifest after building an artifact:

```bash
python3 scripts/generate-update-manifest.py \
  --version 0.1.0 \
  --artifact outputs/release/0.1.0/QiyuNext-0.1.0-macos-universal.dmg \
  --url https://github.com/Beldon1018/qiyu-next/releases/download/v0.1.0/QiyuNext-0.1.0-macos-universal.dmg \
  --output outputs/release/0.1.0/qiyu-update.json
```

The downloader uses the shared network policy, verifies the byte count and
SHA-256 before extracting, and replaces the application only from a verified
package. Unsigned development packages still require the user to confirm the
install action. A production channel must additionally be Developer ID signed,
notarized, and/or Authenticode signed as appropriate.
