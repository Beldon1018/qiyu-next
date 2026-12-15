# macOS Shell

> 旧版说明：本目录的 Swift + AppKit 壳已作为参考保留。自 `0.1.0-shell3` 起，macOS 与 Windows 使用同一套 Rust + egui 界面壳（`platforms/windows-shell/`），并共用 qiyu-next 后端；构建和打包请见仓库根目录 `docs/UI-SHELL.md` 或运行 `zsh scripts/package-macos-shell.sh 0.1.0-shell3`。

This is a Swift Package executable using AppKit. It intentionally avoids an
Xcode project in the foundation so it can be built with command-line tools.

```bash
./scripts/build-app.sh
open .build/QiyuNext.app
```

The shell links `libqiyu_ffi.a` from `Vendor/QiyuCore`. The Rust build script
copies the library and public header before Swift builds.

Create a release Universal app and DMG with:

```bash
./scripts/build-universal-app.sh
./scripts/build-dmg.sh
```

## Dock smoke test

```bash
QIYU_DOCK=bottom .build/QiyuNext.app/Contents/MacOS/QiyuNext
QIYU_DOCK=left .build/QiyuNext.app/Contents/MacOS/QiyuNext
QIYU_DOCK=right .build/QiyuNext.app/Contents/MacOS/QiyuNext
```

## Shell smoke test

```bash
./scripts/macos-smoke.sh
```

This checks the in/out hit region toggling, drag controller, edge snap, productivity controls, and suspend/resume lifecycle.

Task/focus persistence and reminder transitions have a dedicated smoke test:

```bash
./scripts/macos-productivity-smoke.sh
```

Clipboard history, Shelf controls, and module ordering have separate checks:

```bash
./scripts/macos-clipboard-smoke.sh
./scripts/macos-shelf-regression.sh
./scripts/macos-module-order-regression.sh
./scripts/macos-module-settings-capture.sh
./scripts/macos-mail-credential-smoke.sh
./scripts/macos-mail-regression.sh
./scripts/macos-mail-account-capture.sh
```

`QIYU_SCREEN=0` pins the island to the first display. `QIYU_SCALE` accepts
`0.8–1.4`. `QIYU_KEEP_FULLSCREEN=1` disables automatic hiding in fullscreen apps.

`QIYU_OLED_SHIFT=0` disables the deterministic OLED displacement.

`QIYU_THEME=paper|nord|solar` selects a built-in palette without rebuilding.
