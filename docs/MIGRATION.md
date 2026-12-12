# Migration from Qiyu/Jarvis

Qiyu Next can import a small allowlisted set of preferences from the original
Qiyu or Jarvis application data directory. Migration is explicit: open
**Settings → Modules & Services → Import Old Qiyu Data…** and confirm the
preview. Nothing is imported silently at launch.

## Source discovery

The storage layer derives the legacy locations from the current Qiyu Next data
directory and never accepts an arbitrary path through the ABI:

| Platform | Candidate sources |
| --- | --- |
| macOS | `~/Library/Application Support/Qiyu/settings.txt` and `~/Library/Application Support/Jarvis/settings.txt` |
| Windows | `settings.txt` below `%LOCALAPPDATA%\Qiyu`, `%LOCALAPPDATA%\Jarvis`, `%APPDATA%\Qiyu`, or `%APPDATA%\Jarvis` |

Only regular, non-symlink `settings.txt` files up to 64 KiB are considered. If
both applications are present, the file with the newest modification time wins.
Malformed or empty files are ignored instead of partially imported.

## Allowlist

The migration reads key/value lines and maps only these capabilities:

| Legacy key | Qiyu Next destination |
| --- | --- |
| `dock` | top/bottom/left/right dock |
| `language` | system/English/Simplified Chinese |
| `island_size` | nearest supported 80%, 100%, 120%, or 140% scale |
| `skin` | closest built-in theme, preserving an existing custom palette |
| `read_notifications` | chat-notification capture opt-in |
| `calendar_auto_sync` | calendar opt-in |
| `water_minutes`, `water_start`, `water_end` | water reminder opt-in |
| `sit_remind` | standing reminder opt-in |
| `weather_city` | non-empty weather city |

All other values are ignored. Import merges the mapped fields into the current
Qiyu Next settings document rather than replacing the whole document. Existing
tasks, focus state, Shelf history, module order, custom colors and mail account
metadata therefore remain intact.

The following legacy data is deliberately not imported:

- passwords, app passwords, tokens or Keychain/Credential Manager entries
- diagnostics and logs
- notifications or message bodies
- weather caches, lyrics caches and supporter snapshots
- window position/size and lock files
- plugin or page-order data that has no safe equivalent

## One-time marker and recovery

Before writing, the migration creates the standard pre-import backup under
`backups/`. Settings and the selected theme are updated in one immediate SQLite
transaction. A successful import records `legacy_qiyu_migration_v1` in the
database `metadata` table and commits atomically.

A second import returns `alreadyDone`. A failed transaction rolls back both
documents and the marker. The source `settings.txt` is opened read-only and is
never deleted or modified. The 16-bit legacy preferences may contain private
values, so users should not publish that file.

The SQLite schema advances from version 1 to version 2 by adding the metadata
table. The upgrade runs in a transaction and preserves all existing documents,
lyrics and recovery files. Unknown, newer or structurally incomplete databases
remain rejected.

## Verification

```bash
cargo test --locked -p qiyu-storage
QIYU_STORAGE_SMOKE=1 platforms/macos/.build/QiyuNext.app/Contents/MacOS/QiyuNext
dotnet run --project platforms/windows/tests/StorageSmoke -c Release
```

Tests use temporary Qiyu/Jarvis fixtures only. They cover newest-source
selection, allowlist mapping, sensitive-field exclusion, Unicode city names,
one-time behavior, schema upgrade, transaction rollback and source preservation.
No test reads or changes the user's real Qiyu or Jarvis directory.
