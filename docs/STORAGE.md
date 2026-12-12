# Local storage

Qiyu Next uses one SQLite database per user. Both native shells send UTF-8 JSON
through `qiyu_storage_json(root, request_json)` to `qiyu-storage`. The application
data directory comes from the shell. Rust owns the file name, schema, shared
settings defaults, validation, parameter binding and cache policy. The domain
crate has no storage dependency.

| Platform | Database | SQLite provider |
| --- | --- | --- |
| macOS | `~/Library/Application Support/QiyuNext/qiyu.sqlite3` | System SQLite |
| Windows | `%LOCALAPPDATA%\QiyuNext\qiyu.sqlite3` | SQLite linked into `qiyu_ffi.dll` |

The database is local and unencrypted. New Unix directories use mode `0700`
and new database files use `0600`. Windows inherits the local profile ACL.
Treat copies of this file and the original data as private.

## First use and recovery

Each document imports independently on first use. A successful insert records
revision 1 in the same statement as the validated data. Every later load uses
that row, even if all tasks or shelf items have been deleted. Existing legacy
files and defaults remain unchanged. The app writes subsequent changes only to
SQLite. An older build will see its last pre-migration snapshot.

| Document | macOS source | Windows source |
| --- | --- | --- |
| `settings` | Allowlisted preferences in `UserDefaults` | `settings.json` |
| `theme` | Selected theme and custom palette in `UserDefaults` | `theme.json` |
| `productivity` | `productivity.json` | `productivity.json` |
| `clipboard` | `clipboard.json` | `clipboard.json` |

JSON paths in the table are relative to the application data directory. A
missing source gets the initial defaults. An unreadable or malformed source
keeps that document in memory and leaves its row absent so a repaired source
can be imported on a later launch. A failed read of an existing database never
triggers import. When Settings shows **Some changes may not be saved**, preserve
any new work before exiting. Check free space and permissions, check for another
running instance and keep the original files when troubleshooting. Deleting the
database would lose newer edits and allow retained legacy data to reappear.
Clearing the Shelf only clears eligible items from the live database. The
pre-migration `clipboard.json` may still hold older text.

Only the calendar opt-in is persisted. Calendar events stay in the system
calendar. Mail account configuration includes the host, user name, port and
mailbox. Passwords remain in Keychain or Credential Manager. Email bodies and
verification codes are excluded from this schema. The notification queue,
notification cursor and system notification source remain separate. This
migration covers earlier **Qiyu Next** builds. Importing from the original
Qiyu/Jarvis data directory is tracked separately as H05.

## Schema and ABI

The schema in `crates/qiyu-storage/src/schema.sql` is initialized in an immediate
transaction with `application_id = 0x51495955` and `user_version = 1`. Unrecognized,
newer or damaged databases are preserved. SQLite lock waits are limited to 80 ms
per busy handler. Native settings getters read a cached value between changes.

| Operation | Request fields | Success |
| --- | --- | --- |
| `load` | `kind` | `revision` and `value`, or revision 0 for an absent row |
| `save` | `kind`, `revision`, `value` | New revision and, on initial insert, the canonical value |
| `readLyrics` | `digest` | `value` or `null` |
| `putLyrics` | `digest`, `value` | Empty object |

All requests include `op`. Revision 0 authorizes an insert only. Updates match
both kind and revision to protect against stale writers. Concurrent initial
imports reload the winning row. A later conflicting edit stays local to the
session. Errors carry one code in `error` from `invalid`, `unavailable`, `busy`,
`incompatible` or `conflict`. Release returned strings with `qiyu_string_free`.

## Lyrics cache

Each song uses a SHA-256 digest. On a miss the shell looks up that song's old
JSON in `~/Library/Caches/QiyuNext/Lyrics/` or `%LOCALAPPDATA%\QiyuNext\Cache\Lyrics\`.
There is no directory scan at launch. A newer cached timestamp wins over an
older import. Entries become eligible for refresh after 30 days. Cache reads
and writes remove entries at least 90 days old. A write and its eviction run
in the same transaction, retaining the newest 512 entries within 16 MiB of
encoded payloads. Each entry can occupy up to 512 KiB. These limits apply to
active cached payloads. SQLite may reuse allocated pages and the preserved
legacy files consume separate disk space.

## Verification

Run `cargo test --locked -p qiyu-storage` for schema, contention, rollback,
validation and cache tests. After the native Rust build, run the shell tests
with isolated fixture data.

```sh
QIYU_STORAGE_SMOKE=1 platforms/macos/.build/QiyuNext.app/Contents/MacOS/QiyuNext
dotnet run --project platforms/windows/tests/StorageSmoke -c Release
```

The .NET test uses the Windows DLL on Windows and the release dylib on macOS.
Only a Windows run checks the bundled SQLite DLL integration. The macOS storage
smoke runs before AppKit startup. macOS smoke and visual fixture runs use a
fresh temporary database and bypass production preferences and lyrics files.
