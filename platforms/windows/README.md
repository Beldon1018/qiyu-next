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
.\Qiyu.App.exe
```

`QIYU_OLED_SHIFT=0` disables the deterministic OLED displacement.

`QIYU_THEME=paper|nord|solar` selects a built-in palette without rebuilding.

## Productivity

Tasks, the focus timer, and wellness toggles persist in
`%LOCALAPPDATA%\QiyuNext\productivity.json`. The Tasks `+` control opens a
native WPF task sheet. Reminder callbacks use the notification-area icon.

## Clipboard shelf and modules

The optional Shelf module stores local text clipboard history in
`%LOCALAPPDATA%\QiyuNext\clipboard.json`. Capture stops immediately when Shelf
is disabled. Module visibility and order are configured from **Settings →
Manage Modules…**.

## Mail

The optional Mail module reads direct-TLS IMAP inboxes through the shared Rust
`qiyu-mail` connector. Configure an account from **Settings → Modules & Services → Mail account…**.
macOS stores the password in Keychain; Windows uses Windows Credential Manager.
