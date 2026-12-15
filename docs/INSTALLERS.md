# Installers

## Unified shell (Windows + macOS)

The shipping UI on both platforms is the shared Rust + egui shell in
`platforms/windows-shell/`.

- macOS: `zsh scripts/package-macos-shell.sh 0.1.0-shell3` builds a Universal
  `.app` (with `Contents/Frameworks/libqiyu_ffi.dylib`), DMG, ZIP and checksums.
- Windows: `./scripts/package-windows-shell.ps1 -Version 0.1.0-shell3 -Build -FastRelease`
  builds `qiyu.exe` + `qiyu_ffi.dll` and a portable ZIP plus SHA-256 sidecar.

Developer ID signing/notarization and Authenticode credentials are intentionally
not stored in the repository. The legacy Swift and WPF/MSIX flows below remain
as reference implementations.

## Windows MSIX

`platforms/windows/installer/msix/build-msix.ps1` packages the portable output
with a full-trust desktop MSIX manifest. It requires the Windows SDK
(`MakeAppx.exe`). An MSIX must be signed with a certificate trusted by the
target device before installation; the development publisher string in the
template is not a production signing identity.

## Release rule

Never publish a package whose checksum does not match its sidecar. Do not
replace a signed package with an unsigned artifact under the same release name.
