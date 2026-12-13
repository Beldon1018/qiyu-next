# Regression Matrix

The release gate separates deterministic CI checks from native hardware
validation. A cross-build or visual fixture never counts as a native display or
installer test.

| Area | macOS | Windows | Evidence |
| --- | --- | --- | --- |
| Scene and layout | Rust tests + Swift smoke | .NET build + core tests | `scripts/check.sh` |
| Visual snapshots | 4 docks, 4 themes, 80–140%, 1–2x | Shared scene plus renderer build | `macos-visual-matrix-regression.sh` |
| Motion | reduced motion, frame baseline | `SystemParameters.ClientAreaAnimation` path | `macos-frame-baseline.sh` |
| Multi-monitor | screen pinning, display changes | per-monitor DPI and monitor polling | native smoke |
| Keyboard/a11y | Tab, number keys, Space, Esc, AX children | UI Automation peer and WPF keyboard path | shell smoke |
| Media | real 汽水音乐 transport smoke | SMTC compile and runtime path | `macos-media-transport-smoke.sh` |
| Storage | isolated SQLite smoke | storage smoke project | CI |
| Network/TLS | policy smoke | policy smoke | CI |
| Installer | universal DMG + checksum | portable ZIP + MSIX + checksum | release workflow |
| Update | digest verification + DMG helper | digest verification + ZIP helper | manifest tests |
| Long run | 15s RSS growth smoke | runtime smoke on Windows runner | `macos-long-run-smoke.sh` |

## Manual release matrix

Before a public signed release, exercise at least:

- one Apple Silicon and one Intel macOS device
- one Windows 10 and one Windows 11 device
- top, bottom, left, right and free-floating placement
- 100%, 125%, 150%, 200% Windows scale and 0.8–1.4 app scale
- lock, sleep/wake, full-screen app, display hot-plug and app restart
- install, upgrade, checksum failure and rollback
- reduced motion, VoiceOver/Narrator, Chinese and English
