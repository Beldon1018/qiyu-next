# Shell Controls and Settings

## Tray menu

macOS exposes an `NSStatusItem`; Windows exposes a notification-area `NotifyIcon`.
Both menus provide:

- Show Island / Hide Island
- Settings…
- Theme Editor…
- Quit Qiyu Next

Manual hiding is tracked separately from full-screen and sleep suspension. The
island returns only when it is manually visible, no full-screen app is active,
and the session is awake.

## Settings window

Open Settings from the system menu or the sliders button on the island. The
three pages are **Appearance**, **Modules & Services**, and **Alerts**. The
appearance page previews the selected theme name and palette. The About and
Close actions stay visible across all three pages.

The available settings include

- built-in/custom theme selection and a shortcut to the theme editor
- top, bottom, left, or right dock selection
- 80%, 100%, 120%, or 140% canvas scale
- motion mode: follow system, always reduce, or always animate
- mascot mode: adaptive or a pinned expression
- language: follow system, English, or Simplified Chinese
- notification capture, preview privacy, and do-not-disturb
- weather city and opt-in calendar access
- independent water and standing wellness reminders
- module visibility and ordering through **Manage Modules…**
- IMAP mail account setup, connection testing, and password removal
- versioned backup export and import with restart feedback
- explicit one-time preference import from Qiyu/Jarvis data directories
- a Permissions window for Accessibility, chat/reminder notifications, Calendar, Screen Recording and mail credentials
- island visibility

The Shelf and Mail modules are disabled by default. Enabling Shelf starts local
clipboard capture; disabling it stops capture immediately without deleting
existing history. Mail secrets are stored in macOS Keychain or Windows Credential
Manager, never in the regular settings file. Permission request attempts are
kept separately and are never included in exported backups; see
[`PERMISSIONS.md`](PERMISSIONS.md). Legacy preference mapping and exclusions are
documented in [`MIGRATION.md`](MIGRATION.md).

Theme, dock, motion, mascot, notification, productivity, and visibility changes
apply immediately. Scale, language, and imported backups are applied on the next
launch. A backup import creates an automatic pre-import recovery snapshot and
never exports passwords or operating-system credentials; see
[local storage](STORAGE.md#backup-and-restore).

## Persistence

Both shells save preferences in [local SQLite storage](STORAGE.md). First use
imports allowlisted macOS preferences or Windows `settings.json`. The shared
model fills in missing defaults. Settings displays a warning when changes may
remain in memory only.

Theme selection remains in the theme store described in `THEMES.md`. Existing
`QIYU_DOCK`, `QIYU_SCALE`, `QIYU_REDUCE_MOTION`, and `QIYU_MASCOT` environment
variables still override persisted values for deterministic tests.

## Verification

```bash
./scripts/macos-smoke.sh
./scripts/macos-settings-capture.sh
./scripts/macos-productivity-smoke.sh
./scripts/macos-clipboard-smoke.sh
./scripts/macos-module-settings-capture.sh
./scripts/macos-mail-account-capture.sh
./scripts/macos-mail-credential-smoke.sh
```

Smoke coverage checks the status menu structure, settings-window construction,
and settings persistence round-trip. The settings capture writes
`settings.png` for visual review. Set `QIYU_SETTINGS_PAGE` to `0`, `1` or `2` to capture each page.
