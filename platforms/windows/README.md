# Windows Shell

This is a .NET 8 WPF application with Win32 interop for the island window.

```powershell
.\scripts\build-app.ps1
```

The Rust `qiyu_ffi.dll` must be built and copied to `runtime/win-x64` before the
WPF build. Create a self-contained portable ZIP with:

```powershell
.\scripts\package-portable.ps1 -Version 0.1.0
```

## Dock smoke test

```powershell
$env:QIYU_DOCK = "bottom"
$env:QIYU_SCALE = "1.2"
.\QiyuNext.exe
```

`QIYU_OLED_SHIFT=0` disables the deterministic OLED displacement.

The island uses a per-pixel transparent WPF window. Keep window-wide system
backdrops and blur off: the window also contains empty space for expansion.
Verify that the desktop stays visible and clickable outside the island and notifications.

`QIYU_THEME=paper|nord|solar` selects a built-in palette without rebuilding.

In **Settings → Appearance**, theme, shape, dock, visibility and scale update
immediately. Notch mode attaches to any dock edge; a free-floating island uses
the capsule until docked again. The horizontal music capsule shows a synchronized
lyric line when available, otherwise the title.

**Settings → Motion & FPS** controls reduced motion and the animation rate.
Choose **Match display**, a preset, or enter 15–240 FPS (default 60). This is
a ceiling, not a guarantee of the monitor or GPU's actual speed. Language takes
effect after restart. The island releases its frame
callback when idle or hidden. Hardware sampling runs while the system overview
is visible; click the clock to open it. Backup and import are in **Privacy & Data**.

Run `dotnet run --project tests/MotionSmoke -c Release` to check pacing and reversals.

## Productivity

Tasks, the focus timer, and wellness toggles persist in
`%LOCALAPPDATA%\QiyuNext\productivity.json`. The Tasks `+` control opens a
native WPF task sheet. Reminder callbacks use the notification-area icon.

## Clipboard shelf and modules

The optional Shelf module stores local text clipboard history in
`%LOCALAPPDATA%\QiyuNext\clipboard.json`. Capture stops immediately when Shelf
is disabled. Module visibility and order are configured from **Settings →
Modules & Services → Manage Modules…**.

## Mail

The optional Mail module reads direct-TLS IMAP inboxes through the shared Rust
`qiyu-mail` connector. Configure an account from **Settings → Modules & Services → Mail account…**.
macOS stores the password in Keychain; Windows uses Windows Credential Manager.
