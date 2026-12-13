# Diagnostics and bounded logs

## Sanitized report

**Copy Diagnostics** produces a plain-text support summary. Before clipboard or
UI use, every field passes through the shared Rust sanitizer
`qiyu_diagnostics_sanitize`.

The sanitizer replaces or redacts:

- the current Unix or Windows home/profile path
- `/Users/<name>` and `/home/<name>` path segments
- `C:\Users\<name>` profile segments
- email addresses
- password, token, authorization, cookie, secret and credential assignments
- user-content assignments such as `title`, `artist`, `body`, `message`,
  `lyric`, `value`, `id`, `email` and `username`
- long opaque tokens
- output beyond the configured UTF-8 byte limit

The report still contains version, ABI, OS, architecture, locale, display
geometry and non-sensitive configuration flags. Custom theme names are replaced
with `custom`; built-in theme IDs are retained.

## Diagnostic bundle

**Save Diagnostic Bundle…** writes one UTF-8 JSON file:

```text
qiyu-diagnostics-YYYYMMDD-HHMMSS.qiyudiag.json
```

The bundle contains:

- format `qiyu-next-diagnostics` and schema version 1
- generation timestamp
- sanitized report and redaction/truncation flags
- bounded sanitized log excerpts
- the exact byte limits used

Limits are fail-closed:

| Limit | Value |
| --- | ---: |
| Entire bundle | 256 KiB |
| Report | 64 KiB |
| Each log excerpt | 16 KiB |
| Combined log excerpts | 64 KiB |

If logs make the bundle exceed 256 KiB, logs are removed and
`logsDroppedForSize` is set. The report and schema remain valid. Files are
written atomically and Unix temporary saves use mode `0600`.

The bundle never includes mail passwords, Keychain/Credential Manager values,
notification queue contents, clipboard text, full media metadata, permission
credentials or raw unredacted logs.

## Debug log rotation

macOS debug switches write only to this fixed allowlist below `/tmp`:

- `qiyu-notification-debug.log`
- `qiyu-media-debug.log`
- `qiyu-media-ax.log`
- `qiyu-daily-debug.log`
- `qiyu-productivity-debug.log`
- `qiyu-wireless-debug.log`

Each active log is capped at 256 KiB. Rotation keeps one `.previous` file, also
capped at 256 KiB, so each subsystem uses at most 512 KiB. Writes are serialized
and new files use mode `0600`.

Windows installs a bounded `TraceListener`. Warning messages are written to:

```text
%LOCALAPPDATA%\QiyuNext\Logs\qiyu-diagnostics.log
```

The current file and `.previous` use the same 256 KiB + 256 KiB policy. Logging
failures are ignored and never affect the shell.

## Verification

```bash
cargo test --locked -p qiyu-core -p qiyu-ffi
./scripts/macos-diagnostics-smoke.sh
./scripts/macos-smoke.sh
dotnet run --project platforms/windows/tests/PermissionSmoke -c Release
```

Rust tests cover Unix/Windows profile paths, email addresses, sensitive and
multiline user content, opaque tokens, UTF-8-safe truncation and the C ABI.
macOS smoke covers report/bundle size limits and `256 KiB + 256 KiB` rotation.
The .NET smoke exercises the shared sanitizer through `qiyu_ffi` and verifies
temporary Windows log rotation.
