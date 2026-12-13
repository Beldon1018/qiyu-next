# About, Updates, Diagnostics, and Restart

## About

The About window is available from the tray menu, the settings window, or the
tray `Check for Updates` entry. It shows:

- app version and build
- MIT OR Apache-2.0 licensing
- optional repository URL from `QIYU_REPOSITORY_URL`
- update status
- diagnostics actions
- restart action

## Update checks

Update checking is semantic and uses the shared Rust version comparator through
`qiyu_version_compare`.

Set `QIYU_UPDATE_FEED` to an HTTPS JSON endpoint on one of the default GitHub
hosts or on an exact host listed in `QIYU_UPDATE_ALLOWED_HOSTS`. Redirects are
blocked and the release URL in the manifest is checked by the same policy. See
[`NETWORK.md`](NETWORK.md).

```json
{
  "version": "0.2.0",
  "url": "https://github.com/example/qiyu/releases/tag/v0.2.0",
  "sha256": "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef",
  "size": 123456789,
  "notes": "Release notes"
}
```

SHA-256 and size are optional for a release page but required when the manifest
points directly to a package artifact. See
[`SUPPLY-CHAIN.md`](SUPPLY-CHAIN.md).

When no feed is configured, the UI reports `Update channel not configured`
instead of pretending the app is up to date. The update action opens the release
URL; automatic download and installation remain part of I09.

## Diagnostics

Diagnostics include only app version/build and FFI ABI, OS, architecture, locale,
display geometry and non-sensitive configuration flags. Every report passes
through the shared Rust redactor before copy or save.

**Save Diagnostic Bundle…** writes a single `.qiyudiag.json` file no larger than
256 KiB. Logs are limited to 16 KiB per excerpt and dropped entirely if the
bundle would exceed its cap. Unix home paths, Windows profile paths, email
addresses, secrets, media/notification content and user-defined titles are
redacted before serialization.

See [`DIAGNOSTICS.md`](DIAGNOSTICS.md) for the bundle schema, redaction rules and
log rotation limits.

## Restart

Restart launches the current executable again and terminates the existing
process. It is exposed from the About window on both platforms.

## Verification

```bash
./scripts/macos-about-capture.sh
```

Smoke coverage builds the About window, validates sanitized diagnostics and
bundle size limits, verifies 256 KiB log rotation, and checks semantic version
comparison through the C ABI and Rust tests.

## Module and clipboard diagnostics

Diagnostics intentionally exclude clipboard contents and mail passwords. Support
reports may include the count of enabled modules, their order, whether Shelf
capture is enabled, and whether an IMAP account is configured, but never clipboard
text, pinned snippets, credentials, mail bodies, or verification codes.
