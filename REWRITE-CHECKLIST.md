# Qiyu Next Rewrite Checklist

This checklist is the execution ledger for the clean-room rebuild. A checked
item means the code exists and has been verified locally or in CI.

## 0. New repository and boundaries

- [x] New Git repository, independent of the old Qiyu repository
- [x] Rust workspace with platform-independent core
- [x] C ABI contract for native shells
- [x] Shared design-token source
- [x] macOS AppKit shell skeleton
- [x] Windows WPF/Win32 shell skeleton
- [x] CI jobs for Rust, Swift, and .NET

## 1. Window and interaction foundation

- [x] Fixed transparent canvas model
- [x] macOS non-activating floating panel
- [x] Windows `WS_EX_NOACTIVATE` / `WS_EX_TOOLWINDOW`
- [x] Windows `WM_NCHITTEST` island-only hit region
- [x] macOS pointer-monitor click-through adapter
- [ ] Automated macOS click-through regression
- [x] macOS multi-monitor positioning and display-change handling
- [ ] Windows multi-monitor positioning
- [x] Shared top/bottom/left/right panel placement geometry
- [ ] Native side-dock scene rotation and hit testing
- [ ] Drag and snap behavior

## 2. Shared scene and visual parity

- [x] Rust produces collapsed and expanded scenes
- [x] Both shells consume the same scene contract
- [x] Deterministic JSON scene snapshots
- [ ] macOS renderer consumes every scene element kind
- [ ] Windows renderer consumes every scene element kind
- [ ] Golden screenshots at 1x, 1.25x, 1.5x, and 2x
- [ ] Light/dark and four built-in themes
- [ ] Geometry contract tests for symmetric shoulders
- [ ] Frame-time and static-idle tests

## 3. Product modules

- [ ] Media session and playback controls
- [ ] Apple Music, Spotify, QQ Music, NetEase, Kugou, Kuwo adapters
- [ ] WeChat/QQ/WeCom notifications
- [ ] Bluetooth and AirPods battery parts
- [ ] Weather, calendar, mail, tasks, focus, health
- [ ] Clipboard shelf
- [ ] System performance telemetry
- [ ] Tray menu and settings

## 4. Storage and migration

- [ ] SQLite schema and migrations
- [ ] Settings import from the old app
- [ ] Secret storage through Keychain/Credential Manager
- [ ] Reset and backup flows
- [ ] No dependence on old data directories at runtime

## 5. Packaging and open source

- [ ] macOS app bundle, DMG, code signing, notarization
- [ ] Windows MSIX/NSIS installer and portable ZIP
- [ ] GitHub Actions release workflow
- [ ] Contributor guide, RFC process, security policy
- [ ] Signed release checklist
- [ ] Public v0.1.0 of the new project
