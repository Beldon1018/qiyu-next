# Clipboard History and Shelf

## Product behavior

The shared `Shelf` module is a local text clipboard history and quick-copy
shelf. It is disabled by default and must be enabled from **Settings → Modules & Services → Manage Modules…**.

- Click a row to copy it back to the system clipboard.
- Use the pin control to keep a snippet above recent items.
- Delete individual items with `×`.
- **Clear** removes unpinned history and preserves pinned snippets.
- `Space` copies the first visible shelf item.
- Selected/disabled module preferences are available at runtime.

## Capture rules

Each shell polls the system clipboard only while the Shelf module is enabled:

- macOS checks `NSPasteboard` and ignores the standard concealed, transient, and
  auto-generated marker types.
- Windows reads the clipboard sequence number and respects
  `ExcludeClipboardContentFromMonitorProcessing` and
  `CanIncludeInClipboardHistory=false` markers.

The following content is skipped:

- blank or whitespace-only text
- text longer than 20,000 UTF-8 bytes/characters
- the app's own copy-back write
- password-manager entries that advertise a supported privacy marker

macOS also accepts URL and file-URL pasteboard values. Windows stores plain
Unicode text, including URLs copied as text. Images, rich text, and binary
clipboard formats are not stored in this milestone.

## Persistence and limits

- The `clipboard` document in [local SQLite storage](STORAGE.md) imports `clipboard.json` once
- Maximum history: 100 items
- Duplicate text moves back to the top instead of creating a second row
- Pinned items sort first and survive **Clear**
- Data never leaves the local machine

Disabling the Shelf module stops capture immediately. Existing history remains on
disk until the user clears or deletes it. Clearing the live history leaves the
pre-migration `clipboard.json` file unchanged.

## Verification

```bash
scripts/macos-clipboard-smoke.sh
scripts/macos-shelf-regression.sh
scripts/macos-module-order-regression.sh
cargo test -p qiyu-core shelf
```

The smoke test covers deduplication, completion, pinning, clearing unpinned
items, persistence, reload, and deletion. Visual regressions cover the populated
Shelf scene and a custom module order with Today disabled.

## Known limits

- Rich content and image thumbnails are not implemented.
- Search and multi-select are not implemented yet.
- Windows clipboard polling is compiled but still needs a native Windows runtime
  regression pass.
