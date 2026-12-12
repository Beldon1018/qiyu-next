# Third-party notices

## Inter

The bundled UI font is Inter, sourced from the Google Fonts Inter distribution.

- Project: https://github.com/rsms/inter
- License: SIL Open Font License 1.1
- License text: `assets/fonts/OFL.txt`

The font is bundled as an application resource on both macOS and Windows.

## Rust IMAP and mail parsing

- `imap` 2.4.1 — MIT OR Apache-2.0
- `mailparse` 0.19.0 — 0BSD
- `native-tls` 0.2.18 — MIT OR Apache-2.0

These crates implement the separate `qiyu-mail` connector. They are not linked
into the platform-independent `qiyu-core` domain crate.

## Rust local storage

- `rusqlite` 0.32.1 — MIT
- `libsqlite3-sys` 0.30.1 — MIT
- SQLite 3.46.0 — public domain, bundled on Windows

`qiyu-storage` uses the system SQLite library on macOS and Linux. The Windows
build links SQLite into the native Rust library.
