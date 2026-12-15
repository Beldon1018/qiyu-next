# Unified desktop UI shell (jarvis-desktop, Windows + macOS)

Both Windows and macOS run the owner's `jarvis-desktop` project (Rust + egui,
MIT), imported into `platforms/windows-shell/`, so the product looks and feels
exactly the same on both platforms: pixel-sampled theme colors, glass materials,
notch/capsule shapes, peeking-cat pet animations, and every page layout.

## What comes from where

| Layer | Source |
| --- | --- |
| Island window, pages, settings, animations, pet | `platforms/windows-shell` (jarvis-desktop, vendored egui) |
| Storage documents (SQLite schema v2) | `crates/qiyu-storage` via `qiyu_ffi.dll` (Windows) / `libqiyu_ffi.dylib` (macOS) |
| Domain/state contracts, mail connector, scene model | `crates/qiyu-core`, `crates/qiyu-mail` |
| Legacy WPF shell (kept for reference/regression) | `platforms/windows/src/Qiyu.App` |
| Legacy Swift/AppKit shell (kept for reference/regression) | `platforms/macos` |

The shell keeps its upstream internal core crate as `qiyu-shell-core` (package
rename in `platforms/windows-shell/Cargo.toml`) so it can link the qiyu-next
`qiyu-core` crate at the same time without name collisions. `qiyu-mail` is a
direct path dependency and reuses the shell's vendored `imap` patch.

`platforms/windows-shell/crates/qiyu-backend-bridge` is the seam between the
shell and the new backend. On Windows it links `qiyu_ffi.dll`; on macOS it links
the universal `libqiyu_ffi.dylib` bundled in `QiyuNext.app/Contents/Frameworks`
via `@rpath` (dynamic linking avoids duplicate bundled SQLite symbols and
mirrors the Windows DLL seam). Both use the stable C ABI (`qiyu_abi_version`,
`qiyu_storage_json`, `qiyu_string_free`) and run a real SQLite probe on startup,
writing `qiyu-next-backend.log` into the config directory.

## Build

The backend bridge's `native/` binaries are generated and git-ignored.

```powershell
# 1. Build qiyu-ffi and populate bridge native/qiyu_ffi.{dll,lib}
./scripts/prepare-windows-shell-backend.ps1 -Release

# 2. Build the UI shell (run from platforms/windows-shell, or pass --manifest-path)
cargo build --release --locked --manifest-path platforms/windows-shell/Cargo.toml --bin qiyu

# 3. Assemble the portable folder + zip + SHA-256 sidecar
./scripts/package-windows-shell.ps1 -Version 0.1.0-shell3
```

Ship `qiyu.exe` together with `qiyu_ffi.dll`; the shell links the DLL at
startup, so a missing DLL prevents launch. `scripts/package-windows-shell.ps1`
refuses to clean a staging directory outside `outputs/release/`.

### macOS (same shell, Universal Intel + Apple Silicon)

```zsh
# 1. Build universal qiyu-ffi and populate bridge native/libqiyu_ffi.dylib
zsh scripts/prepare-macos-shell-backend.sh --universal

# 2. Build universal QiyuNext.app (bundles Contents/Frameworks/libqiyu_ffi.dylib),
#    DMG, ZIP and SHA-256 checksums under outputs/release/<version>/macos-universal
zsh scripts/package-macos-shell.sh 0.1.0-shell3
```

`platforms/windows-shell/.cargo/config.toml` sets `@executable_path` and
`@executable_path/../Frameworks` rpaths for both Apple targets. The bridge build
script copies `libqiyu_ffi.dylib` beside development/test binaries. The package
script verifies `otool -L` records `@rpath/libqiyu_ffi.dylib` and runs
`codesign --verify --deep --strict`. macOS data root is
`~/Library/Application Support/QiyuNext` (SQLite, shared with the legacy Swift
shell); shell config stays `~/Library/Application Support/Qiyu`. The old
`platforms/macos` Swift project is retained only as a reference/regression
target.

## Settings sync (stage 2, implemented)

Shell settings live in `settings.txt` (full schema), while product-level shared
preferences are mirrored into the qiyu-next SQLite document store at
`%LOCALAPPDATA%\QiyuNext\qiyu.sqlite3` — the same database the WPF shell
uses, so both shells share one source of truth.

| Shared field | Shell field |
| --- | --- |
| dock | `dock` |
| scale | `island_size` (percent / 100) |
| notch + minimalNotch | `island_shape` + `minimal` |
| language | `language` (zh/en) |
| mascot (adaptive/hidden) | `pet` |
| notificationEnabled / notificationPreview | `notifications` / `notification_preview` |
| standRemindersEnabled | `sit_remind` |
| waterRemindersEnabled | `water_minutes > 0` |

Behavior:

- **Load**: `Settings::load()` overlays shared fields from the SQLite document
  (only when the document exists; defaults never overwrite shell state).
- **Save**: `Settings::save()` merges shared fields into the document with
  optimistic concurrency (revision) and one conflict retry.
- **Kill switch**: `QIYU_NEXT_SYNC=0`; storage root override:
  `QIYU_NEXT_DATA_DIR`.

Maintenance commands (no window, works while another instance runs):

```powershell
qiyu.exe --next-backup  C:\path\backup.json   # export storage backup
qiyu.exe --next-restore C:\path\backup.json   # import (auto pre-snapshot)
qiyu.exe --next-selftest [dir]                 # contract-level SQLite roundtrip
qiyu.exe --next-sync-test                      # Settings::save -> load hook roundtrip
```

Verified result (2026-12-14, re-verified on 2026-12-15 packaged build):
`selftest ok revision=1`, `hook sync ok`, backup export/import roundtrip OK.

Unit tests for the mapping live in `src/next_sync.rs`. Because the test host
links `qiyu_ffi.dll`, run tests with the bridge `native` directory on PATH:

```powershell
$env:PATH = "$PWD\crates\qiyu-backend-bridge\native;" + $env:PATH
cargo test --lib next_sync
```

## Mail (stage 3, implemented)

The shell no longer carries a second TLS/IMAP handshake implementation.
`crates/qiyu-mail/src/session.rs` is the shared transport used by both
qiyu-next and the shell:

- validates DNS mailbox hosts, non-143 TLS ports, usernames and secrets before
  dialing or reading the credential vault (IPv4/IPv6 literals and URL/port
  syntax are rejected);
- enforces TLS 1.2+ with certificate and hostname validation;
- performs the NetEase RFC 2971 `ID` handshake (using a non-colliding `QI1`
  tag) before `LOGIN`, and supports `XOAUTH2`;
- keeps server error text out of UI errors, and the shell redacts credentials;
- the shell still owns its proxy routing, multi-account UI, full-message reader,
  IDLE/push handling, body privacy and folder management.

Verification-code detection keeps the shell's weighted/alphabetic/HTML scorer,
but the shared `qiyu-core::extract_verification_code` result is now positive
evidence for numeric codes while the shell's order-number, amount, URL and date
exclusions still run first.

Tests (2026-12-15): `cargo test --offline --locked -p qiyu-mail -p qiyu-ffi`
(passed 33 + 8); combined serial shell suites (`next_sync::`, `updates::`,
`ui_tests::accessibility::`, `mail::`, `mail_fetch::`, `mail_privacy::`,
`mail_manage::`, `otp::`) passed 120 with 8 live/ignored tests.

## Accessibility (stage 4, implemented)

- `eframe` is built with the `accesskit` feature on Windows.
- The vendored eframe was patched so every window (`Viewport::initialize_window`)
  registers its own `accesskit_winit::Adapter` — including immediate HUD
  viewports such as the separate Settings window — instead of only the root.
- Custom-painted hit controls now publish `WidgetInfo` with stable labels and
  toggle/selected state: the island Settings gear, back button, page arrows and
  page dots, music playback controls, focus timer/phase buttons, hydration
  switches, reminder settings button, mail filters, modal close buttons, and
  `setting_row` switches. Switches also expose a visible keyboard-focus ring.
- `src/accessibility_tests.rs` asserts the AccessKit tree for the expanded
  island, raises `Click` actions to open Settings/playback, toggles a settings
  switch without a pointer, and renders the secondary Settings viewport tree
  with named selected buttons and checkboxes.

Real Windows smoke (2026-12-15): launched the packaged release `qiyu.exe
--settings` with an isolated profile. The island and separate "栖屿设置"
window rendered, `qiyu-next-backend.log` reported `linked via FFI (abi=1),
sqlite schema ok`, and a live UI Automation client read 59 UIA descendants from
the settings HWND, including named sidebar buttons, radio-style choices and
checkboxes (for example `通用`, `外观`, `显示秒数`, `开机启动`). This exercises
the secondary-viewport AccessKit adapter in the real eframe event loop. A
manual Narrator walkthrough is still a release QA item.

## Update verification (stage 5, implemented)

The shell's update metadata and download path now call qiyu-next's shared
`qiyu_core::validate_update_manifest_json`:

- package URLs must be HTTPS with no embedded credentials and no non-default
  port; allowed hosts are derived from the configured fork repositories (plus
  `gitee.com` for the opt-in mirror), never the upstream Qiyu repository;
- direct packages require a 64-hex SHA-256 and bounded size; the download
  verifies exact byte length and digest again before preparing an installer;
- invalid manifest/packages are rejected before any network download starts;
- `AUTO_UPDATE_AVAILABLE` remains `false`: there is still no separate release
  channel, so the shell does not query upstream update feeds.

## Engineering gates and packaging

- Root CI has a `windows-shell` job: prepares the backend bridge from
  `qiyu-ffi`, checks the shell, runs `next_sync`, `updates`, `mail`, `otp` and
  `accessibility` suites, builds a debug shell, validates the portable package
  layout, and checks PowerShell syntax.
- Root CI's `macos` job now builds the same unified egui shell as a Universal
  debug bundle with the universal `libqiyu_ffi.dylib`, runs `next_sync`,
  `updates`, `mail` and `otp` tests, executes the packaged `--next-selftest`,
  and verifies `@rpath/libqiyu_ffi.dylib` plus ad-hoc code signatures. The old
  Swift-specific smoke scripts are legacy references; they are no longer the
  shipping macOS validation path.
- `scripts/prepare-windows-shell-backend.ps1` and
  `scripts/package-windows-shell.ps1` make the bridge + portable build
  reproducible locally and in CI.
- Root backend still runs `cargo fmt --check`, `cargo test --workspace`,
  `cargo clippy ... -D warnings`, cargo-deny and SBOM verification.
- Not yet enforced on the imported shell: repo-wide `cargo fmt --check` and
  clippy `-D warnings` (the upstream shell currently has ~100 existing
  warnings), and a shell-specific CycloneDX SBOM/cargo-deny entry.
- Windows release artifact (2026-12-15): `outputs/release/0.1.0-shell3/` with
  `windows-x64/publish/`, `QiyuNext-0.1.0-shell3-windows-x64.zip` and its
  `.sha256` sidecar. Root backend `cargo fmt --check`, clippy `-D warnings`
  for `qiyu-mail`/`qiyu-ffi`, and workspace tests (with an isolated `APPDATA`)
  pass. macOS universal packaging is implemented in scripts/CI; it requires
  execution on a macOS host with the Apple Rust targets installed for final
  binary validation.

## Migration stages

1. **Done — UI adoption**: jarvis-desktop shell builds from this repo and the
   new storage backend is linked through the C ABI probe.
2. **Done — settings & backup**: shared preferences mirror into `qiyu-storage`
   (see “Settings sync” above); backup/restore via `--next-backup/--next-restore`.
   Remaining: route legacy Qiyu migration into the shell UI.
3. **Done — Mail**: shared `qiyu-mail` transport, host/TLS policy, ID/OAuth
   handshake and shared numeric OTP evidence; multi-account reader/IDLE stays in
   the shell.
4. **Done — Accessibility**: AccessKit on Windows for island and separate
   Settings viewport; tested tree/labels/actions and switch toggling.
5. **Done — Update verification**: shared SHA-256 manifest contract before
   release exposure and downloads.
6. **Done (partial) — Engineering gates**: CI job, bridge prep + portable
   packaging scripts and regression suites are wired. Still open: full shell
   rustfmt/clippy clean-up, shell SBOM/deny coverage.
7. **Open — Core contracts / WPF retirement**: move layout/glance/telemetry
   state into shared `qiyu-core`, route legacy Qiyu migration into the shell UI,
   then retire `platforms/windows/src/Qiyu.App` after parity checks. The WPF
   source remains as reference until those parity checks complete.

## Runtime note

The shell enforces a single instance. When the previously installed 栖屿 is
still running from the tray, exit it first, then launch the new build.
