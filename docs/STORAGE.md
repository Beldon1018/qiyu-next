# Local storage

Qiyu Next uses one SQLite database per user. Both native shells send UTF-8 JSON
through `qiyu_storage_json(root, request_json)` to `qiyu-storage`. The application
data directory comes from the shell. Rust owns the file name, schema, shared
settings defaults, validation, parameter binding and cache policy. The domain
crate has no storage dependency.

| Platform | Database | SQLite provider |
| --- | --- | --- |
| macOS | `~/Library/Application Support/QiyuNext/qiyu.sqlite3` | Bundled SQLite in `qiyu_ffi` |
| Windows | `%LOCALAPPDATA%\QiyuNext\qiyu.sqlite3` | Bundled SQLite in `qiyu_ffi.dll` |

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
The explicit one-time import from Qiyu/Jarvis is documented in
[`MIGRATION.md`](MIGRATION.md).

## Schema and ABI

The schema in `crates/qiyu-storage/src/schema.sql` is initialized in an immediate
transaction with `application_id = 0x51495955` and `user_version = 2`. Schema
version 1 databases are upgraded in a transaction by adding the `metadata`
table; existing documents and lyrics remain unchanged. Unrecognized,
newer or damaged databases are preserved. SQLite lock waits are limited to 80 ms
per busy handler. Native settings getters read a cached value between changes.

| Operation | Request fields | Success |
| --- | --- | --- |
| `load` | `kind` | `revision` and `value`, or revision 0 for an absent row |
| `save` | `kind`, `revision`, `value` | New revision and, on initial insert, the canonical value |
| `readLyrics` | `digest` | `value` or `null` |
| `putLyrics` | `digest`, `value` | Empty object |
| `exportBackup` | none | Versioned backup object |
| `importBackup` | `backup` | Import status and restart requirement |

All requests include `op`. Revision 0 authorizes an insert only. Updates match
both kind and revision to protect against stale writers. Concurrent initial
imports reload the winning row. A later conflicting edit stays local to the
session. Errors carry one code in `error` from `invalid`, `unavailable`, `busy`,
`incompatible`, `conflict`, `tooLarge` or `alreadyDone`. Release returned strings with
`qiyu_string_free`.

## Backup and restore

On Windows, **Settings → Privacy & Data** provides **Export Backup…** and
**Import Backup…**. On macOS these remain in **Modules & Services**.
The settings document includes `frameRateLimit` (0 for display sync, otherwise
15–240, default 60) and `notch` (default false). Earlier settings receive the
defaults when read. Builds from before these fields were added can reject
updated settings because the document validator disallows unknown fields.

A backup is a UTF-8 JSON file of at most 16 MiB with a
stable envelope:

```json
{
  "format": "qiyu-next-backup",
  "schemaVersion": 1,
  "applicationVersion": "0.1.0",
  "exportedAt": 1790000000.0,
  "documents": {
    "settings": { "revision": 3, "value": {} },
    "theme": null,
    "productivity": null,
    "clipboard": null
  },
  "cache": { "lyricsEntries": 12, "lyricsBytes": 42000 }
}
```

`documents` always contains the four allowlisted Qiyu documents. A `null`
document restores that document to its empty state. Lyrics payloads are not
exported; only aggregate cache metadata is included. Passwords, verification
codes, message bodies, notification data, diagnostics, permission state and
operating-system credentials are never included. The backup can still contain private mail
account metadata, tasks, focus state and Shelf text, so users must protect the
file.

Import first parses the complete JSON envelope, checks the format and schema,
validates every document with the same allowlist as normal writes, and rejects
newer schema versions as `incompatible`. It then opens an immediate SQLite
transaction, writes an automatic pre-import recovery snapshot, replaces the
four documents, and commits atomically. A failed write rolls every document
back. The imported source file is never deleted.

Recovery snapshots are stored as `backups/pre-import-<timestamp>-<sequence>.json`
inside the application data directory. Unix directories use mode `0700` and
snapshot files use mode `0600`; Windows inherits the local profile ACL. They use
the same validated backup envelope and can be imported later. The lyrics cache
is independent of document restore and remains intact.

Importing while Qiyu is running cannot hot-reload every native settings store.
The Settings window reports that a restart is required; stale in-memory writers
are rejected by the existing revision check rather than overwriting imported
data. The format uses the existing `serde_json` and `rusqlite` dependencies, so
this feature does not add another third-party package.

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
validation, backup round-trip, privacy, recovery and legacy migration tests. After the native Rust build, run the shell tests
with isolated fixture data.

```sh
QIYU_STORAGE_SMOKE=1 platforms/macos/.build/QiyuNext.app/Contents/MacOS/QiyuNext
dotnet run --project platforms/windows/tests/StorageSmoke -c Release
```

The .NET test uses the Windows DLL on Windows and the release dylib on macOS.
Only a Windows run checks the bundled SQLite DLL integration. The macOS storage
smoke runs before AppKit startup. macOS smoke and visual fixture runs use a
fresh temporary database and bypass production preferences and lyrics files.
