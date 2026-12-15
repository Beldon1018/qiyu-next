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

## Pet sprite artwork

The animated pet sprite sheets under `platforms/windows/src/Qiyu.App/Assets/Pet/`
come from the MIT-licensed xiaotang-daozai project and the owner's jarvis-desktop
repository. Copyright belongs to its original authors; the MIT license terms
continue to apply.


## Windows UI shell and AccessKit

- `platforms/windows-shell/` is imported from the owner's MIT-licensed
  `jarvis-desktop` repository; its original `THIRD_PARTY_NOTICES.txt` and
  `LICENSE` are retained inside that directory and shipped in the portable ZIP.
- Windows accessibility uses AccessKit (`accesskit`, `accesskit_winit`,
  `accesskit_windows`, MIT/Apache-2.0; see `platforms/windows-shell/Cargo.lock`).
- The vendored `platforms/windows-shell/vendor/eframe` carries a small patch to
  register an AccessKit adapter for immediate/secondary viewports (notably the
  settings window). Upstream eframe is MIT/Apache-2.0.
